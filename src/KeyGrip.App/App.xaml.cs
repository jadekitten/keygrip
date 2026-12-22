using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KeyGrip.App;

public partial class App : Application
{
    private TestInputBridge? _testInputBridge;

    public static string? ProfilePathOverride { get; private set; }

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        // Whatever way KeyGrip goes away, take its icon out of the tray, so none is left behind.
        SessionEnding += (_, _) => RemoveTray();
        AppDomain.CurrentDomain.UnhandledException += (_, _) =>
        {
            try { Dispatcher.Invoke(RemoveTray); } catch { }
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { if (!Dispatcher.HasShutdownStarted) Dispatcher.Invoke(RemoveTray); } catch { }
        };
    }

    private void RemoveTray()
    {
        try { (MainWindow as MainWindow)?.DisposeTrayIcon(); } catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? screenshotPath = null;
        bool screenshotHelp = false;
        string? helpTopic = null;
        int screenshotDelayMs = 500;
        string? profilePath = null;
        int? testPort = null;
        string? testToken = null;
        bool autoStart = false;

        for (int index = 0; index < e.Args.Length; index++)
        {
            switch (e.Args[index])
            {
                case "--profile" when index + 1 < e.Args.Length:
                    profilePath = e.Args[++index];
                    break;
                case "--screenshot" when index + 1 < e.Args.Length:
                    screenshotPath = e.Args[++index];
                    break;
                case "--screenshot-help" when index + 1 < e.Args.Length:
                    screenshotPath = e.Args[++index];
                    screenshotHelp = true;
                    break;
                case "--help-topic" when index + 1 < e.Args.Length:
                    helpTopic = e.Args[++index];
                    break;
                case "--screenshot-delay" when index + 1 < e.Args.Length
                                                && int.TryParse(e.Args[index + 1], out int delay):
                    screenshotDelayMs = Math.Clamp(delay, 100, 30000);
                    index++;
                    break;
                case "--start":
                    autoStart = true;
                    break;
                case "--test-port" when index + 1 < e.Args.Length
                                        && int.TryParse(e.Args[index + 1], out int port):
                    testPort = port;
                    index++;
                    break;
                case "--test-token" when index + 1 < e.Args.Length:
                    testToken = e.Args[++index];
                    break;
            }
        }

        ProfilePathOverride = profilePath;

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        if (testPort is > 0 and <= 65535 && !string.IsNullOrEmpty(testToken))
        {
            _testInputBridge = new TestInputBridge(
                testPort.Value,
                testToken!,
                () => window.Dispatcher.Invoke(window.GetTestInputHello),
                command => window.Dispatcher.Invoke(() => window.HandleTestInputCommand(command)));
            _testInputBridge.Start();
        }

        if (autoStart)
        {
            window.StartMappingForAutomation();
        }

        if (screenshotPath is not null)
        {
            HelpWindow? help = null;
            if (screenshotHelp)
            {
                help = window.CreateHelpWindow(helpTopic);
                help.Show();
            }

            var timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(screenshotDelayMs),
            };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    SaveVisualSnapshot(help is null ? (FrameworkElement)window.Content : help.HelpRoot, screenshotPath);
                }
                catch (Exception exception)
                {
                    try
                    {
                        File.WriteAllText(screenshotPath + ".error.txt", exception.ToString());
                    }
                    catch
                    {
                        // Nothing else to do in this automation-only path.
                    }
                }

                help?.Close();
                window.Close();
                Shutdown(0);
            };
            timer.Start();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        RemoveTray();
        _testInputBridge?.Dispose();
        _testInputBridge = null;
        base.OnExit(e);
    }

    private static void SaveVisualSnapshot(FrameworkElement root, string path)
    {
        root.UpdateLayout();
        DpiScale dpi = VisualTreeHelper.GetDpi(root);
        int pixelWidth = Math.Max(1, (int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX));
        int pixelHeight = Math.Max(1, (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY));
        var bitmap = new RenderTargetBitmap(
            pixelWidth,
            pixelHeight,
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(root);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"KeyGrip hit an unexpected problem and needs to close.\n\n{e.Exception.Message}",
            "KeyGrip",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        ((App)Current).RemoveTray();
        Current.Shutdown(1);
    }
}
