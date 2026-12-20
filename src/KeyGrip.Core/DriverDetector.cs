namespace KeyGrip.Core;

public static class DriverDetector
{
    public const string ReleasesUrl = "https://github.com/ViGEm/ViGEmBus/releases";

    /// <summary>A lightweight presence check; the real test is connecting the pad.</summary>
    public static bool IsViGEmBusInstalled()
    {
        try
        {
            var systemDriver = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "drivers",
                "ViGEmBus.sys");
            if (File.Exists(systemDriver))
            {
                return true;
            }

            var installedCopy = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Nefarius Software Solutions",
                "ViGEm Bus Driver",
                "ViGEmBus.sys");
            return File.Exists(installedCopy);
        }
        catch
        {
            return false;
        }
    }
}
