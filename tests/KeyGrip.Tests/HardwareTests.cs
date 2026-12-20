using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using KeyGrip.Core;

namespace KeyGrip.Tests;

internal static class HardwareTests
{
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    public static void Run(TestRunner tests, bool includeHook)
    {
        tests.Run("virtual Xbox 360 pad appears in XInput and reports every field", RunPadIntegration);
        if (includeHook)
        {
            tests.Run("global keyboard hook observes injected key down and up", RunHookIntegration);
        }
    }

    private static void RunPadIntegration()
    {
        var baseline = XInputProbe.Snapshot();
        using var output = new VirtualPadOutput();
        string? error = null;
        using var connectedEvent = new ManualResetEventSlim(false);
        output.StatusChanged += status =>
        {
            if (status.Error is not null)
            {
                error = status.Error;
            }

            if (status.Connected)
            {
                connectedEvent.Set();
            }
        };

        output.RequestConnect();
        TestRunner.True(
            TestRunner.WaitUntil(() => connectedEvent.IsSet || error is not null, 5000),
            "Virtual pad status callback timed out");
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        int virtualIndex = -1;
        TestRunner.True(
            TestRunner.WaitUntil(() =>
            {
                for (int index = 0; index < 4; index++)
                {
                    if (!baseline[index].Connected && XInputProbe.Read(index).Connected)
                    {
                        virtualIndex = index;
                        return true;
                    }
                }

                return false;
            }, 5000),
            "The virtual pad did not appear in XInput (all four slots may be occupied)");

        TestRunner.True(
            TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
            "The virtual pad did not settle to neutral after connecting");

        ushort buttons = (ushort)(
            PadControls.AMask | PadControls.DPadUpMask | PadControls.StartMask
            | PadControls.LeftBumperMask | PadControls.RightThumbMask);
        var expectedFrame = new PadFrame(buttons, 230, 140, 20000, 15000, -12000, -8000);
        output.RequestFrame(expectedFrame);

        XInputReading reading = default;
        TestRunner.True(
            TestRunner.WaitUntil(() =>
            {
                reading = XInputProbe.Read(virtualIndex);
                return reading.Connected
                       && reading.Buttons == expectedFrame.Buttons
                       && reading.LeftTrigger == expectedFrame.LeftTrigger
                       && reading.RightTrigger == expectedFrame.RightTrigger
                       && reading.LeftX == expectedFrame.LeftX
                       && reading.LeftY == expectedFrame.LeftY
                       && reading.RightX == expectedFrame.RightX
                       && reading.RightY == expectedFrame.RightY;
            }, 2000),
            $"XInput did not reflect the submitted frame. Got buttons=0x{reading.Buttons:X4}, " +
            $"LT={reading.LeftTrigger}, RT={reading.RightTrigger}, LX={reading.LeftX}, LY={reading.LeftY}, " +
            $"RX={reading.RightX}, RY={reading.RightY}");

        TestRunner.Equal(expectedFrame.Buttons, reading.Buttons, "Buttons round trip");
        TestRunner.Equal(expectedFrame.LeftTrigger, reading.LeftTrigger, "Left trigger round trip");
        TestRunner.Equal(expectedFrame.RightTrigger, reading.RightTrigger, "Right trigger round trip");
        TestRunner.Equal(expectedFrame.LeftX, reading.LeftX, "Left X round trip");
        TestRunner.Equal(expectedFrame.LeftY, reading.LeftY, "Left Y round trip");
        TestRunner.Equal(expectedFrame.RightX, reading.RightX, "Right X round trip");
        TestRunner.Equal(expectedFrame.RightY, reading.RightY, "Right Y round trip");

        output.RequestFrame(PadFrame.Neutral);
        TestRunner.True(
            TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
            "Neutral frame was not applied");

        output.RequestDisconnect();
        TestRunner.True(
            TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 3000),
            "Virtual pad did not disconnect");

        for (int index = 0; index < 4; index++)
        {
            if (index == virtualIndex || !baseline[index].Connected)
            {
                continue;
            }

            // Existing physical controllers must never be driven by KeyGrip.
            TestRunner.True(XInputProbe.Read(index).Connected, $"Existing controller {index} disappeared");
        }
    }

    private static void RunHookIntegration()
    {
        const int virtualKey = 0x87; // F24 — safe to inject, rarely bound by other apps.
        const int scanCode = 0x76;

        // Low-integrity processes (such as the agent's test shell) cannot SendInput to a
        // higher-integrity foreground window. Detect that environment limitation instead
        // of reporting a false product failure; the app-level E2E covers hook decision logic.
        bool injectionBlocked;
        try
        {
            SendInputDriver.KeyDown(virtualKey, scanCode);
            injectionBlocked = ((ushort)GetAsyncKeyState(virtualKey) & 0x8000) == 0;
            SendInputDriver.KeyUp(virtualKey, scanCode);
        }
        catch (InvalidOperationException)
        {
            injectionBlocked = true;
        }

        if (injectionBlocked)
        {
            throw new TestSkipException(
                "SendInput is blocked by the desktop integrity policy (UIPI); run this test from a normal user session for live hook delivery");
        }

        var events = new ConcurrentQueue<KeyEvent>();
        using var ready = new ManualResetEventSlim(false);
        Exception? setupError = null;
        Dispatcher? dispatcher = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var hook = new KeyboardHook
                {
                    OnKey = keyEvent =>
                    {
                        events.Enqueue(keyEvent);
                        return true;
                    },
                };
                hook.Start();
                dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            }
            catch (Exception exception)
            {
                setupError = exception;
                ready.Set();
            }
        })
        {
            IsBackground = true,
            Name = "KeyGrip hook test",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            TestRunner.True(ready.Wait(3000), "Hook test thread did not start");
            if (setupError is not null)
            {
                throw new InvalidOperationException($"Hook setup failed: {setupError.Message}");
            }

            Thread.Sleep(180);
            SendInputDriver.KeyDown(virtualKey, scanCode);
            Thread.Sleep(35);
            SendInputDriver.KeyUp(virtualKey, scanCode);

            bool observed = TestRunner.WaitUntil(
                () => events.Any(item => item.ScanCode == scanCode && item.IsKeyDown)
                      && events.Any(item => item.ScanCode == scanCode && !item.IsKeyDown),
                2500);
            string observedSummary = string.Join(
                ", ",
                events.Where(item => item.ScanCode == scanCode)
                    .Select(item => $"vk=0x{item.VirtualKey:X2} {(item.IsKeyDown ? "down" : "up")} repeat={item.IsRepeat}"));
            TestRunner.True(observed, $"Injected F24 down/up were not both observed: [{observedSummary}]");

            var down = events.First(item => item.ScanCode == scanCode && item.IsKeyDown);
            TestRunner.Equal(KeyId.From(scanCode, false, virtualKey), down.Id, "Hook key identity");
            TestRunner.True(!down.IsRepeat, "First key down is not marked as a repeat");
        }
        finally
        {
            dispatcher?.BeginInvokeShutdown(DispatcherPriority.Send);
            thread.Join(2000);
        }
    }
}
