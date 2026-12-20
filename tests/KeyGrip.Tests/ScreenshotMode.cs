using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using KeyGrip.Core;

namespace KeyGrip.Tests;

/// <summary>Renders a showcase screenshot from the real app using its test socket and snapshot switch.</summary>
internal static class ScreenshotMode
{
    public static int Run(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("Usage: KeyGrip.Tests screenshot <KeyGrip.exe> <artifacts-dir> <output.png>");
            return 2;
        }

        string exePath = Path.GetFullPath(args[1]);
        string artifactsDir = Path.GetFullPath(args[2]);
        string outputPath = Path.GetFullPath(args[3]);
        Directory.CreateDirectory(artifactsDir);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        string profilePath = Path.Combine(artifactsDir, "screenshot-profile.json");
        if (File.Exists(profilePath))
        {
            File.Delete(profilePath);
        }

        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        int port = FindFreeTcpPort();
        string token = Guid.NewGuid().ToString("N");
        var start = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = Path.GetDirectoryName(exePath)!,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        foreach (string argument in new[]
                 {
                     "--profile", profilePath,
                     "--test-port", port.ToString(),
                     "--test-token", token,
                     "--screenshot", outputPath,
                     "--screenshot-delay", "4200",
                 })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("The app did not start.");
            }

            using var client = TestInputClient.Connect(port, token, process, 7000);
            Console.WriteLine("App hello: " + client.Hello);
            client.Send("KEY down 0x77 0x42 0");
            client.Send("KEY up 0x77 0x42 0");

            var baseline = XInputProbe.Snapshot();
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
                "The virtual pad did not appear for the screenshot run.");
            TestRunner.True(
                TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).IsNeutral, 2500),
                "The virtual pad was not neutral before the showcase input.");

            // A readable variety of live inputs: A, X, Y, LB, LT, D-pad left,
            // left-stick diagonal (+ click), and right stick up.
            foreach (string command in new[]
                     {
                         "KEY down 0x20 0x39 0", // A
                         "KEY down 0x45 0x12 0", // X button
                         "KEY down 0x52 0x13 0", // Y button
                         "KEY down 0x51 0x10 0", // LB
                         "KEY down 0x31 0x02 0", // LT
                         "KEY down 0x43 0x2E 0", // Left stick click
                         "KEY down 0x25 0x4B 1", // D-pad left (extended)
                         "KEY down 0x57 0x11 0", // Left stick up
                         "KEY down 0x44 0x20 0", // Left stick right
                         "KEY down 0x49 0x17 0", // Right stick up
                     })
            {
                string reply = client.Send(command);
                if (!reply.StartsWith("OK handled=1", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Showcase key was not handled: {reply}");
                }
            }

            TestRunner.True(
                TestRunner.WaitUntil(() => XInputProbe.Read(virtualIndex).LeftX > 22000, 1500),
                "Showcase stick input did not reach full right deflection.");
            TestRunner.True(process.WaitForExit(10000), "The screenshot run did not close after taking its picture.");
            TestRunner.Equal(0, process.ExitCode, "Screenshot app exit code");
            TestRunner.True(File.Exists(outputPath) && new FileInfo(outputPath).Length > 10_000,
                "The screenshot file was not created.");
            if (File.Exists(outputPath + ".error.txt"))
            {
                throw new InvalidOperationException(File.ReadAllText(outputPath + ".error.txt"));
            }

            Console.WriteLine("Screenshot written: " + outputPath);
            return 0;
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(2000);
            }
        }
    }

    private static int FindFreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
