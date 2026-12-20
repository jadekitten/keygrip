using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using KeyGrip.Core;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace KeyGrip.App;

public partial class MainWindow : Window
{
    private readonly AppController _controller;
    private readonly DispatcherTimer _uiTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly Dictionary<PadControl, Ellipse> _bindingDots = new();
    private readonly Dictionary<PadControl, bool> _dotStates = new();

    private BindingCategory _category = BindingCategory.Buttons;
    private bool _handlersAttached;
    private bool _loadingSlider;
    private bool _closing;
    private int _toastGeneration;

    private Forms.NotifyIcon? _trayIcon;
    private Forms.ContextMenuStrip? _trayMenu;
    private Forms.ToolStripMenuItem? _trayToggleItem;
    private Drawing.Icon? _trayIconHandle;

    public MainWindow()
    {
        InitializeComponent();

        _controller = new AppController(App.ProfilePathOverride);
        _uiTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16),
        };
        _uiTimer.Tick += (_, _) => UpdateLivePreview();

        _toastTimer = new DispatcherTimer();
        _toastTimer.Tick += ToastTimer_Tick;

        _loadingSlider = true;
        StickSlider.Value = _controller.Data.StickResponseMs;
        _loadingSlider = false;
        UpdateStickText(_controller.Data.StickResponseMs);

        UpdateTabs();
        CreateTrayIcon();
        Loaded += MainWindow_Loaded;
    }

    internal void StartMappingForAutomation()
    {
        _controller.SetMappingOn(true);
    }

    internal string GetTestInputHello()
    {
        string hook = string.IsNullOrEmpty(_controller.HookError) ? "ok" : "error";
        string driver = _controller.DriverPresent ? "ok" : "missing";
        return $"READY hook={hook} driver={driver}";
    }

    internal string HandleTestInputCommand(string command)
    {
        string[] parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "ERR empty command";
        }

        switch (parts[0].ToUpperInvariant())
        {
            case "KEY" when parts.Length >= 5
                            && (parts[1].Equals("down", StringComparison.OrdinalIgnoreCase)
                                || parts[1].Equals("up", StringComparison.OrdinalIgnoreCase))
                            && TryParseTestNumber(parts[2], out int virtualKey)
                            && TryParseTestNumber(parts[3], out int scanCode)
                            && (parts[4] == "0" || parts[4].Equals("false", StringComparison.OrdinalIgnoreCase)
                                || parts[4] == "1" || parts[4].Equals("true", StringComparison.OrdinalIgnoreCase)):
                bool isDown = parts[1].Equals("down", StringComparison.OrdinalIgnoreCase);
                bool extended = parts[4] == "1" || parts[4].Equals("true", StringComparison.OrdinalIgnoreCase);
                bool handled = _controller.ProcessSimulatedKey(
                    new KeyEvent(virtualKey, scanCode, extended, isDown, IsRepeat: false));
                return $"OK handled={(handled ? 1 : 0)} on={(_controller.IsMappingOn ? 1 : 0)} " +
                       $"connected={(_controller.Output.IsConnected ? 1 : 0)} " +
                       $"buttons=0x{_controller.Engine.Frame.Buttons:X4}";

            case "STATUS":
                return $"STATUS on={(_controller.IsMappingOn ? 1 : 0)} " +
                       $"connected={(_controller.Output.IsConnected ? 1 : 0)} " +
                       $"capturing={(_controller.CaptureControl.HasValue ? 1 : 0)} " +
                       $"controller={_controller.CaptureControl?.ToString() ?? "-"} " +
                       $"error={_controller.OutputError ?? "-"}";

            case "CAPTURE" when parts.Length >= 2
                                && Enum.TryParse<PadControl>(parts[1], ignoreCase: true, out var control):
                _controller.BeginCapture(control);
                return $"OK capturing={control}";

            case "BYE":
                return "BYE";

            default:
                return "ERR usage: KEY <down|up> <vk> <scan> <0|1> | CAPTURE <control> | STATUS | BYE";
        }
    }

    private static bool TryParseTestNumber(string text, out int value)
    {
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TryEnableDarkTitleBar();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_handlersAttached)
        {
            return;
        }

        _handlersAttached = true;
        _controller.StateChanged += Controller_StateChanged;
        _controller.BindingsChanged += Controller_BindingsChanged;
        _controller.ProfilesChanged += Controller_ProfilesChanged;
        _controller.Notice += Controller_Notice;

        _controller.Initialize();

        RefreshStickUi();
        RefreshProfiles();
        RefreshBindingRows();
        UpdateStateUi();
        UpdateTabs();

        _uiTimer.Start();

        if (!string.IsNullOrWhiteSpace(_controller.Store.Warning))
        {
            ShowToast(_controller.Store.Warning!, seconds: 7.5);
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (!_closing && WindowState == WindowState.Minimized && _trayIcon is not null)
        {
            Hide();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        _uiTimer.Stop();
        _toastTimer.Stop();
        _controller.StateChanged -= Controller_StateChanged;
        _controller.BindingsChanged -= Controller_BindingsChanged;
        _controller.ProfilesChanged -= Controller_ProfilesChanged;
        _controller.Notice -= Controller_Notice;
        _controller.Dispose();
        DisposeTrayIcon();
        base.OnClosing(e);
    }

    private void Controller_StateChanged() => UpdateStateUi();

    private void Controller_BindingsChanged() => RefreshBindingRows();

    private void Controller_ProfilesChanged() => RefreshProfiles();

    private void Controller_Notice(string message) => ShowToast(message);

    private Brush Res(string key) => (Brush)FindResource(key);

    private Brush ControlBrush(PadControl control, bool active)
    {
        if (!active)
        {
            return Res("DimBrush");
        }

        return control switch
        {
            PadControl.A => Res("GreenBrush"),
            PadControl.B => Res("DangerBrush"),
            PadControl.X => Res("BlueBrush"),
            PadControl.Y => Res("YellowBrush"),
            PadControl.LeftBumper or PadControl.RightBumper
                or PadControl.LeftTrigger or PadControl.RightTrigger => Res("WarmBrush"),
            _ => Res("AccentBrush"),
        };
    }

    private void UpdateStateUi()
    {
        if (!_handlersAttached)
        {
            return;
        }

        bool on = _controller.IsMappingOn;
        bool connected = _controller.Output.IsConnected;
        bool capturing = _controller.CaptureControl.HasValue;

        if (capturing)
        {
            StatusText.Text = "Binding a key";
            StatusDot.Fill = Res("WarmBrush");
            ToggleMappingText.Text = "Binding…";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = false;
        }
        else if (on && connected)
        {
            StatusText.Text = "Mapping live";
            StatusDot.Fill = Res("AccentBrush");
            ToggleMappingText.Text = "Pause mapping";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = true;
        }
        else if (on)
        {
            StatusText.Text = "Starting controller…";
            StatusDot.Fill = Res("YellowBrush");
            ToggleMappingText.Text = "Pause mapping";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = true;
        }
        else
        {
            StatusText.Text = "Paused";
            StatusDot.Fill = Res("DimBrush");
            ToggleMappingText.Text = "Start mapping";
            ToggleIcon.Text = "\uE768";
            ToggleMappingButton.IsEnabled = string.IsNullOrEmpty(_controller.HookError);
        }

        string? errorTitle = null;
        string? errorMessage = null;
        bool showDriverButton = false;
        if (!string.IsNullOrEmpty(_controller.HookError))
        {
            errorTitle = "Keyboard capture unavailable";
            errorMessage = _controller.HookError;
        }
        else if (!string.IsNullOrEmpty(_controller.OutputError))
        {
            errorTitle = "Virtual controller unavailable";
            errorMessage = _controller.OutputError;
            showDriverButton = true;
        }

        ErrorBanner.Visibility = errorTitle is null ? Visibility.Collapsed : Visibility.Visible;
        if (errorTitle is not null)
        {
            ErrorTitle.Text = errorTitle;
            ErrorText.Text = errorMessage ?? "";
            OpenDriverButton.Visibility = showDriverButton ? Visibility.Visible : Visibility.Collapsed;
        }

        if (capturing && _controller.CaptureControl is PadControl target)
        {
            CaptureBanner.Visibility = Visibility.Visible;
            CaptureTitle.Text = $"Press a key for {PadControls.Get(target).Label}";
            PreviewStateText.Text = "Waiting for a key…";
            PreviewStateText.Foreground = Res("WarmBrush");
            PreviewCaption.Text = "Mapping is paused while you choose a key. Press Esc or F8 to cancel.";
            CaptionDot.Fill = Res("WarmBrush");
            ControllerPreview.Opacity = 0.84;
        }
        else
        {
            CaptureBanner.Visibility = Visibility.Collapsed;
            if (on && connected)
            {
                PreviewStateText.Text = "Input is live";
                PreviewStateText.Foreground = Res("AccentBrush");
                PreviewCaption.Text = "Mapped keys go to the virtual Xbox 360 pad. Unbound keys pass straight through.";
                CaptionDot.Fill = Res("AccentBrush");
                ControllerPreview.Opacity = 1.0;
            }
            else if (on)
            {
                PreviewStateText.Text = "Starting controller…";
                PreviewStateText.Foreground = Res("YellowBrush");
                PreviewCaption.Text = "Connecting the virtual Xbox 360 pad. Your input goes live as soon as it is ready.";
                CaptionDot.Fill = Res("YellowBrush");
                ControllerPreview.Opacity = 0.84;
            }
            else
            {
                PreviewStateText.Text = "Preview · not live";
                PreviewStateText.Foreground = Res("DimBrush");
                PreviewCaption.Text = "Start mapping, then open your game. Unbound keys always pass through.";
                CaptionDot.Fill = Res("DimBrush");
                ControllerPreview.Opacity = 0.68;
            }
        }

        if (connected)
        {
            DriverDot.Fill = Res("AccentBrush");
            DriverStatusText.Text = "Virtual pad connected";
        }
        else if (!_controller.DriverPresent)
        {
            DriverDot.Fill = Res("WarmBrush");
            DriverStatusText.Text = "ViGEmBus not detected";
        }
        else
        {
            DriverDot.Fill = Res("GreenBrush");
            DriverStatusText.Text = "ViGEmBus ready · pad idle";
        }

        UpdateTrayState();
    }

    private void RefreshStickUi()
    {
        _loadingSlider = true;
        StickSlider.Value = _controller.Data.StickResponseMs;
        _loadingSlider = false;
        UpdateStickText(_controller.Data.StickResponseMs);
    }

    private void UpdateStickText(int milliseconds)
    {
        StickValueText.Text = $"{milliseconds} ms";
    }

    private void UpdateTabs()
    {
        SetTab(ButtonsTab, BindingCategory.Buttons);
        SetTab(DPadTab, BindingCategory.DPad);
        SetTab(SticksTab, BindingCategory.Sticks);
    }

    private void SetTab(Button button, BindingCategory category)
    {
        bool selected = _category == category;
        button.Background = Res(selected ? "AccentBrush" : "CardBrush");
        button.Foreground = Res(selected ? "AccentInkBrush" : "MutedBrush");
        button.BorderBrush = Res(selected ? "AccentBrush" : "BorderSoftBrush");
    }

    private void RefreshProfiles()
    {
        if (!_handlersAttached)
        {
            return;
        }

        ProfilesStack.Children.Clear();
        foreach (var profile in _controller.Data.Profiles)
        {
            bool selected = profile.Id == _controller.Data.SelectedProfileId;

            var content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var marker = new Ellipse
            {
                Width = 6,
                Height = 6,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Fill = selected ? Res("AccentInkBrush") : Brushes.Transparent,
                Stroke = selected ? null : Res("DimBrush"),
                StrokeThickness = 1,
            };
            Grid.SetColumn(marker, 0);
            content.Children.Add(marker);

            var label = new TextBlock
            {
                Text = profile.Name,
                FontSize = 12.3,
                FontWeight = FontWeights.SemiBold,
                Foreground = selected ? Res("AccentInkBrush") : Res("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetColumn(label, 1);
            content.Children.Add(label);

            var button = new Button
            {
                Style = (Style)FindResource("ProfileButtonStyle"),
                Content = content,
                Tag = profile.Id,
                Background = selected ? Res("AccentBrush") : Brushes.Transparent,
                BorderBrush = selected ? Res("AccentBrush") : Brushes.Transparent,
                Margin = new Thickness(0, 0, 0, 4),
                ToolTip = selected ? $"{profile.Name} (selected)" : $"Switch to {profile.Name}",
            };
            button.Click += ProfileButton_Click;
            ProfilesStack.Children.Add(button);
        }

        ProfilesCountText.Text = _controller.Data.Profiles.Count.ToString();
        NewProfileButton.IsEnabled = _controller.CanCreateProfile;
        DuplicateProfileButton.IsEnabled = _controller.CanCreateProfile;
        DeleteProfileButton.IsEnabled = _controller.CanDeleteProfile;
    }

    private void RefreshBindingRows()
    {
        if (!_handlersAttached)
        {
            return;
        }

        BindingsGrid.Children.Clear();
        _bindingDots.Clear();
        _dotStates.Clear();

        var bindings = _controller.SelectedProfile.Bindings;
        var frame = _controller.Engine.Frame;
        var capturer = _controller.CaptureControl;

        var cardBrush = Res("CardBrush");
        var borderBrush = Res("BorderSoftBrush");
        var dimBrush = Res("DimBrush");
        var warmBrush = Res("WarmBrush");
        var inkBrush = Res("AccentInkBrush");
        var warmBackground = new SolidColorBrush(Color.FromRgb(0x2A, 0x24, 0x1A));
        warmBackground.Freeze();

        foreach (var info in PadControls.InCategory(_category))
        {
            bool capturing = capturer == info.Control;
            bool hasBinding = bindings.TryGetValue(info.Control, out var binding);
            string keyName = hasBinding ? binding!.Name : "Unbound";

            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            bool active = PadControls.IsActive(frame, info.Control);
            dot.Fill = ControlBrush(info.Control, active);
            _dotStates[info.Control] = active;
            _bindingDots[info.Control] = dot;

            var label = new TextBlock
            {
                Text = info.Label,
                FontSize = 12.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = capturing ? warmBrush : Res("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = info.Label,
            };

            var keyButton = new Button
            {
                Content = capturing ? "Press…" : keyName,
                Style = (Style)FindResource("KeycapButtonStyle"),
                Tag = info.Control,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = capturing ? "Press Esc or F8 to cancel" : $"Click to rebind {info.Label}",
            };
            if (capturing)
            {
                keyButton.Background = warmBrush;
                keyButton.BorderBrush = warmBrush;
                keyButton.Foreground = inkBrush;
            }

            keyButton.Click += BindingKey_Click;

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(dot, 0);
            Grid.SetColumn(label, 1);
            Grid.SetColumn(keyButton, 2);
            label.Margin = new Thickness(0, 0, 6, 0);
            rowGrid.Children.Add(dot);
            rowGrid.Children.Add(label);
            rowGrid.Children.Add(keyButton);

            var row = new Border
            {
                Child = rowGrid,
                Background = capturing ? warmBackground : cardBrush,
                BorderBrush = capturing ? warmBrush : borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 6, 6, 6),
                Margin = new Thickness(4),
                SnapsToDevicePixels = true,
            };
            BindingsGrid.Children.Add(row);
        }

        // First paint should show live dots even if no animation frame has ticked yet.
        UpdateLivePreview();
    }

    private void UpdateLivePreview()
    {
        if (!_handlersAttached)
        {
            return;
        }

        var frame = _controller.Engine.Frame;
        ControllerPreview.SetFrame(frame);

        foreach (var pair in _bindingDots)
        {
            bool active = PadControls.IsActive(frame, pair.Key);
            if (_dotStates.TryGetValue(pair.Key, out bool previous) && previous == active)
            {
                continue;
            }

            _dotStates[pair.Key] = active;
            pair.Value.Fill = ControlBrush(pair.Key, active);
        }
    }

    private void ToggleMappingButton_Click(object sender, RoutedEventArgs e)
    {
        _controller.ToggleMapping();
    }

    private void CategoryTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }
            || !Enum.TryParse<BindingCategory>(tag, out var category)
            || _category == category)
        {
            return;
        }

        if (_controller.CaptureControl.HasValue)
        {
            _controller.CancelCapture();
        }

        _category = category;
        UpdateTabs();
        RefreshBindingRows();
    }

    private void BindingKey_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PadControl control })
        {
            return;
        }

        if (_controller.CaptureControl == control)
        {
            _controller.CancelCapture();
        }
        else
        {
            _controller.BeginCapture(control);
        }
    }

    private void CaptureCancelButton_Click(object sender, RoutedEventArgs e)
    {
        _controller.CancelCapture();
    }

    private void ProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string profileId })
        {
            _controller.SelectProfile(profileId);
        }
    }

    private void NewProfileButton_Click(object sender, RoutedEventArgs e)
    {
        _controller.NewProfile();
    }

    private void DuplicateProfileButton_Click(object sender, RoutedEventArgs e)
    {
        _controller.DuplicateProfile();
    }

    private void DeleteProfileButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_controller.CanDeleteProfile)
        {
            return;
        }

        var profile = _controller.SelectedProfile;
        MessageBoxResult answer;
        using (_controller.SuspendKeyboard())
        {
            answer = MessageBox.Show(
                this,
                $"Delete profile \"{profile.Name}\"?\n\nIts keyboard bindings will be removed. This cannot be undone.",
                "KeyGrip — Delete profile",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
        }

        if (answer == MessageBoxResult.Yes)
        {
            _controller.DeleteSelectedProfile();
        }
    }

    private void ResetProfileButton_Click(object sender, RoutedEventArgs e)
    {
        var profile = _controller.SelectedProfile;
        MessageBoxResult answer;
        using (_controller.SuspendKeyboard())
        {
            answer = MessageBox.Show(
                this,
                $"Reset \"{profile.Name}\" to the default bindings?\n\nYour custom bindings in this profile will be replaced.",
                "KeyGrip — Reset bindings",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
        }

        if (answer == MessageBoxResult.Yes)
        {
            _controller.ResetSelectedProfile();
        }
    }

    private void StickSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_controller is null || _loadingSlider)
        {
            return;
        }

        int milliseconds = (int)Math.Round(e.NewValue);
        UpdateStickText(milliseconds);
        _controller.SetStickResponse(milliseconds);
    }

    private void OpenDriverButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = DriverDetector.ReleasesUrl,
                UseShellExecute = true,
            });
        }
        catch (Exception exception)
        {
            ShowToast($"Could not open the browser: {exception.Message}");
        }
    }

    private void ShowToast(string message, double seconds = 2.9)
    {
        if (_closing)
        {
            return;
        }

        _toastGeneration++;
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        Toast.BeginAnimation(OpacityProperty, fadeIn);

        _toastTimer.Stop();
        _toastTimer.Interval = TimeSpan.FromSeconds(seconds);
        _toastTimer.Start();
    }

    private void ToastTimer_Tick(object? sender, EventArgs e)
    {
        _toastTimer.Stop();
        int generation = _toastGeneration;
        var fadeOut = new DoubleAnimation(Toast.Opacity, 0.0, TimeSpan.FromMilliseconds(190));
        fadeOut.Completed += (_, _) =>
        {
            if (generation != _toastGeneration)
            {
                return;
            }

            Toast.BeginAnimation(OpacityProperty, null);
            Toast.Opacity = 0;
            Toast.Visibility = Visibility.Collapsed;
        };
        Toast.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void CreateTrayIcon()
    {
        try
        {
            _trayIconHandle = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
            _trayIcon = new Forms.NotifyIcon
            {
                Icon = _trayIconHandle ?? Drawing.SystemIcons.Application,
                Text = "KeyGrip — Paused",
                Visible = true,
            };

            _trayMenu = new Forms.ContextMenuStrip();
            var openItem = new Forms.ToolStripMenuItem("Open KeyGrip");
            openItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            _trayMenu.Items.Add(openItem);

            _trayToggleItem = new Forms.ToolStripMenuItem("Start mapping (F8)");
            _trayToggleItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => _controller.ToggleMapping()));
            _trayMenu.Items.Add(_trayToggleItem);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());

            var exitItem = new Forms.ToolStripMenuItem("Exit KeyGrip");
            exitItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(Close));
            _trayMenu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
        }
        catch
        {
            // The tray icon is a convenience. The app works normally if it is unavailable.
            DisposeTrayIcon();
        }
    }

    private void UpdateTrayState()
    {
        if (_trayIcon is null)
        {
            return;
        }

        _trayIcon.Text = _controller.CaptureControl.HasValue
            ? "KeyGrip — Binding a key"
            : _controller.IsRunning
                ? "KeyGrip — Mapping live"
                : _controller.IsMappingOn
                    ? "KeyGrip — Starting controller"
                    : "KeyGrip — Paused";

        if (_trayToggleItem is not null)
        {
            _trayToggleItem.Text = _controller.IsMappingOn
                ? "Pause mapping (F8)"
                : "Start mapping (F8)";
            _trayToggleItem.Enabled = !_controller.IsCapturing;
        }
    }

    private void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Focus();
    }

    private void DisposeTrayIcon()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _trayMenu?.Dispose();
        _trayMenu = null;
        _trayIconHandle?.Dispose();
        _trayIconHandle = null;
    }

    private void TryEnableDarkTitleBar()
    {
        try
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            int enabled = 1;
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
            }
        }
        catch
        {
            // A light title bar is harmless on older Windows builds.
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
