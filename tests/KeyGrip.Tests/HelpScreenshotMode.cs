using System.Diagnostics;

namespace KeyGrip.Tests;

/// <summary>Renders a Help Center topic from the real app's --screenshot-help automation path.</summary>
internal static class HelpScreenshotMode
{
    public static int Run(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("Usage: KeyGrip.Tests helpshot <KeyGrip.exe> <artifacts-dir> <output.png> [topic-id]");
            return 2;
        }

        string exePath = Path.GetFullPath(args[1]);
        string artifactsDir = Path.GetFullPath(args[2]);
        string outputPath = Path.GetFullPath(args[3]);
        string topic = args.Length >= 5 ? args[4] : "overview";
        Directory.CreateDirectory(artifactsDir);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        string profilePath = Path.Combine(artifactsDir, "help-profile.json");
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
                     "--screenshot-help", outputPath,
                     "--help-topic", topic,
                     "--screenshot-delay", "1000",
                 })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("The Help screenshot run did not start.");
            }

            TestRunner.True(process.WaitForExit(15000), "The Help screenshot run did not finish.");
            TestRunner.Equal(0, process.ExitCode, "Help screenshot exit code");
            if (File.Exists(outputPath + ".error.txt"))
            {
                throw new InvalidOperationException(File.ReadAllText(outputPath + ".error.txt"));
            }

            TestRunner.True(File.Exists(outputPath) && new FileInfo(outputPath).Length > 10_000,
                "The Help screenshot file was not created.");
            Console.WriteLine($"Help screenshot ({topic}) written: {outputPath}");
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
}
