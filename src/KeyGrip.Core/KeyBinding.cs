using System.Text.Json.Serialization;

namespace KeyGrip.Core;

/// <summary>
/// Identity of a physical key. Scan-code keys ignore the virtual key because the active
/// keyboard layout can change the letter produced by the same physical key.
/// </summary>
public readonly record struct KeyId(int ScanCode, bool Extended, int VirtualKey)
{
    public static KeyId From(int scanCode, bool extended, int virtualKey) =>
        scanCode > 0 ? new KeyId(scanCode, extended, 0) : new KeyId(0, false, virtualKey);

    public bool IsScanCodeBased => ScanCode > 0;
}

public readonly record struct KeyEvent(
    int VirtualKey,
    int ScanCode,
    bool Extended,
    bool IsKeyDown,
    bool IsRepeat)
{
    public KeyId Id => KeyId.From(ScanCode, Extended, VirtualKey);
}

public sealed record KeyBinding
{
    public int ScanCode { get; init; }
    public bool Extended { get; init; }
    public int VirtualKey { get; init; }
    public string Name { get; init; } = "";

    [JsonIgnore]
    public KeyId Id => KeyId.From(ScanCode, Extended, VirtualKey);

    [JsonIgnore]
    public bool IsScanCodeBased => ScanCode > 0;

    public static KeyBinding FromKeyEvent(KeyEvent keyEvent) => new()
    {
        ScanCode = keyEvent.ScanCode,
        Extended = keyEvent.Extended,
        VirtualKey = keyEvent.VirtualKey,
        Name = KeyNames.GetDisplayName(keyEvent.ScanCode, keyEvent.Extended, keyEvent.VirtualKey),
    };

    public KeyBinding WithName(string name) => this with { Name = name };
}
