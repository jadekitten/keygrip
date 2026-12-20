using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KeyGrip.Core;

/// <summary>
/// A global WH_KEYBOARD_LL hook. The callback decides whether a key is swallowed;
/// returning false lets it reach whichever application currently has focus.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_EXTENDED = 0x01;
    private const uint LLKHF_UP = 0x80;

    private readonly LowLevelKeyboardProc _callback;
    private readonly HashSet<KeyId> _downKeys = new();
    private IntPtr _hookHandle;
    private bool _disposed;

    public KeyboardHook()
    {
        _callback = HookCallback;
    }

    /// <summary>
    /// Receives every key transition. Return true to swallow the key.
    /// The callback runs on the UI thread inside the hook and must stay fast.
    /// </summary>
    public Func<KeyEvent, bool>? OnKey { get; set; }

    public event Action<Exception>? CallbackFailed;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_hookHandle != IntPtr.Zero)
        {
            return;
        }

        IntPtr module = GetModuleHandleW(null);
        _hookHandle = SetWindowsHookExW(WH_KEYBOARD_LL, _callback, module, 0);
        if (_hookHandle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows rejected the keyboard hook.");
        }
    }

    public void Stop()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
            _downKeys.Clear();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0)
        {
            return CallNextHookEx(_hookHandle, code, wParam, lParam);
        }

        int message = wParam.ToInt32();
        bool isDown = message is WM_KEYDOWN or WM_SYSKEYDOWN;
        bool isUp = message is WM_KEYUP or WM_SYSKEYUP;
        if (!isDown && !isUp)
        {
            return CallNextHookEx(_hookHandle, code, wParam, lParam);
        }

        var data = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
        bool extended = (data.Flags & LLKHF_EXTENDED) != 0;
        var id = KeyId.From((int)(data.ScanCode & 0xFF), extended, (int)data.VirtualKey);
        bool isRepeat = isDown && !_downKeys.Add(id);
        if (isUp)
        {
            _downKeys.Remove(id);
        }

        var keyEvent = new KeyEvent(
            (int)(data.VirtualKey & 0xFF),
            (int)(data.ScanCode & 0xFF),
            extended,
            isDown,
            isRepeat);

        try
        {
            var handler = OnKey;
            if (handler is not null && handler(keyEvent))
            {
                return (IntPtr)1;
            }
        }
        catch (Exception exception)
        {
            // Never leave a swallowed key behind because app code misbehaved.
            CallbackFailed?.Invoke(exception);
        }

        return CallNextHookEx(_hookHandle, code, wParam, lParam);
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(
        int idHook,
        LowLevelKeyboardProc lpfn,
        IntPtr hMod,
        uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);
}
