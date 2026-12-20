using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using KeyGrip.Core;

namespace KeyGrip.Tests;

/// <summary>
/// Drives the real KeyGrip.exe through its opt-in test-input pipe. The pipe calls the
/// same AppController handler as the WH_KEYBOARD_LL hook; output is observed via XInput.
/// This avoids SendInput, which the agent sandbox's low integrity level blocks with UIPI.
/// </summary>
internal static class EndToEndTests
{
    private const int SpaceVk = 0x20, SpaceScan = 0x39;
    private const int F8Vk = 0x77, F8Scan = 0x42;
    private const int WVk = 0x57, WScan = 0x11;
    private const int DVk = 0x44, DScan = 0x20;
    private const int OneVk = 0x31, OneScan = 0x02;
    private const int TwoVk = 0x32, TwoScan = 0x03;

    public static int Run(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: KeyGrip.Tests e2e <KeyGrip.exe> <artifacts-dir>");
            return 2;
        }

        string exePath = Path.GetFullPath(args[1]);
        string artifactsDir = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(artifactsDir);
        string profilePath = Path.Combine(artifactsDir, "e2e-profiles.json");
        foreach (string oldPath in Directory.GetFiles(artifactsDir, "e2e-profiles.json*"))
        {
            File.Delete(oldPath);
        }

        int testPort = FindFreeTcpPort();
        string testToken = Guid.NewGuid().ToString("N");
        var report = new List<string>
        {
            "# KeyGrip end-to-end test",
            "",
            $"Executable: `{exePath}`",
            $"Profile: `{profilePath}`",
            "Input transport: built-in loopback test socket → the same `AppController` key handler used by the global keyboard hook.",
            "Output observed: real virtual Xbox 360 controller via `XInputGetState`.",
            "",
        };
        var failures = new List<string>();
        Process? process = null;
        TestInputClient? client = null;
        var baseline = XInputProbe.Snapshot();
        int virtualIndex = -1;
        var overall = Stopwatch.StartNew();

        void Step(string name, Action action)
        {
            try
            {
                action();
                report.Add($"- PASS — {name}");
                Console.WriteLine($"  PASS  {name}");
            }
            catch (Exception exception)
            {
                failures.Add($"{name}: {exception.Message}");
                report.Add($"- FAIL — {name}: {exception.Message}");
                Console.WriteLine($"  FAIL  {name}");
                Console.WriteLine($"        {exception.Message}");
                Console.WriteLine("        " + exception.GetType().Name + ": " + exception.StackTrace?.Replace("\n", "\n        "));
            }
        }

        try
        {
            Step("KeyGrip starts, installs its global keyboard hook, and F8 connects a neutral virtual pad", () =>
            {
                TestRunner.True(File.Exists(exePath), $"Executable not found: {exePath}");
                var start = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = Path.GetDirectoryName(exePath)!,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };
                start.ArgumentList.Add("--profile");
                start.ArgumentList.Add(profilePath);
                start.ArgumentList.Add("--test-port");
                start.ArgumentList.Add(testPort.ToString());
                start.ArgumentList.Add("--test-token");
                start.ArgumentList.Add(testToken);
                process = new Process { StartInfo = start };
                TestRunner.True(process.Start(), "Process.Start returned false");

                client = TestInputClient.Connect(testPort, testToken, process, 7000);
                string hello = client.Hello;
                TestRunner.True(hello.StartsWith("READY hook=ok", StringComparison.Ordinal),
                    $"KeyGrip did not report a working hook: {hello}");
                report.Add($"- App hello: `{hello}`");

                string f8Down = client.Send("KEY down 0x77 0x42 0");
                string f8Up = client.Send("KEY up 0x77 0x42 0");
                RequireHandled(f8Down, "F8 down");
                RequireHandled(f8Up, "F8 up");

                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                    {
                        if (process.HasExited)
                        {
                            return true;
                        }

                        for (int index = 0; index < 4; index++)
                        {
                            if (!baseline[index].Connected && XInputProbe.Read(index).Connected)
                            {
                                virtualIndex = index;
                                return true;
                            }
                        }

                        return false;
                    }, 6000),
                    "Timed out waiting for F8 to connect the virtual controller");

                if (process.HasExited)
                {
                    throw new InvalidOperationException(
                        $"KeyGrip exited before the virtual pad appeared (exit code {process.ExitCode}). " +
                        process.StandardError.ReadToEnd());
                }

                TestRunner.True(virtualIndex >= 0, "A virtual XInput slot was not detected");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2500),
                    "Virtual pad did not start neutral");
                report.Add($"- Virtual pad XInput slot: {virtualIndex}");
                report.Add($"- Pre-existing XInput slots: {string.Join(", ", Enumerable.Range(0, 4).Where(i => baseline[i].Connected))}");
            });

            Step("Space presses A, releasing it clears A, and the key is swallowed", () =>
            {
                RequirePadReady();
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space down");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "Space did not produce exactly the A button");
                var pressed = XInputProbe.Read(virtualIndex);
                TestRunner.Equal(PadControls.AMask, pressed.Buttons, "Pressed buttons");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Releasing Space did not clear the pad");
                report.Add($"- Space → A verified (button mask 0x{pressed.Buttons:X4}; handler reported handled=1)");
            });

            Step("keys 1 and 2 drive LT and RT to full value, then release", () =>
            {
                RequirePadReady();
                RequireHandled(Client().Send("KEY down 0x31 0x02 0"), "1 down");
                RequireHandled(Client().Send("KEY down 0x32 0x03 0"), "2 down");
                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                    {
                        var reading = XInputProbe.Read(virtualIndex);
                        return reading.LeftTrigger == 255 && reading.RightTrigger == 255;
                    }, 2000),
                    "Triggers did not reach 255");
                RequireHandled(Client().Send("KEY up 0x31 0x02 0"), "1 up");
                RequireHandled(Client().Send("KEY up 0x32 0x03 0"), "2 up");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Triggers did not return to zero");
                report.Add("- 1 + 2 → LT=255, RT=255 verified");
            });

            Step("holding W and D ramps the left stick to a normalized diagonal", () =>
            {
                RequirePadReady();
                RequireHandled(Client().Send("KEY down 0x57 0x11 0"), "W down");
                RequireHandled(Client().Send("KEY down 0x44 0x20 0"), "D down");
                XInputReading diagonal = default;
                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                    {
                        diagonal = XInputProbe.Read(virtualIndex);
                        return diagonal.LeftX > 21500 && diagonal.LeftY > 21500;
                    }, 2000),
                    "Left stick did not reach the expected diagonal");
                TestRunner.True(diagonal.LeftX < 25000 && diagonal.LeftY < 25000,
                    "Diagonal should be normalized, not squared");
                TestRunner.Equal((short)0, diagonal.RightX, "Right stick X untouched");
                TestRunner.Equal((short)0, diagonal.RightY, "Right stick Y untouched");
                RequireHandled(Client().Send("KEY up 0x57 0x11 0"), "W up");
                RequireHandled(Client().Send("KEY up 0x44 0x20 0"), "D up");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Left stick did not return to zero after release");
                report.Add($"- W + D → left stick ({diagonal.LeftX}, {diagonal.LeftY}) verified");
            });

            Step("opening Help pauses captured keys and closing Help resumes live mapping", () =>
            {
                RequirePadReady();
                string opened = Client().Send("OPENHELP bindings");
                TestRunner.True(opened.StartsWith("OK opening-help=bindings", StringComparison.Ordinal),
                    $"Could not request the Help window: {opened}");
                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                    {
                        string status = Client().Send("STATUS");
                        return status.Contains("help=1", StringComparison.Ordinal)
                               && status.Contains("on=1", StringComparison.Ordinal)
                               && status.Contains("connected=1", StringComparison.Ordinal);
                    }, 3500, intervalMs: 100),
                    "The Help window did not open while mapping stayed logically on");
                report.Add("- Help Center opened from the running app");

                string downWhileHelp = Client().Send("KEY down 0x20 0x39 0");
                string upWhileHelp = Client().Send("KEY up 0x20 0x39 0");
                TestRunner.True(downWhileHelp.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Mapped keys should pass through while Help is open: {downWhileHelp}");
                TestRunner.True(upWhileHelp.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Mapped key-up should pass through while Help is open: {upWhileHelp}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 600),
                    "Opening Help should neutralize the virtual pad");

                string closed = Client().Send("CLOSEHELP");
                TestRunner.True(closed.StartsWith("OK closed-help=1", StringComparison.Ordinal),
                    $"Could not close the Help window: {closed}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => Client().Send("STATUS").Contains("help=0", StringComparison.Ordinal), 2500, intervalMs: 100),
                    "Help did not finish closing");
                RequirePadReady();
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space after closing Help");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "Space did not press A again after closing Help");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up after closing Help");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Space did not release A after closing Help");
                report.Add("- Keys passed through while Help was open (handled=0) and mapping resumed after closing it");
            });

            Step("pause key can change to P, freeing F8 for a controller binding, then both restore", () =>
            {
                RequirePadReady();
                TestRunner.True(Client().Send("CAPTUREPAUSE").StartsWith("OK capturing=pause-key", StringComparison.Ordinal),
                    "Could not begin pause-key capture");

                // A key owned by any controller binding must be refused without ending capture.
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space while choosing pause key");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up while choosing pause key");
                TestRunner.True(Client().Send("STATUS").Contains("capturing=1 controller=pause-key", StringComparison.Ordinal),
                    "Rejected pause-key candidate should leave pause capture active");

                RequireHandled(Client().Send("KEY down 0x50 0x19 0"), "P while choosing pause key");
                RequireHandled(Client().Send("KEY up 0x50 0x19 0"), "P up after choosing pause key");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Choosing P as pause key should leave the live pad neutral");
                var stored = new ProfileStore(profilePath).Load();
                TestRunner.Equal("P", stored.PauseHotkey.Name, "Pause hotkey saved as P");
                TestRunner.Equal("Space", stored.SelectedProfile.Bindings[PadControl.A].Name, "A binding survived rejected pause candidate");
                report.Add("- Pause key changed to P; Space was refused as a pause candidate and A stayed on Space");

                string f8Down = Client().Send("KEY down 0x77 0x42 0");
                string f8Up = Client().Send("KEY up 0x77 0x42 0");
                TestRunner.True(f8Down.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Old pause key F8 should pass through after setting P: {f8Down}");
                TestRunner.True(f8Up.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Old pause key F8 key-up should pass through: {f8Up}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 400),
                    "Pass-through F8 must not move the controller");

                TestRunner.True(Client().Send("CAPTURE A").StartsWith("OK capturing=A", StringComparison.Ordinal),
                    "Could not start capturing A");
                RequireHandled(Client().Send("KEY down 0x77 0x42 0"), "F8 captured for A");
                RequireHandled(Client().Send("KEY up 0x77 0x42 0"), "F8 up after capture");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1500),
                    "Capture key should not press A");
                stored = new ProfileStore(profilePath).Load();
                TestRunner.Equal("F8", stored.SelectedProfile.Bindings[PadControl.A].Name, "A is now bound to F8");
                TestRunner.Equal("P", stored.PauseHotkey.Name, "Pause key remains P");

                RequireHandled(Client().Send("KEY down 0x77 0x42 0"), "F8 as the A button");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "F8 did not press A after it was freed and rebound");
                RequireHandled(Client().Send("KEY up 0x77 0x42 0"), "F8 up as A");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "F8 did not release A");
                report.Add("- F8 passed through while unbound, then successfully worked as the A button after rebinding");

                RequireHandled(Client().Send("KEY down 0x50 0x19 0"), "P pause");
                RequireHandled(Client().Send("KEY up 0x50 0x19 0"), "P pause up");
                TestRunner.True(
                    TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 4000),
                    "P did not pause mapping and disconnect the pad");
                string pausedF8 = Client().Send("KEY down 0x77 0x42 0");
                Client().Send("KEY up 0x77 0x42 0");
                TestRunner.True(pausedF8.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"F8 should pass through while paused: {pausedF8}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 350),
                    "Paused F8 must not resume or reconnect the pad");

                RequireHandled(Client().Send("KEY down 0x50 0x19 0"), "P resume");
                RequireHandled(Client().Send("KEY up 0x50 0x19 0"), "P resume up");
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
                    "P did not resume mapping and reconnect the virtual pad");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Resumed pad was not neutral");
                report.Add("- P paused and resumed mapping; F8 passed through while paused");

                // Restore the default Space -> A and F8 pause key for the remaining tests.
                TestRunner.True(Client().Send("CAPTURE A").StartsWith("OK capturing=A", StringComparison.Ordinal),
                    "Could not restore A to Space");
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space captured back for A");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up after restore");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1500),
                    "Restoring Space should not press A");
                TestRunner.True(Client().Send("CAPTUREPAUSE").StartsWith("OK capturing=pause-key", StringComparison.Ordinal),
                    "Could not restore pause key to F8");
                RequireHandled(Client().Send("KEY down 0x77 0x42 0"), "F8 captured back as pause key");
                RequireHandled(Client().Send("KEY up 0x77 0x42 0"), "F8 up after pause restore");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1500),
                    "Restoring pause key should leave the pad neutral");
                stored = new ProfileStore(profilePath).Load();
                TestRunner.Equal("F8", stored.PauseHotkey.Name, "Pause key restored to F8");
                TestRunner.Equal("Space", stored.SelectedProfile.Bindings[PadControl.A].Name, "A restored to Space");
                report.Add("- Defaults restored: Space → A, F8 pause key");
            });

            Step("rebinding A to H swaps live, saves to disk, and rejects old/new keys correctly", () =>
            {
                RequirePadReady();
                string start = Client().Send("CAPTURE A");
                TestRunner.True(start.StartsWith("OK capturing=A", StringComparison.Ordinal),
                    $"Could not begin capture for A: {start}");
                string status = Client().Send("STATUS");
                TestRunner.True(status.Contains("capturing=1 controller=A", StringComparison.Ordinal),
                    $"Capture state was not active: {status}");

                RequireHandled(Client().Send("KEY down 0x48 0x23 0"), "H captured for A");
                RequireHandled(Client().Send("KEY up 0x48 0x23 0"), "H up after capture");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "The capture key should not press A while it is being assigned");

                var stored = new ProfileStore(profilePath).Load();
                TestRunner.Equal("H", stored.SelectedProfile.Bindings[PadControl.A].Name, "A binding saved as H");
                TestRunner.Equal(PadControl.B, stored.SelectedProfile.Bindings
                    .First(pair => pair.Value.Name == "Z").Key, "Other bindings survive");
                report.Add("- A rebound to H and persisted in profiles.json");

                string oldDown = Client().Send("KEY down 0x20 0x39 0");
                string oldUp = Client().Send("KEY up 0x20 0x39 0");
                TestRunner.True(oldDown.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Old key Space should pass through after rebinding: {oldDown}");
                TestRunner.True(oldUp.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Old key release should pass through after rebinding: {oldUp}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 500),
                    "Old key should not press any button");

                RequireHandled(Client().Send("KEY down 0x48 0x23 0"), "H down as new A binding");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "The newly assigned H key did not press A");
                RequireHandled(Client().Send("KEY up 0x48 0x23 0"), "H up as new A binding");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "New H binding did not release A");
                report.Add("- H → A verified after rebinding; Space passed through");

                TestRunner.True(Client().Send("CAPTURE A").StartsWith("OK capturing=A", StringComparison.Ordinal),
                    "Could not begin the restore capture");
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space captured back to A");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up after restore");
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space down after restore");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "Restored Space binding did not press A");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up after restore");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Restored binding did not release A");
                report.Add("- A restored to Space and re-verified");
            });

            Step("F8 pauses: the pad disconnects and mapped keys pass through untouched", () =>
            {
                RequirePadReady();
                RequireHandled(Client().Send("KEY down 0x77 0x42 0"), "F8 down");
                RequireHandled(Client().Send("KEY up 0x77 0x42 0"), "F8 up");
                TestRunner.True(
                    TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 4000),
                    "F8 did not disconnect the virtual pad");
                AssertBaselineControllersUnchanged();

                string downWhilePaused = Client().Send("KEY down 0x20 0x39 0");
                string upWhilePaused = Client().Send("KEY up 0x20 0x39 0");
                TestRunner.True(downWhilePaused.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Space should not be swallowed while paused: {downWhilePaused}");
                TestRunner.True(upWhilePaused.StartsWith("OK handled=0", StringComparison.Ordinal),
                    $"Space up should not be swallowed while paused: {upWhilePaused}");
                TestRunner.True(
                    TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 300),
                    "Paused key presses should not reconnect the pad");
                report.Add("- F8 pause verified; Space returned handled=0 while paused");
            });

            Step("F8 resumes mapping and input works again", () =>
            {
                RequireProcessRunning();
                RequireHandled(Client().Send("KEY down 0x77 0x42 0"), "F8 down");
                RequireHandled(Client().Send("KEY up 0x77 0x42 0"), "F8 up");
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
                    "F8 did not reconnect the virtual pad");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "Resumed virtual pad did not start neutral");
                RequireHandled(Client().Send("KEY down 0x20 0x39 0"), "Space down after resume");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 2000),
                    "Space did not press A after resuming");
                RequireHandled(Client().Send("KEY up 0x20 0x39 0"), "Space up after resume");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2000),
                    "A did not release after resuming");
                report.Add($"- F8 resume verified (XInput slot {virtualIndex})");
            });

            Step("F8 pauses again and KeyGrip exits cleanly with no leftover pad", () =>
            {
                if (process is null || process.HasExited)
                {
                    return;
                }

                bool padConnected = virtualIndex >= 0 && XInputProbe.Read(virtualIndex).Connected;
                if (padConnected && client is not null)
                {
                    RequireHandled(client.Send("KEY down 0x77 0x42 0"), "final F8 down");
                    RequireHandled(client.Send("KEY up 0x77 0x42 0"), "final F8 up");
                    TestRunner.True(
                        TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 4000),
                        "Final pause did not disconnect the pad");
                }

                if (client is not null)
                {
                    client.Send("BYE");
                    client.Dispose();
                    client = null;
                }

                process.CloseMainWindow();
                TestRunner.True(process.WaitForExit(5000), "KeyGrip did not exit after CloseMainWindow");
                TestRunner.Equal(0, process.ExitCode, "KeyGrip exit code");
                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                        Enumerable.Range(0, 4).All(index => baseline[index].Connected || !XInputProbe.Read(index).Connected),
                        2000),
                    "A virtual pad was left behind after exit");
                AssertBaselineControllersUnchanged();
                report.Add("- Clean exit verified");
            });
        }
        finally
        {
            client?.Dispose();
            if (process is not null)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        process.WaitForExit(2000);
                    }
                }
                catch
                {
                    // Best-effort cleanup of the test process.
                }

                process.Dispose();
            }
        }

        overall.Stop();
        report.Add("");
        report.Add($"Duration: {overall.ElapsedMilliseconds} ms");
        report.Add(failures.Count == 0 ? "Result: **PASS**" : $"Result: **FAIL** ({failures.Count})");
        string reportPath = Path.Combine(artifactsDir, "e2e-report.md");
        File.WriteAllText(reportPath, string.Join(Environment.NewLine, report) + Environment.NewLine, Encoding.UTF8);

        Console.WriteLine();
        Console.WriteLine($"E2E result: {(failures.Count == 0 ? "PASS" : "FAIL")} — report: {reportPath}");
        foreach (string failure in failures)
        {
            Console.WriteLine("  - " + failure);
        }

        return failures.Count == 0 ? 0 : 1;

        TestInputClient Client() => client ?? throw new InvalidOperationException("Test pipe is not connected");

        void RequirePadReady()
        {
            RequireProcessRunning();
            TestRunner.True(virtualIndex >= 0 && XInputProbe.Read(virtualIndex).Connected, "Virtual pad is not connected");
        }

        void RequireProcessRunning()
        {
            TestRunner.True(process is not null && !process.HasExited, "KeyGrip process is not running");
        }

        static void RequireHandled(string reply, string description)
        {
            TestRunner.True(reply.StartsWith("OK handled=1", StringComparison.Ordinal),
                $"{description} was not handled by KeyGrip: {reply}");
        }

        void AssertBaselineControllersUnchanged()
        {
            for (int index = 0; index < 4; index++)
            {
                if (baseline[index].Connected)
                {
                    TestRunner.True(XInputProbe.Read(index).Connected, $"Pre-existing controller {index} disconnected");
                }
            }
        }

        static int FindFreeTcpPort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}

internal sealed class TestInputClient : IDisposable
{
    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    private TestInputClient(TcpClient client, StreamReader reader, StreamWriter writer, string hello)
    {
        _client = client;
        _reader = reader;
        _writer = writer;
        Hello = hello;
    }

    public string Hello { get; }

    public static TestInputClient Connect(int port, string token, Process process, int timeoutMs)
    {
        var stopwatch = Stopwatch.StartNew();
        TcpClient? client = null;
        while (stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"KeyGrip exited before the test socket connected (code {process.ExitCode}).");
            }

            var attempt = new TcpClient();
            try
            {
                attempt.Connect(IPAddress.Loopback, port);
                client = attempt;
                break;
            }
            catch (Exception exception) when (exception is SocketException or IOException)
            {
                attempt.Dispose();
                Thread.Sleep(50);
            }
        }

        if (client is null)
        {
            throw new TimeoutException("Timed out connecting to KeyGrip's loopback test socket.");
        }

        var stream = client.GetStream();
        var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
        var writer = new StreamWriter(stream, new UTF8Encoding(false), bufferSize: 1024, leaveOpen: true) { AutoFlush = true };
        writer.WriteLine("HELLO " + token);
        string? hello = reader.ReadLine();
        if (hello is null)
        {
            throw new IOException("KeyGrip closed the test socket before sending its hello.");
        }

        if (!hello.StartsWith("READY ", StringComparison.Ordinal))
        {
            throw new IOException($"KeyGrip rejected the test connection: {hello}");
        }

        return new TestInputClient(client, reader, writer, hello);
    }

    public string Send(string command)
    {
        _writer.WriteLine(command);
        string? response = _reader.ReadLine();
        return response ?? throw new IOException($"KeyGrip closed the test socket after: {command}");
    }

    public void Dispose()
    {
        _writer.Dispose();
        _reader.Dispose();
        _client.Dispose();
    }
}
