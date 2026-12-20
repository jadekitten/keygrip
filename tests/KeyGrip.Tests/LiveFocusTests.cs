using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KeyGrip.Core;

namespace KeyGrip.Tests;

/// <summary>
/// Optional live test with real SendInput. It refuses to send a single key until the user
/// has brought the KeyGrip window to the foreground, avoiding the agent sandbox's UIPI block.
/// </summary>
internal static class LiveFocusTests
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    public static int Run(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: KeyGrip.Tests live <KeyGrip.exe> <artifacts-dir>");
            return 2;
        }

        string exePath = Path.GetFullPath(args[1]);
        string artifactsDir = Path.GetFullPath(args[2]);
        string liveDir = Path.Combine(artifactsDir, "live");
        Directory.CreateDirectory(liveDir);
        string profilePath = Path.Combine(liveDir, "live-profiles.json");
        if (File.Exists(profilePath))
        {
            File.Delete(profilePath);
        }

        var report = new List<string>
        {
            "# KeyGrip live focus test",
            "",
            "Transport: real `SendInput` keyboard events delivered to the foreground KeyGrip window.",
            "The harness refuses to send keys unless KeyGrip is confirmed as the foreground process.",
            "",
        };
        var failures = new List<string>();
        Process? process = null;
        var baseline = XInputProbe.Snapshot();
        int virtualIndex = -1;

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
            }
        }

        try
        {
            Step("launch KeyGrip with mapping on and a neutral virtual pad", () =>
            {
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
                start.ArgumentList.Add("--start");
                process = new Process { StartInfo = start };
                TestRunner.True(process.Start(), "Process.Start returned false");
                TestRunner.True(
                    TestRunner.WaitUntil(() => FindNewVirtualSlot(baseline, ref virtualIndex), 6000),
                    "The virtual pad did not appear");
                TestRunner.True(
                    TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2500),
                    "The virtual pad did not start neutral");
                TestRunner.True(
                    TestRunner.WaitUntil(() =>
                    {
                        process.Refresh();
                        return process.MainWindowHandle != IntPtr.Zero;
                    }, 3000),
                    "The KeyGrip window did not appear");
            });

            if (failures.Count == 0)
            {
                Console.WriteLine();
                Console.WriteLine("ACTION REQUIRED: click the KeyGrip window to make it the foreground window");
                Console.WriteLine("and leave it focused. No synthetic keys will be sent until it is foreground.");
                Console.Out.Flush();

                Step("wait for the user to focus KeyGrip, then send real keys only to it", () =>
                {
                    TestRunner.True(
                        TestRunner.WaitUntil(
                            () => IsKeyGripForeground(process!.Id),
                            180000,
                            intervalMs: 100),
                        $"Timed out waiting for KeyGrip to be foreground. Foreground is {DescribeForeground()}. No keys were sent.");
                    report.Add("- KeyGrip was confirmed foreground before the first key was injected");

                    RequireFocus(process!);
                    SendInputDriver.KeyDown(0x20, 0x39);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 1800),
                        "Real Space keydown did not produce A (hook delivery failed or game focus was lost)");
                    RequireFocus(process!);
                    SendInputDriver.KeyUp(0x20, 0x39);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1800),
                        "Real Space keyup did not release A");
                    report.Add("- Real SendInput: Space → A verified");

                    RequireFocus(process!);
                    SendInputDriver.KeyDown(0x57, 0x11);
                    SendInputDriver.KeyDown(0x44, 0x20);
                    XInputReading stick = default;
                    TestRunner.True(
                        TestRunner.WaitUntil(() =>
                        {
                            stick = XInputProbe.Read(virtualIndex);
                            return stick.LeftX > 21500 && stick.LeftY > 21500;
                        }, 1800),
                        "Real W+D did not ramp the left stick");
                    RequireFocus(process!);
                    SendInputDriver.KeyUp(0x57, 0x11);
                    SendInputDriver.KeyUp(0x44, 0x20);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1800),
                        "Real W+D keyup did not return the left stick to zero");
                    report.Add($"- Real SendInput: W + D → left stick ({stick.LeftX}, {stick.LeftY}) verified");

                    RequireFocus(process!);
                    SendInputDriver.Press(0x77, 0x42, holdMs: 35);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 3500),
                        "Real F8 did not pause mapping and disconnect the pad");
                    RequireFocus(process!);
                    SendInputDriver.Press(0x77, 0x42, holdMs: 35);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => FindNewVirtualSlot(baseline, ref virtualIndex), 4500),
                        "Real F8 did not resume mapping");
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1800),
                        "Resumed pad was not neutral");
                    RequireFocus(process!);
                    SendInputDriver.KeyDown(0x20, 0x39);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).Buttons == PadControls.AMask, 1800),
                        "Space did not produce A after the real F8 resume");
                    RequireFocus(process!);
                    SendInputDriver.KeyUp(0x20, 0x39);
                    TestRunner.True(
                        TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 1800),
                        "Space did not release A after resume");
                    report.Add("- Real SendInput: F8 pause/resume verified");
                });
            }
        }
        finally
        {
            if (process is not null)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        if (IsKeyGripForeground(process.Id))
                        {
                            SendInputDriver.Press(0x77, 0x42, holdMs: 30);
                            TestRunner.WaitUntil(() => !XInputProbe.Read(virtualIndex).Connected, 1500);
                        }

                        process.CloseMainWindow();
                        if (!process.WaitForExit(2500))
                        {
                            process.Kill(entireProcessTree: true);
                            process.WaitForExit(2000);
                        }
                    }
                }
                catch
                {
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Best-effort cleanup of the test app.
                    }
                }

                process.Dispose();
            }
        }

        report.Add("");
        report.Add(failures.Count == 0 ? "Result: **PASS**" : $"Result: **FAIL** ({failures.Count})");
        string reportPath = Path.Combine(liveDir, "live-report.md");
        File.WriteAllText(reportPath, string.Join(Environment.NewLine, report) + Environment.NewLine, Encoding.UTF8);
        Console.WriteLine();
        Console.WriteLine($"Live test result: {(failures.Count == 0 ? "PASS" : "FAIL")} — report: {reportPath}");
        foreach (string failure in failures)
        {
            Console.WriteLine("  - " + failure);
        }

        return failures.Count == 0 ? 0 : 1;
    }

    private static bool FindNewVirtualSlot(XInputReading[] baseline, ref int slot)
    {
        for (int index = 0; index < 4; index++)
        {
            if (!baseline[index].Connected && XInputProbe.Read(index).Connected)
            {
                slot = index;
                return true;
            }
        }

        return false;
    }

    private static bool IsKeyGripForeground(int processId)
    {
        IntPtr foreground = GetForegroundWindow();
        GetWindowThreadProcessId(foreground, out uint foregroundProcess);
        return foreground != IntPtr.Zero && foregroundProcess == processId;
    }

    private static void RequireFocus(Process process)
    {
        TestRunner.True(
            IsKeyGripForeground(process.Id),
            $"Focus left KeyGrip; refusing to send more keys. Foreground is {DescribeForeground()}.");
    }

    private static string DescribeForeground()
    {
        IntPtr foreground = GetForegroundWindow();
        GetWindowThreadProcessId(foreground, out uint processId);
        string name = "?";
        try
        {
            name = Process.GetProcessById((int)processId).ProcessName;
        }
        catch
        {
            // The process may have exited while formatting the diagnostic.
        }

        return $"pid={processId}, process={name}";
    }
}
