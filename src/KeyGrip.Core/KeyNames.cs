using System.Runtime.InteropServices;
using System.Text;

namespace KeyGrip.Core;

public static class KeyNames
{
    public const int F8VirtualKey = 0x77;
    public const int F8ScanCode = 0x42;
    public const int EscapeVirtualKey = 0x1B;
    public const int EscapeScanCode = 0x01;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetKeyNameTextW(int lParam, StringBuilder lpString, int cchMaxCount);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

    /// <summary>Returns a readable name for a key, localized by Windows where available.</summary>
    public static string GetDisplayName(int scanCode, bool extended, int virtualKey)
    {
        if (virtualKey == 0x20)
        {
            return "Space";
        }

        var scan = scanCode & 0xFF;
        if (scan == 0 && virtualKey is > 0 and < 0x100)
        {
            scan = (int)(MapVirtualKeyW((uint)virtualKey, 0) & 0xFF);
        }

        if (scan != 0)
        {
            var buffer = new StringBuilder(64);
            int lParam = (scan << 16) | (extended ? (1 << 24) : 0);
            if (GetKeyNameTextW(lParam, buffer, buffer.Capacity) > 0)
            {
                var name = buffer.ToString().Trim();
                if (name.Length > 0)
                {
                    return name;
                }
            }
        }

        if (virtualKey > 0)
        {
            return $"Key {virtualKey:X2}";
        }

        return "Unnamed key";
    }

    public static bool IsEscape(in KeyEvent keyEvent) =>
        keyEvent.VirtualKey == EscapeVirtualKey || keyEvent.ScanCode == EscapeScanCode;

    public static bool IsEscape(KeyBinding binding) =>
        binding.VirtualKey == EscapeVirtualKey || binding.ScanCode == EscapeScanCode;
}
