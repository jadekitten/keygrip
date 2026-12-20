using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using KeyGrip.Core;

namespace KeyGrip.App;

/// <summary>
/// Connects keyboard input, mappings, profiles and the virtual pad. All public state is
/// owned by the UI thread; status callbacks from the pad worker are marshalled here.
/// </summary>
public sealed class AppController : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _saveTimer;

    private PadFrame _lastQueuedFrame = PadFrame.Neutral;
    private int _keyboardSuspendCount;
    private bool _savePending;
    private bool _initialized;
    private bool _disposed;

    public AppController(string? profilePath = null)
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        Store = new ProfileStore(profilePath);
        Data = Store.Load();

        Engine = new MappingEngine(Now);
        Engine.SetStickResponse(Data.StickResponseMs);
        Engine.SetBindings(SelectedProfile.Bindings, Now);

        Output = new VirtualPadOutput();
        Hook = new KeyboardHook();

        _tickTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(8),
        };
        _tickTimer.Tick += OnTick;

        _saveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350),
        };
        _saveTimer.Tick += OnSaveTimerTick;
    }

    public ProfileStore Store { get; }

    public MappingData Data { get; }

    public MappingEngine Engine { get; }

    public KeyboardHook Hook { get; }

    public VirtualPadOutput Output { get; }

    public MappingProfile SelectedProfile => Data.SelectedProfile;

    public bool DriverPresent => DriverDetector.IsViGEmBusInstalled();

    public bool IsMappingOn { get; private set; }

    public PadControl? CaptureControl { get; private set; }

    public string? OutputError { get; private set; }

    public string? HookError { get; private set; }

    public bool IsRunning => IsMappingOn && Output.IsConnected;

    public bool IsCapturing => CaptureControl.HasValue;

    public bool CanCreateProfile => Data.Profiles.Count < ProfileNormalizer.MaxProfiles;

    public bool CanDeleteProfile => Data.Profiles.Count > 1;

    public event Action? StateChanged;

    public event Action? BindingsChanged;

    public event Action? ProfilesChanged;

    public event Action<string>? Notice;

    private static long Now => Environment.TickCount64;

    public void Initialize()
    {
        if (_initialized || _disposed)
        {
            return;
        }

        _initialized = true;
        Hook.OnKey = HandleHookKey;
        Hook.CallbackFailed += OnHookCallbackFailed;
        Output.StatusChanged += OnOutputStatusChanged;

        try
        {
            Hook.Start();
            HookError = null;
        }
        catch (Exception exception)
        {
            HookError = $"Windows would not let KeyGrip capture the keyboard: {exception.Message}";
        }

        _tickTimer.Start();
        StateChanged?.Invoke();
    }

    public void ToggleMapping()
    {
        if (CaptureControl.HasValue)
        {
            EndCapture(notify: true);
            return;
        }

        SetMappingOn(!IsMappingOn);
    }

    /// <summary>
    /// Test transport entry point. It calls the same handler as the global hook, so an
    /// end-to-end harness can exercise F8, suppression and mapping without synthetic OS input.
    /// </summary>
    internal bool ProcessSimulatedKey(KeyEvent keyEvent) => HandleHookKey(keyEvent);

    public void SetMappingOn(bool on)
    {
        if (_disposed || IsMappingOn == on || _keyboardSuspendCount > 0)
        {
            return;
        }

        if (on && !string.IsNullOrEmpty(HookError))
        {
            EmitNotice(HookError);
            return;
        }

        if (on)
        {
            OutputError = null;
            Engine.SetStickResponse(Data.StickResponseMs);
            Engine.SetBindings(SelectedProfile.Bindings, Now);
            IsMappingOn = true;
            _lastQueuedFrame = PadFrame.Neutral;
            Output.RequestConnect();
            Output.RequestFrame(PadFrame.Neutral);
            EmitNotice("Mapping on. Press F8 to pause.");
        }
        else
        {
            IsMappingOn = false;
            Engine.Reset(Now);
            _lastQueuedFrame = PadFrame.Neutral;
            Output.RequestFrame(PadFrame.Neutral);
            Output.RequestDisconnect();
            EmitNotice("Mapping paused. Your keyboard is yours again.");
        }

        StateChanged?.Invoke();
    }

    public void BeginCapture(PadControl control)
    {
        if (_disposed || _keyboardSuspendCount > 0)
        {
            return;
        }

        CaptureControl = control;
        ResetEngineAndQueueNeutral();
        BindingsChanged?.Invoke();
        StateChanged?.Invoke();
    }

    public void CancelCapture()
    {
        if (CaptureControl.HasValue)
        {
            EndCapture(notify: true);
        }
    }

    public void SetStickResponse(int milliseconds)
    {
        milliseconds = Math.Clamp(milliseconds, 0, DefaultMappings.MaxStickResponseMs);
        if (Data.StickResponseMs == milliseconds)
        {
            return;
        }

        Data.StickResponseMs = milliseconds;
        Engine.SetStickResponse(milliseconds);
        ScheduleSave();
    }

    public void SelectProfile(string profileId)
    {
        if (_disposed || profileId == Data.SelectedProfileId
            || !Data.Profiles.Any(profile => profile.Id == profileId))
        {
            return;
        }

        EndCapture(notify: false);
        Data.SelectedProfileId = profileId;
        ApplySelectedProfile();
    }

    public MappingProfile? NewProfile()
    {
        if (_disposed)
        {
            return null;
        }

        if (!CanCreateProfile)
        {
            EmitNotice($"You can keep up to {ProfileNormalizer.MaxProfiles} profiles.");
            return null;
        }

        EndCapture(notify: false);
        var copy = SelectedProfile.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = MakeUniqueName("Profile");
        Data.Profiles.Add(copy);
        Data.SelectedProfileId = copy.Id;
        ApplySelectedProfile();
        EmitNotice($"New profile \"{copy.Name}\" starts with your current bindings.");
        return copy;
    }

    public MappingProfile? DuplicateProfile()
    {
        if (_disposed)
        {
            return null;
        }

        if (!CanCreateProfile)
        {
            EmitNotice($"You can keep up to {ProfileNormalizer.MaxProfiles} profiles.");
            return null;
        }

        EndCapture(notify: false);
        var source = SelectedProfile;
        var copy = source.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = MakeUniqueName($"Copy of {source.Name}");
        Data.Profiles.Add(copy);
        Data.SelectedProfileId = copy.Id;
        ApplySelectedProfile();
        EmitNotice($"Created \"{copy.Name}\".");
        return copy;
    }

    public void DeleteSelectedProfile()
    {
        if (_disposed || !CanDeleteProfile)
        {
            return;
        }

        EndCapture(notify: false);
        int index = Data.Profiles.IndexOf(SelectedProfile);
        var removed = SelectedProfile;
        Data.Profiles.RemoveAt(index);
        Data.SelectedProfileId = Data.Profiles[Math.Min(index, Data.Profiles.Count - 1)].Id;
        ApplySelectedProfile();
        EmitNotice($"Deleted \"{removed.Name}\".");
    }

    public void ResetSelectedProfile()
    {
        if (_disposed)
        {
            return;
        }

        EndCapture(notify: false);
        var profile = SelectedProfile;
        profile.Bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
        ApplySelectedProfile();
        EmitNotice($"\"{profile.Name}\" was reset to the default bindings.");
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            Store.Save(Data);
            _savePending = false;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            EmitNotice($"KeyGrip could not save your profiles: {exception.Message}");
        }
    }

    /// <summary>
    /// Temporarily lets every key through (for a confirmation dialog or text entry) and
    /// clears held pad input until the returned scope is disposed.
    /// </summary>
    public IDisposable SuspendKeyboard()
    {
        if (_disposed)
        {
            return EmptyScope.Instance;
        }

        if (_keyboardSuspendCount == 0)
        {
            EndCapture(notify: false);
        }

        _keyboardSuspendCount++;
        if (_keyboardSuspendCount == 1)
        {
            ResetEngineAndQueueNeutral();
            StateChanged?.Invoke();
        }

        return new KeyboardSuspendScope(this);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickTimer.Stop();
        _saveTimer.Stop();
        if (_savePending)
        {
            SaveNow();
        }

        Hook.OnKey = null;
        Hook.CallbackFailed -= OnHookCallbackFailed;
        Hook.Dispose();

        Output.StatusChanged -= OnOutputStatusChanged;
        Output.Dispose();
    }

    private bool HandleHookKey(KeyEvent keyEvent)
    {
        if (_keyboardSuspendCount > 0)
        {
            return false;
        }

        if (CaptureControl is PadControl target)
        {
            if (!keyEvent.IsKeyDown)
            {
                return true;
            }

            if (keyEvent.IsRepeat)
            {
                return true;
            }

            if (keyEvent.VirtualKey == KeyNames.EscapeVirtualKey)
            {
                EndCapture(notify: true);
                return true;
            }

            if (keyEvent.VirtualKey == KeyNames.F8VirtualKey || keyEvent.ScanCode == 0x42)
            {
                EndCapture(notify: false);
                EmitNotice("Capture cancelled. F8 is reserved for start / pause.");
                return true;
            }

            CompleteCapture(target, KeyBinding.FromKeyEvent(keyEvent));
            return true;
        }

        if (keyEvent.VirtualKey == KeyNames.F8VirtualKey || keyEvent.ScanCode == 0x42)
        {
            if (keyEvent.IsKeyDown && !keyEvent.IsRepeat)
            {
                ToggleMapping();
            }

            return true;
        }

        if (!IsMappingOn || !Engine.IsMapped(keyEvent.Id))
        {
            return false;
        }

        if (Engine.HandleKey(keyEvent, Now))
        {
            QueueEngineFrame();
        }

        return true;
    }

    private void CompleteCapture(PadControl target, KeyBinding newBinding)
    {
        var result = MappingEditor.Rebind(SelectedProfile.Bindings, target, newBinding);
        if (result.Outcome == RebindOutcome.Reserved)
        {
            EmitNotice("F8 is reserved for start / pause. Choose another key.");
            return;
        }

        var targetInfo = PadControls.Get(target);
        CaptureControl = null;
        ResetEngineForResume();
        SaveNow();
        StateChanged?.Invoke();
        BindingsChanged?.Invoke();

        switch (result.Outcome)
        {
            case RebindOutcome.Swapped when result.SwappedWith is PadControl other:
                EmitNotice(
                    $"{targetInfo.Label} is now {newBinding.Name}. {PadControls.Get(other).Label} took the old key.");
                break;
            case RebindOutcome.Unchanged:
                EmitNotice($"{targetInfo.Label} is already set to {newBinding.Name}.");
                break;
            default:
                EmitNotice($"{targetInfo.Label} → {newBinding.Name}");
                break;
        }
    }

    private void EndCapture(bool notify)
    {
        if (!CaptureControl.HasValue)
        {
            return;
        }

        CaptureControl = null;
        ResetEngineForResume();
        StateChanged?.Invoke();
        BindingsChanged?.Invoke();
        if (notify)
        {
            EmitNotice("Capture cancelled.");
        }
    }

    private void ApplySelectedProfile()
    {
        ResetEngineForResume();
        SaveNow();
        StateChanged?.Invoke();
        BindingsChanged?.Invoke();
        ProfilesChanged?.Invoke();
    }

    private void ResetEngineForResume()
    {
        Engine.SetStickResponse(Data.StickResponseMs);
        Engine.SetBindings(SelectedProfile.Bindings, Now);
        _lastQueuedFrame = PadFrame.Neutral;
        Output.RequestFrame(PadFrame.Neutral);
    }

    private void ResetEngineAndQueueNeutral()
    {
        Engine.Reset(Now);
        _lastQueuedFrame = PadFrame.Neutral;
        Output.RequestFrame(PadFrame.Neutral);
    }

    private void QueueEngineFrame()
    {
        var frame = Engine.Frame;
        if (frame != _lastQueuedFrame)
        {
            _lastQueuedFrame = frame;
            Output.RequestFrame(frame);
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (_disposed || !IsMappingOn || CaptureControl.HasValue || _keyboardSuspendCount > 0)
        {
            return;
        }

        var frame = Engine.Advance(Now);
        if (frame != _lastQueuedFrame)
        {
            _lastQueuedFrame = frame;
            Output.RequestFrame(frame);
        }
    }

    private void ScheduleSave()
    {
        _savePending = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void OnSaveTimerTick(object? sender, EventArgs e)
    {
        if (_savePending)
        {
            SaveNow();
        }
    }

    private void OnOutputStatusChanged(OutputStatus status)
    {
        if (_disposed || _dispatcher.HasShutdownStarted)
        {
            return;
        }

        try
        {
            _dispatcher.BeginInvoke(new Action(() => HandleOutputStatus(status)));
        }
        catch (TaskCanceledException)
        {
            // The window is closing.
        }
    }

    private void HandleOutputStatus(OutputStatus status)
    {
        if (_disposed)
        {
            return;
        }

        if (status.Error is not null)
        {
            OutputError = status.Error;
            if (IsMappingOn)
            {
                IsMappingOn = false;
                ResetEngineAndQueueNeutral();
            }
        }
        else if (status.Connected)
        {
            OutputError = null;
        }

        StateChanged?.Invoke();
    }

    private void OnHookCallbackFailed(Exception exception)
    {
        EmitNotice($"A key could not be processed: {exception.Message}");
    }

    private void EmitNotice(string message) => Notice?.Invoke(message);

    private string MakeUniqueName(string desired)
    {
        var cleaned = Regex.Replace(desired.Trim(), @"\s+", " ");
        if (cleaned.Length == 0)
        {
            cleaned = "Profile";
        }

        if (cleaned.Length > ProfileNormalizer.MaxProfileNameLength)
        {
            cleaned = cleaned[..ProfileNormalizer.MaxProfileNameLength].TrimEnd();
        }

        var existing = new HashSet<string>(
            Data.Profiles.Select(profile => profile.Name),
            StringComparer.OrdinalIgnoreCase);
        if (!existing.Contains(cleaned))
        {
            return cleaned;
        }

        for (int number = 2; ; number++)
        {
            string suffix = $" {number}";
            int stemLength = Math.Min(cleaned.Length, ProfileNormalizer.MaxProfileNameLength - suffix.Length);
            string candidate = cleaned[..stemLength].TrimEnd() + suffix;
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private void ResumeAfterKeyboardSuspend()
    {
        if (_keyboardSuspendCount == 0)
        {
            return;
        }

        _keyboardSuspendCount--;
        if (_keyboardSuspendCount == 0 && !_disposed)
        {
            ResetEngineForResume();
            StateChanged?.Invoke();
        }
    }

    private sealed class KeyboardSuspendScope : IDisposable
    {
        private AppController? _owner;

        public KeyboardSuspendScope(AppController owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.ResumeAfterKeyboardSuspend();
        }
    }

    private sealed class EmptyScope : IDisposable
    {
        public static readonly EmptyScope Instance = new();
        public void Dispose()
        {
        }
    }
}
