using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;
    private const ushort VirtualControl = 0x11;
    private const ushort VirtualInsert = 0x2D;
    private const ushort VirtualC = 0x43;
    private const uint ExtendedKey = 0x0001;
    private const uint KeyUp = 0x0002;
    private int registeredKey;
    internal event Action Pressed;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] internal static extern bool AllowSetForegroundWindow(int pid);

    internal HotkeyWindow()
    {
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
    }

    internal bool Register(int key)
    {
        if (registeredKey == key) return true;
        if (!RegisterHotKey(Handle, key, ModControl | ModShift | ModNoRepeat, (uint)key)) return false;
        Unregister();
        registeredKey = key;
        return true;
    }

    internal void Unregister()
    {
        if (registeredKey == 0) return;
        UnregisterHotKey(Handle, registeredKey);
        registeredKey = 0;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey && registeredKey != 0 && message.WParam.ToInt32() == registeredKey)
        {
            if (Pressed != null) Pressed();
            return;
        }
        base.WndProc(ref message);
    }

    internal static bool KeysReleased(int key)
    {
        return GetAsyncKeyState(key) >= 0 && GetAsyncKeyState(VirtualControl) >= 0
            && GetAsyncKeyState(0x10) >= 0 && GetAsyncKeyState(0x12) >= 0
            && GetAsyncKeyState(0x5B) >= 0 && GetAsyncKeyState(0x5C) >= 0;
    }

    internal static bool CopySelection(bool standardCopy)
    {
        ushort key = standardCopy ? VirtualC : VirtualInsert;
        uint flags = standardCopy ? 0 : ExtendedKey;
        var inputs = new[]
        {
            Keyboard(VirtualControl, 0),
            Keyboard(key, flags),
            Keyboard(key, flags | KeyUp),
            Keyboard(VirtualControl, KeyUp)
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length;
    }

    private static Input Keyboard(ushort key, uint flags)
    {
        return new Input
        {
            Type = 1,
            Data = new InputData { Keyboard = new KeyboardInput { Key = key, Flags = flags } }
        };
    }

    public void Dispose()
    {
        Unregister();
        DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public InputData Data; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key, ScanCode;
        public uint Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public UIntPtr ExtraInfo;
    }
}
