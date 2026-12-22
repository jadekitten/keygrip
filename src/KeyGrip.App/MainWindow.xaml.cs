using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    private HelpWindow? _helpWindow;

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
        UpdatePauseKeyUi();
        CreateTrayIcon();
        Loaded += MainWindow_Loaded;
    }

    internal void StartMappingForAutomation()
    {
        _controller.SetMappingOn(true);
    }

    internal HelpWindow CreateHelpWindow(string? topicId = null) =>
        new(_controller, topicId) { Owner = this };

    private void OpenHelp(string? topicId)
    {
        if (_helpWindow is { IsVisible: true })
        {
            _helpWindow.Activate();
            _helpWindow.ShowTopic(topicId);
            return;
        }

        // Help is a reading/search mode: let every key reach the Help window (so the
        // search box works) and clear held controls until the window is closed.
        using (_controller.SuspendKeyboard())
        {
            var help = CreateHelpWindow(topicId);
            _helpWindow = help;
            try
            {
                help.ShowDialog();
            }
            finally
            {
                _helpWindow = null;
            }
        }
    }

    private void HelpLink_Click(object sender, RoutedEventArgs e)
    {
        string? topicId = (sender as FrameworkElement)?.Tag as string;
        OpenHelp(topicId ?? "overview");
    }

    private void OpenSafetyHelp_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenHelp("virtual-pad");
    }

    private void OpenDriverHelp_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenHelp("driver");
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            OpenHelp("overview");
            e.Handled = true;
        }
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
                       $"capturing={(_controller.IsCapturing ? 1 : 0)} " +
                       $"controller={(_controller.CaptureControl?.ToString() ?? (_controller.IsCapturingPauseKey ? "pause-key" : "-"))} " +
                       $"pause={(_controller.Data.PauseHotkey.Name.Contains(' ') ? _controller.Data.PauseHotkey.Name.Replace(' ', '_') : _controller.Data.PauseHotkey.Name)} " +
                       $"help={(_helpWindow is { IsVisible: true } ? 1 : 0)} " +
                       $"error={_controller.OutputError ?? "-"}";

            case "CAPTURE" when parts.Length >= 2
                                && Enum.TryParse<PadControl>(parts[1], ignoreCase: true, out var control):
                _controller.BeginCapture(control);
                return $"OK capturing={control}";

            case "CAPTUREPAUSE":
                _controller.BeginPauseKeyCapture();
                return "OK capturing=pause-key";

            case "OPENHELP" when parts.Length >= 2:
                string helpTopic = parts[1];
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => OpenHelp(helpTopic)));
                return $"OK opening-help={helpTopic}";

            case "CLOSEHELP":
                int closedHelpWindows = 0;
                foreach (HelpWindow helpWindow in Application.Current.Windows.OfType<HelpWindow>().ToArray())
                {
                    closedHelpWindows++;
                    helpWindow.Close();
                }

                return $"OK closed-help={closedHelpWindows}";

            case "BYE":
                return "BYE";

            default:
                return "ERR usage: KEY <down|up> <vk> <scan> <0|1> | CAPTURE <control> | CAPTUREPAUSE | OPENHELP <topic> | CLOSEHELP | STATUS | BYE";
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
        WindowHelpers.TryEnableDarkTitleBar(this);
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
        _helpWindow?.Close();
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

    private static string DescribeControl(PadControlInfo info)
    {
        string what = info.Control switch
        {
            PadControl.A => "A button — the bottom face button, green in the preview",
            PadControl.B => "B button — the right face button, red in the preview",
            PadControl.X => "X button — the left face button, blue in the preview",
            PadControl.Y => "Y button — the top face button, yellow in the preview",
            PadControl.LeftBumper => "Left bumper (LB) — the upper-left shoulder button",
            PadControl.RightBumper => "Right bumper (RB) — the upper-right shoulder button",
            PadControl.LeftTrigger => "Left trigger (LT) — an analog trigger on a controller, but digital on a keyboard",
            PadControl.RightTrigger => "Right trigger (RT) — an analog trigger on a controller, but digital on a keyboard",
            PadControl.Back => "Back button — the small left centre button; many games use it for maps or menus",
            PadControl.Start => "Start button — the small right centre button; many games use it to pause",
            PadControl.LeftStickClick => "Left stick click (L3) — pressing the left stick down like a button",
            PadControl.RightStickClick => "Right stick click (R3) — pressing the right stick down like a button",
            _ => info.Label,
        };

        string behavior = info.Category switch
        {
            BindingCategory.Sticks =>
                "Holding its key deflects the analog stick. A short hold ramps toward full tilt; two adjacent directions give a normalized diagonal; opposite directions cancel.",
            _ when info.IsTrigger => "Held sends 255; released sends 0.",
            BindingCategory.DPad => "Held presses that D-pad direction; released clears it.",
            _ => "Held presses the control; releasing the key releases it.",
        };

        return $"{what}. {behavior} Click the keycap to change its key, or open the ? help beside Button bindings for the full guide.";
    }

    private void UpdateStateUi()
    {
        if (!_handlersAttached)
        {
            return;
        }

        bool on = _controller.IsMappingOn;
        bool connected = _controller.Output.IsConnected;
        bool capturing = _controller.IsCapturing;
        bool capturingPause = _controller.IsCapturingPauseKey;
        string pauseKey = _controller.Data.PauseHotkey.Name;

        if (capturing)
        {
            StatusText.Text = capturingPause ? "Choosing pause key" : "Binding a key";
            StatusDot.Fill = Res("WarmBrush");
            StatusPill.ToolTip = capturingPause
                ? $"Choosing a pause key: held controls are released and mapping is paused. Press a new key; Esc or Cancel keeps {pauseKey}."
                : "Binding a key: held controls are released and mapping is paused while KeyGrip waits for the new key. Press Esc or Cancel to keep the current binding.";
            ToggleMappingText.Text = capturingPause ? "Choosing…" : "Binding…";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = false;
            ToggleMappingButton.ToolTip = "Finish or cancel key capture before starting or pausing mapping.";
        }
        else if (on && connected)
        {
            StatusText.Text = "Mapping live";
            StatusDot.Fill = Res("AccentBrush");
            StatusPill.ToolTip = $"Mapping live: mapped keys are swallowed and sent to the virtual Xbox 360 pad. Unmapped keys pass straight through. Press {pauseKey} or Pause mapping to stop.";
            ToggleMappingText.Text = "Pause mapping";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = true;
            ToggleMappingButton.ToolTip = $"Pause mapping ({pauseKey}): release held controls, disconnect the virtual pad, and let every key through again.";
        }
        else if (on)
        {
            StatusText.Text = "Starting controller…";
            StatusDot.Fill = Res("YellowBrush");
            StatusPill.ToolTip = "Starting the virtual controller. Mapped keys are already being held back; input goes live as soon as the pad is connected.";
            ToggleMappingText.Text = "Pause mapping";
            ToggleIcon.Text = "\uE769";
            ToggleMappingButton.IsEnabled = true;
            ToggleMappingButton.ToolTip = $"Pause mapping ({pauseKey}): cancel startup, release held controls, and let every key through.";
        }
        else
        {
            StatusText.Text = "Paused";
            StatusDot.Fill = Res("DimBrush");
            StatusPill.ToolTip = $"Paused: every key passes straight through and no virtual pad is connected. Press {pauseKey} or Start mapping to go live.";
            ToggleMappingText.Text = "Start mapping";
            ToggleIcon.Text = "\uE768";
            ToggleMappingButton.IsEnabled = string.IsNullOrEmpty(_controller.HookError);
            ToggleMappingButton.ToolTip = $"Start mapping ({pauseKey}): connect the virtual Xbox 360 pad and send mapped keys to it. Unmapped keys still pass through.";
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

        if (capturing)
        {
            CaptureBanner.Visibility = Visibility.Visible;
            if (capturingPause)
            {
                CaptureTitle.Text = "Press a new pause key";
                CaptureHintText.Text = $"Esc or Cancel keeps {pauseKey} · mapping pauses while you choose";
            }
            else if (_controller.CaptureControl is PadControl target)
            {
                CaptureTitle.Text = $"Press a key for {PadControls.Get(target).Label}";
                CaptureHintText.Text = "Esc or Cancel keeps the current binding · mapping pauses while you choose";
            }

            PreviewStateText.Text = "Waiting for a key…";
            PreviewStateText.Foreground = Res("WarmBrush");
            PreviewCaption.Text = capturingPause
                ? $"Choose a new key for start/pause. {pauseKey} stays active if you cancel."
                : "Mapping is paused while you choose a key. Press Esc or Cancel to keep the current binding.";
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

        UpdatePauseKeyUi();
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
        string feel = milliseconds == 0
            ? "Instant: movement starts and stops immediately."
            : milliseconds <= 70
                ? "Quick response with a short, comfortable ramp."
                : milliseconds <= 160
                    ? "Smooth movement for cameras and steering."
                    : "Slowest setting: deliberate, smooth movement.";
        StickSlider.ToolTip =
            $"Stick response: {milliseconds} ms. {feel}\n" +
            "This is how long an analog stick takes to reach full tilt (or return to centre) after its keys change. " +
            "0 ms is instant; 200 ms is smoothest. Default: 55 ms. Click the ? beside Stick response for guidance.";
    }

    private void UpdatePauseKeyUi()
    {
        string pauseKey = _controller.Data.PauseHotkey.Name;
        bool capturingPause = _controller.IsCapturingPauseKey;

        PauseKeyButton.Content = capturingPause ? "Press…" : pauseKey;
        if (capturingPause)
        {
            PauseKeyButton.Background = Res("WarmBrush");
            PauseKeyButton.Foreground = Res("AccentInkBrush");
            PauseKeyButton.BorderBrush = Res("WarmBrush");
        }
        else
        {
            PauseKeyButton.ClearValue(BackgroundProperty);
            PauseKeyButton.ClearValue(ForegroundProperty);
            PauseKeyButton.ClearValue(BorderBrushProperty);
        }

        PauseKeyChangeButton.Content = capturingPause ? "Cancel" : "Change";
        PauseKeyHint.Text = capturingPause
            ? $"Press the new pause key… Esc or Cancel keeps {pauseKey}. It starts or pauses mapping from any app."
            : _controller.IsMappingOn
                ? $"Press {pauseKey} anywhere to pause or resume. Mapped keys are only swallowed while live."
                : $"Press {pauseKey} anywhere to start. Mapped keys are swallowed only while live.";
        PauseKeyButton.ToolTip = capturingPause
            ? $"Waiting for a new pause key. Press Esc or click Cancel to keep {pauseKey}."
            : $"{pauseKey} is the current global pause key. Click, then press the key you want to use instead. It must not be used by any controller binding. Esc cancels.";
        PauseKeyChangeButton.ToolTip = capturingPause
            ? $"Cancel changing the pause key and keep {pauseKey}."
            : $"Choose a new global pause key. The current key is {pauseKey}. The new key is saved automatically and must not be used by any controller binding.";
        PauseCard.ToolTip = capturingPause
            ? $"Choose a new pause key. Held controls are released while you choose; Esc or Cancel keeps {pauseKey}."
            : $"Your pause key is {pauseKey}. Press it anywhere to start or pause mapping, even while KeyGrip is minimized. Click Change to choose another key, or click the card for the full virtual-pad and safety guide.";
    }

    private void PauseKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_controller.IsCapturingPauseKey)
        {
            _controller.CancelCapture();
        }
        else
        {
            _controller.BeginPauseKeyCapture();
        }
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
                ToolTip = selected
                    ? $"{profile.Name} is the active profile. Its 24 bindings and selection are saved automatically. Click for the Profiles help topic."
                    : $"Switch to {profile.Name}. Its bindings load immediately; held controls are cleared first. Click for the Profiles help topic.",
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
                ToolTip = DescribeControl(info),
            };
            ToolTipService.SetInitialShowDelay(label, 280);
            ToolTipService.SetShowDuration(label, 30000);

            var keyButton = new Button
            {
                Content = capturing ? "Press…" : keyName,
                Style = (Style)FindResource("KeycapButtonStyle"),
                Tag = info.Control,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = capturing
                    ? $"Waiting for a key for {info.Label}. Press Esc or click Cancel to leave the current binding unchanged."
                    : $"Click to rebind {info.Label}. Current key: {keyName}. Mapping pauses while you capture; the next key is assigned and saved immediately. If that key already belongs to another control, the bindings swap. The pause key cannot be assigned here. Esc or Cancel keeps the current binding.",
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

        if (_controller.IsCapturing)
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

            _trayToggleItem = new Forms.ToolStripMenuItem($"Start mapping ({_controller.Data.PauseHotkey.Name})");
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

        _trayIcon.Text = _controller.IsCapturingPauseKey
            ? "KeyGrip — Choosing pause key"
            : _controller.CaptureControl.HasValue
                ? "KeyGrip — Binding a key"
                : _controller.IsRunning
                    ? "KeyGrip — Mapping live"
                    : _controller.IsMappingOn
                        ? "KeyGrip — Starting controller"
                        : "KeyGrip — Paused";

        if (_trayToggleItem is not null)
        {
            string pauseKey = _controller.Data.PauseHotkey.Name;
            _trayToggleItem.Text = _controller.IsMappingOn
                ? $"Pause mapping ({pauseKey})"
                : $"Start mapping ({pauseKey})";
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

    /// <summary>
    /// Takes the icon out of the tray. Windows leaves an icon behind (until the mouse passes over it) if the app that
    /// made it ends without doing this, so the app also calls this when Windows signs out or shuts down, and on a crash.
    /// </summary>
    internal void DisposeTrayIcon()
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

}
