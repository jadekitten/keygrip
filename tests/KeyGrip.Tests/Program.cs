using KeyGrip.Core;

namespace KeyGrip.Tests;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] == "selftest")
            {
                bool includeHook = args.Length < 2 || args[1] != "--no-hook";
                return RunSelfTest(includeHook);
            }

            if (args[0] == "unit")
            {
                return RunSelfTest(includeHook: false, includePad: false);
            }

            if (args[0] == "e2e")
            {
                return EndToEndTests.Run(args);
            }

            if (args[0] == "live")
            {
                return LiveFocusTests.Run(args);
            }

            if (args[0] == "screenshot")
            {
                return ScreenshotMode.Run(args);
            }

            if (args[0] == "helpshot")
            {
                return HelpScreenshotMode.Run(args);
            }

            if (args[0] == "xinput")
            {
                PrintXInput();
                return 0;
            }
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("Unhandled test error: " + exception);
            return 2;
        }

        Console.Error.WriteLine("Usage: KeyGrip.Tests [selftest [--no-hook] | unit | xinput | e2e <KeyGrip.exe> <artifacts-dir> | live <KeyGrip.exe> <artifacts-dir> | screenshot <KeyGrip.exe> <artifacts-dir> <output.png> | helpshot <KeyGrip.exe> <artifacts-dir> <output.png> [topic]]");
        return 2;
    }

    private static int RunSelfTest(bool includeHook, bool includePad = true)
    {
        Console.WriteLine("KeyGrip self-test");
        Console.WriteLine("==================");
        Console.WriteLine($"Driver file detected : {DriverDetector.IsViGEmBusInstalled()}");
        Console.WriteLine($"Existing XInput slots: {string.Join(", ", DescribeXInput())}");
        Console.WriteLine();

        var tests = new TestRunner();
        Console.WriteLine("Core");
        CoreTests.Run(tests);
        HelpContentTests.Run(tests);

        if (includePad)
        {
            Console.WriteLine();
            Console.WriteLine("Hardware integration");
            HardwareTests.Run(tests, includeHook);
        }

        Console.WriteLine();
        Console.WriteLine($"Result: {tests.Passed} passed, {tests.Failures.Count} failed, {tests.Skipped} skipped");
        foreach (string failure in tests.Failures)
        {
            Console.WriteLine("  - " + failure);
        }

        return tests.Failures.Count == 0 ? 0 : 1;
    }

    private static IEnumerable<string> DescribeXInput()
    {
        var snapshot = XInputProbe.Snapshot();
        for (int index = 0; index < snapshot.Length; index++)
        {
            if (snapshot[index].Connected)
            {
                yield return $"#{index}";
            }
        }
    }

    private static void PrintXInput()
    {
        var snapshot = XInputProbe.Snapshot();
        for (int index = 0; index < snapshot.Length; index++)
        {
            var reading = snapshot[index];
            Console.WriteLine(reading.Connected
                ? $"slot {index}: connected packet={reading.PacketNumber} buttons=0x{reading.Buttons:X4} " +
                  $"LT={reading.LeftTrigger} RT={reading.RightTrigger} LX={reading.LeftX} LY={reading.LeftY} " +
                  $"RX={reading.RightX} RY={reading.RightY}"
                : $"slot {index}: disconnected");
        }
    }
}
