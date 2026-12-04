using System;

internal static class CopyGestureTests
{
    private static readonly IntPtr Editor = new IntPtr(1);
    private static readonly IntPtr OtherWindow = new IntPtr(2);

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
        Console.WriteLine("PASS " + description);
    }

    private static void Main()
    {
        var gesture = new CopyGesture();
        Check(!gesture.Press(Editor, 10), "one registered shortcut press does not trigger");
        Check(gesture.Press(Editor, 660), "second press at 650 ms triggers");
        Check(!gesture.Press(Editor, 690), "a third tap does not retrigger");

        gesture = new CopyGesture();
        gesture.Press(Editor, 10);
        Check(!gesture.Press(Editor, 661), "slow presses do not trigger");
        Check(gesture.Press(Editor, 750), "a later pair can still trigger");

        gesture = new CopyGesture();
        gesture.Press(Editor, 10);
        Check(!gesture.Press(OtherWindow, 50), "switching windows breaks the pair");
        gesture.Reset();
        Check(!gesture.Press(OtherWindow, 100), "changing or pausing the shortcut clears the pair");
        Check(!gesture.Press(IntPtr.Zero, 150), "no foreground window cannot trigger");
        Check(!gesture.Press(OtherWindow, 200), "the next press starts a new pair");
    }
}
