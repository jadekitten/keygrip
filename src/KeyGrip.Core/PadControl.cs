namespace KeyGrip.Core;

/// <summary>Every input exposed by the virtual Xbox 360 controller.</summary>
public enum PadControl
{
    A,
    B,
    X,
    Y,
    LeftBumper,
    RightBumper,
    LeftTrigger,
    RightTrigger,
    Back,
    Start,
    LeftStickClick,
    RightStickClick,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
    LeftStickUp,
    LeftStickDown,
    LeftStickLeft,
    LeftStickRight,
    RightStickUp,
    RightStickDown,
    RightStickLeft,
    RightStickRight,
}

public enum BindingCategory
{
    Buttons,
    DPad,
    Sticks,
}

public enum StickAxis
{
    None,
    LeftX,
    LeftY,
    RightX,
    RightY,
}

/// <summary>Human-readable metadata and the XInput destination of a control.</summary>
public sealed record PadControlInfo(
    PadControl Control,
    string Label,
    string ShortLabel,
    BindingCategory Category,
    ushort ButtonMask = 0,
    bool IsTrigger = false,
    StickAxis Axis = StickAxis.None,
    int Direction = 0);

public static class PadControls
{
    // XInput button masks (the virtual Xbox 360 pad reports exactly these bits).
    public const ushort DPadUpMask = 0x0001;
    public const ushort DPadDownMask = 0x0002;
    public const ushort DPadLeftMask = 0x0004;
    public const ushort DPadRightMask = 0x0008;
    public const ushort BackMask = 0x0020;
    public const ushort StartMask = 0x0010;
    public const ushort LeftThumbMask = 0x0040;
    public const ushort RightThumbMask = 0x0080;
    public const ushort LeftBumperMask = 0x0100;
    public const ushort RightBumperMask = 0x0200;
    public const ushort AMask = 0x1000;
    public const ushort BMask = 0x2000;
    public const ushort XMask = 0x4000;
    public const ushort YMask = 0x8000;

    public static readonly IReadOnlyList<PadControlInfo> All =
    [
        new(PadControl.A, "A button", "A", BindingCategory.Buttons, AMask),
        new(PadControl.B, "B button", "B", BindingCategory.Buttons, BMask),
        new(PadControl.X, "X button", "X", BindingCategory.Buttons, XMask),
        new(PadControl.Y, "Y button", "Y", BindingCategory.Buttons, YMask),
        new(PadControl.LeftBumper, "L bumper", "LB", BindingCategory.Buttons, LeftBumperMask),
        new(PadControl.RightBumper, "R bumper", "RB", BindingCategory.Buttons, RightBumperMask),
        new(PadControl.LeftTrigger, "L trigger", "LT", BindingCategory.Buttons, IsTrigger: true),
        new(PadControl.RightTrigger, "R trigger", "RT", BindingCategory.Buttons, IsTrigger: true),
        new(PadControl.Back, "Back", "Back", BindingCategory.Buttons, BackMask),
        new(PadControl.Start, "Start", "Start", BindingCategory.Buttons, StartMask),
        new(PadControl.LeftStickClick, "L stick click", "LS", BindingCategory.Buttons, LeftThumbMask),
        new(PadControl.RightStickClick, "R stick click", "RS", BindingCategory.Buttons, RightThumbMask),

        new(PadControl.DPadUp, "D-pad up", "D-pad up", BindingCategory.DPad, DPadUpMask),
        new(PadControl.DPadDown, "D-pad down", "D-pad down", BindingCategory.DPad, DPadDownMask),
        new(PadControl.DPadLeft, "D-pad left", "D-pad left", BindingCategory.DPad, DPadLeftMask),
        new(PadControl.DPadRight, "D-pad right", "D-pad right", BindingCategory.DPad, DPadRightMask),

        new(PadControl.LeftStickUp, "L stick ↑", "LS up", BindingCategory.Sticks, Axis: StickAxis.LeftY, Direction: 1),
        new(PadControl.LeftStickDown, "L stick ↓", "LS down", BindingCategory.Sticks, Axis: StickAxis.LeftY, Direction: -1),
        new(PadControl.LeftStickLeft, "L stick ←", "LS left", BindingCategory.Sticks, Axis: StickAxis.LeftX, Direction: -1),
        new(PadControl.LeftStickRight, "L stick →", "LS right", BindingCategory.Sticks, Axis: StickAxis.LeftX, Direction: 1),
        new(PadControl.RightStickUp, "R stick ↑", "RS up", BindingCategory.Sticks, Axis: StickAxis.RightY, Direction: 1),
        new(PadControl.RightStickDown, "R stick ↓", "RS down", BindingCategory.Sticks, Axis: StickAxis.RightY, Direction: -1),
        new(PadControl.RightStickLeft, "R stick ←", "RS left", BindingCategory.Sticks, Axis: StickAxis.RightX, Direction: -1),
        new(PadControl.RightStickRight, "R stick →", "RS right", BindingCategory.Sticks, Axis: StickAxis.RightX, Direction: 1),
    ];

    private static readonly IReadOnlyDictionary<PadControl, PadControlInfo> ByControl =
        All.ToDictionary(info => info.Control);

    public static PadControlInfo Get(PadControl control) => ByControl[control];

    public static IEnumerable<PadControlInfo> InCategory(BindingCategory category) =>
        All.Where(info => info.Category == category);

    public static string CategoryTitle(BindingCategory category) => category switch
    {
        BindingCategory.Buttons => "Buttons",
        BindingCategory.DPad => "D-pad",
        BindingCategory.Sticks => "Sticks",
        _ => category.ToString(),
    };

    /// <summary>Whether the control is currently held or deflected in a pad frame.</summary>
    public static bool IsActive(PadFrame frame, PadControl control)
    {
        var info = Get(control);
        if (info.ButtonMask != 0)
        {
            return (frame.Buttons & info.ButtonMask) != 0;
        }

        if (info.IsTrigger)
        {
            return (control == PadControl.LeftTrigger ? frame.LeftTrigger : frame.RightTrigger) > 0;
        }

        short value = info.Axis switch
        {
            StickAxis.LeftX => frame.LeftX,
            StickAxis.LeftY => frame.LeftY,
            StickAxis.RightX => frame.RightX,
            StickAxis.RightY => frame.RightY,
            _ => 0,
        };

        return info.Direction > 0 ? value > 128 : value < -128;
    }
}
