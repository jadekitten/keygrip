namespace KeyGrip.Core;

/// <summary>A complete, immutable snapshot of the virtual controller's state.</summary>
public readonly record struct PadFrame(
    ushort Buttons,
    byte LeftTrigger,
    byte RightTrigger,
    short LeftX,
    short LeftY,
    short RightX,
    short RightY)
{
    public static PadFrame Neutral => default;
}
