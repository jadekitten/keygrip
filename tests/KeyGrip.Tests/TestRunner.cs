using System.Diagnostics;

namespace KeyGrip.Tests;

internal sealed class TestSkipException(string message) : Exception(message);

internal sealed class TestRunner
{
    private readonly List<string> _failures = [];
    private int _passed;
    private int _skipped;

    public int Passed => _passed;
    public int Skipped => _skipped;
    public IReadOnlyList<string> Failures => _failures;

    public void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"  PASS  {name}");
        }
        catch (TestSkipException exception)
        {
            _skipped++;
            Console.WriteLine($"  SKIP  {name} ({exception.Message})");
        }
        catch (Exception exception)
        {
            _failures.Add($"{name}: {exception.Message}");
            Console.WriteLine($"  FAIL  {name}");
            Console.WriteLine($"        {exception.Message}");
        }
    }

    public void Skip(string name, string reason)
    {
        Console.WriteLine($"  SKIP  {name} ({reason})");
    }

    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}. Expected: {expected}; actual: {actual}");
        }
    }

    public static bool WaitUntil(Func<bool> condition, int timeoutMs = 4000, int intervalMs = 10)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(intervalMs);
        }

        return condition();
    }
}
