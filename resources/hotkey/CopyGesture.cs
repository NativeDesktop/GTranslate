using System;

internal sealed class CopyGesture
{
    private const long DoublePressMilliseconds = 650;
    private IntPtr firstWindow;
    private long firstPress;
    internal bool Press(IntPtr foreground, long milliseconds)
    {
        if (foreground == IntPtr.Zero) { Reset(); return false; }

        if (firstWindow == foreground && milliseconds - firstPress <= DoublePressMilliseconds)
        {
            Reset();
            return true;
        }

        firstWindow = foreground;
        firstPress = milliseconds;
        return false;
    }

    internal void Reset() { firstWindow = IntPtr.Zero; }
}
