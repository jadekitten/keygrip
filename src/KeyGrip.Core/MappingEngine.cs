namespace KeyGrip.Core;

/// <summary>
/// Converts held keyboard keys into controller state. Pure and clock-driven so the
/// mapping and analog ramp behavior can be tested without a real keyboard.
/// </summary>
public sealed class MappingEngine
{
    private readonly Dictionary<PadControl, KeyBinding> _bindings = new();
    private readonly Dictionary<KeyId, PadControl> _lookup = new();
    private readonly HashSet<KeyId> _heldKeys = new();
    private readonly HashSet<PadControl> _heldControls = new();

    private float _leftX, _leftY, _rightX, _rightY;
    private float _targetLeftX, _targetLeftY, _targetRightX, _targetRightY;
    private long _lastTimeMs;
    private PadFrame _frame = PadFrame.Neutral;

    public MappingEngine(long nowMs)
    {
        _lastTimeMs = nowMs;
    }

    public int StickResponseMs { get; private set; } = DefaultMappings.DefaultStickResponseMs;

    public PadFrame Frame => _frame;

    public IReadOnlyDictionary<PadControl, KeyBinding> Bindings => _bindings;

    public void SetStickResponse(int milliseconds)
    {
        StickResponseMs = Math.Clamp(milliseconds, 0, DefaultMappings.MaxStickResponseMs);
    }

    public bool IsMapped(KeyId keyId) => _lookup.ContainsKey(keyId);

    public void SetBindings(IReadOnlyDictionary<PadControl, KeyBinding> bindings, long nowMs)
    {
        var newLookup = new Dictionary<KeyId, PadControl>();
        foreach (var info in PadControls.All)
        {
            if (!bindings.TryGetValue(info.Control, out var binding))
            {
                throw new ArgumentException($"No binding for {info.Control}.", nameof(bindings));
            }

            if (KeyNames.IsReserved(binding))
            {
                throw new ArgumentException($"F8 is reserved and cannot be bound to {info.Control}.", nameof(bindings));
            }

            if (!newLookup.TryAdd(binding.Id, info.Control))
            {
                throw new ArgumentException($"The key '{binding.Name}' is bound more than once.", nameof(bindings));
            }
        }

        _bindings.Clear();
        foreach (var pair in bindings)
        {
            _bindings[pair.Key] = pair.Value;
        }

        _lookup.Clear();
        foreach (var pair in newLookup)
        {
            _lookup[pair.Key] = pair.Value;
        }

        Reset(nowMs);
    }

    public void Reset(long nowMs)
    {
        _heldKeys.Clear();
        _heldControls.Clear();
        _leftX = _leftY = _rightX = _rightY = 0f;
        _targetLeftX = _targetLeftY = _targetRightX = _targetRightY = 0f;
        _lastTimeMs = nowMs;
        _frame = PadFrame.Neutral;
    }

    /// <summary>
    /// Applies one key transition. Returns true when the immediately resulting pad frame
    /// differs from the previous frame. Stick motion continues through Advance.
    /// </summary>
    public bool HandleKey(in KeyEvent keyEvent, long nowMs)
    {
        if (keyEvent.IsRepeat)
        {
            return false;
        }

        var id = keyEvent.Id;
        if (keyEvent.IsKeyDown)
        {
            if (!_lookup.TryGetValue(id, out var control) || !_heldKeys.Add(id))
            {
                return false;
            }

            _heldControls.Add(control);
        }
        else
        {
            if (!_heldKeys.Remove(id))
            {
                return false;
            }

            if (!_lookup.TryGetValue(id, out var control))
            {
                return false;
            }

            _heldControls.Remove(control);
        }

        UpdateTargets();
        var before = _frame;
        StepAxes(nowMs);
        UpdateFrame();
        return _frame != before;
    }

    /// <summary>Advances analog smoothing to the supplied monotonic millisecond clock.</summary>
    public PadFrame Advance(long nowMs)
    {
        StepAxes(nowMs);
        UpdateFrame();
        return _frame;
    }

    private void UpdateTargets()
    {
        float lx = (_heldControls.Contains(PadControl.LeftStickRight) ? 1f : 0f)
                   - (_heldControls.Contains(PadControl.LeftStickLeft) ? 1f : 0f);
        float ly = (_heldControls.Contains(PadControl.LeftStickUp) ? 1f : 0f)
                   - (_heldControls.Contains(PadControl.LeftStickDown) ? 1f : 0f);
        Normalize(ref lx, ref ly);
        _targetLeftX = lx;
        _targetLeftY = ly;

        float rx = (_heldControls.Contains(PadControl.RightStickRight) ? 1f : 0f)
                   - (_heldControls.Contains(PadControl.RightStickLeft) ? 1f : 0f);
        float ry = (_heldControls.Contains(PadControl.RightStickUp) ? 1f : 0f)
                   - (_heldControls.Contains(PadControl.RightStickDown) ? 1f : 0f);
        Normalize(ref rx, ref ry);
        _targetRightX = rx;
        _targetRightY = ry;
    }

    private static void Normalize(ref float x, ref float y)
    {
        float magnitude = MathF.Sqrt(x * x + y * y);
        if (magnitude > 1f)
        {
            x /= magnitude;
            y /= magnitude;
        }
    }

    private void StepAxes(long nowMs)
    {
        long elapsed = nowMs - _lastTimeMs;
        if (elapsed < 0)
        {
            elapsed = 0;
        }

        if (nowMs > _lastTimeMs)
        {
            _lastTimeMs = nowMs;
        }

        if (StickResponseMs <= 0)
        {
            _leftX = _targetLeftX;
            _leftY = _targetLeftY;
            _rightX = _targetRightX;
            _rightY = _targetRightY;
            return;
        }

        float maxDistance = Math.Min(1f, elapsed / (float)StickResponseMs);
        if (maxDistance <= 0f)
        {
            return;
        }

        MoveToward(ref _leftX, ref _leftY, _targetLeftX, _targetLeftY, maxDistance);
        MoveToward(ref _rightX, ref _rightY, _targetRightX, _targetRightY, maxDistance);
    }

    private static void MoveToward(ref float x, ref float y, float targetX, float targetY, float maxDistance)
    {
        float dx = targetX - x;
        float dy = targetY - y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance <= maxDistance || distance < 0.00001f)
        {
            x = targetX;
            y = targetY;
            return;
        }

        float scale = maxDistance / distance;
        x += dx * scale;
        y += dy * scale;
    }

    private void UpdateFrame()
    {
        ushort buttons = 0;
        foreach (var control in _heldControls)
        {
            buttons |= PadControls.Get(control).ButtonMask;
        }

        byte leftTrigger = _heldControls.Contains(PadControl.LeftTrigger) ? (byte)255 : (byte)0;
        byte rightTrigger = _heldControls.Contains(PadControl.RightTrigger) ? (byte)255 : (byte)0;

        _frame = new PadFrame(
            buttons,
            leftTrigger,
            rightTrigger,
            ToAxis(_leftX),
            ToAxis(_leftY),
            ToAxis(_rightX),
            ToAxis(_rightY));
    }

    private static short ToAxis(float normalized)
    {
        normalized = Math.Clamp(normalized, -1f, 1f);
        double value = normalized < 0 ? normalized * 32768.0 : normalized * 32767.0;
        return (short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue);
    }
}
