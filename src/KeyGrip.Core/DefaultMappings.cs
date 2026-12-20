namespace KeyGrip.Core;

public static class DefaultMappings
{
    public const int DefaultStickResponseMs = 55;
    public const int MaxStickResponseMs = 200;

    private static KeyBinding Key(int virtualKey, int scanCode, string name, bool extended = false) =>
        new() { VirtualKey = virtualKey, ScanCode = scanCode, Extended = extended, Name = name };

    /// <summary>The default global start/pause key. Users can replace it in the app.</summary>
    public static KeyBinding CreatePauseHotkey() => Key(KeyNames.F8VirtualKey, KeyNames.F8ScanCode, "F8");

    /// <summary>A complete, practical starter layout for keyboard-only play.</summary>
    public static IReadOnlyDictionary<PadControl, KeyBinding> CreateBindings() =>
        new Dictionary<PadControl, KeyBinding>
        {
            [PadControl.A] = Key(0x20, 0x39, "Space"),
            [PadControl.B] = Key(0x5A, 0x2C, "Z"),
            [PadControl.X] = Key(0x45, 0x12, "E"),
            [PadControl.Y] = Key(0x52, 0x13, "R"),
            [PadControl.LeftBumper] = Key(0x51, 0x10, "Q"),
            [PadControl.RightBumper] = Key(0x54, 0x14, "T"),
            [PadControl.LeftTrigger] = Key(0x31, 0x02, "1"),
            [PadControl.RightTrigger] = Key(0x32, 0x03, "2"),
            [PadControl.Back] = Key(0x09, 0x0F, "Tab"),
            [PadControl.Start] = Key(0x0D, 0x1C, "Enter"),
            [PadControl.LeftStickClick] = Key(0x43, 0x2E, "C"),
            [PadControl.RightStickClick] = Key(0x56, 0x2F, "V"),

            [PadControl.DPadUp] = Key(0x26, 0x48, "Up", extended: true),
            [PadControl.DPadDown] = Key(0x28, 0x50, "Down", extended: true),
            [PadControl.DPadLeft] = Key(0x25, 0x4B, "Left", extended: true),
            [PadControl.DPadRight] = Key(0x27, 0x4D, "Right", extended: true),

            [PadControl.LeftStickUp] = Key(0x57, 0x11, "W"),
            [PadControl.LeftStickDown] = Key(0x53, 0x1F, "S"),
            [PadControl.LeftStickLeft] = Key(0x41, 0x1E, "A"),
            [PadControl.LeftStickRight] = Key(0x44, 0x20, "D"),
            [PadControl.RightStickUp] = Key(0x49, 0x17, "I"),
            [PadControl.RightStickDown] = Key(0x4B, 0x25, "K"),
            [PadControl.RightStickLeft] = Key(0x4A, 0x24, "J"),
            [PadControl.RightStickRight] = Key(0x4C, 0x26, "L"),
        };

    public static MappingProfile CreateProfile(string id, string name) => new()
    {
        Id = id,
        Name = name,
        Bindings = new Dictionary<PadControl, KeyBinding>(CreateBindings()),
    };
}
