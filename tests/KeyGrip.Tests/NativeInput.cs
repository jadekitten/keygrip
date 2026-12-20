using System.Runtime.InteropServices;

namespace KeyGrip.Tests;

[StructLayout(LayoutKind.Sequential)]
internal struct XInputGamepad
{
    public ushort Buttons;
    public byte LeftTrigger;
    public byte RightTrigger;
    public short LeftX;
    public short LeftY;
    public short RightX;
    public short RightY;
}

[StructLayout(LayoutKind.Sequential)]
internal struct XInputState
{
    public uint PacketNumber;
    public XInputGamepad Gamepad;
}

internal readonly record struct XInputReading(
    bool Connected,
    uint PacketNumber,
    ushort Buttons,
    byte LeftTrigger,
    byte RightTrigger,
    short LeftX,
    short LeftY,
    short RightX,
    short RightY)
{
    public static XInputReading Disconnected => new(false, 0, 0, 0, 0, 0, 0, 0, 0);
    public bool IsNeutral =>
        Connected && Buttons == 0 && LeftTrigger == 0 && RightTrigger == 0
        && LeftX == 0 && LeftY == 0 && RightX == 0 && RightY == 0;
}

internal static class XInputProbe
{
    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint userIndex, out XInputState state);

    public static XInputReading Read(int index)
    {
        if (index is < 0 or > 3)
        {
            return XInputReading.Disconnected;
        }

        try
        {
            uint result = XInputGetState((uint)index, out var state);
            if (result != 0)
            {
                return XInputReading.Disconnected;
            }

            var gamepad = state.Gamepad;
            return new XInputReading(
                true,
                state.PacketNumber,
                gamepad.Buttons,
                gamepad.LeftTrigger,
                gamepad.RightTrigger,
                gamepad.LeftX,
                gamepad.LeftY,
                gamepad.RightX,
                gamepad.RightY);
        }
        catch (DllNotFoundException)
        {
            return XInputReading.Disconnected;
        }
    }

    public static XInputReading[] Snapshot()
    {
        var result = new XInputReading[4];
        for (int index = 0; index < result.Length; index++)
        {
            result[index] = Read(index);
        }

        return result;
    }
}

internal static class SendInputDriver
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, Input[] inputs, int inputSize);

    public static void KeyDown(int virtualKey, int scanCode, bool extended = false)
    {
        Send(KeyInput(virtualKey, scanCode, extended, up: false));
    }

    public static void KeyUp(int virtualKey, int scanCode, bool extended = false)
    {
        Send(KeyInput(virtualKey, scanCode, extended, up: true));
    }

    public static void Press(int virtualKey, int scanCode, bool extended = false, int holdMs = 40)
    {
        KeyDown(virtualKey, scanCode, extended);
        Thread.Sleep(holdMs);
        KeyUp(virtualKey, scanCode, extended);
    }

    private static Input KeyInput(int virtualKey, int scanCode, bool extended, bool up)
    {
        uint flags = up ? KEYEVENTF_KEYUP : 0;
        if (extended)
        {
            flags |= 0x0001;
        }

        return new Input
        {
            Type = INPUT_KEYBOARD,
            Data = new InputUnion
            {
                Keyboard = new KeyboardInput
                {
                    VirtualKey = (ushort)virtualKey,
                    ScanCode = (ushort)scanCode,
                    Flags = flags,
                },
            },
        };
    }

    private static void Send(Input input)
    {
        var inputs = new[] { input };
        uint sent = SendInput(1, inputs, Marshal.SizeOf<Input>());
        if (sent != 1)
        {
            throw new InvalidOperationException(
                $"SendInput sent {sent} event(s); Win32 error {Marshal.GetLastWin32Error()}.");
        }
    }
}
