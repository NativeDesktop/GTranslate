using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class WindowsHotkey : ApplicationContext
{
    private const int CKey = 0x43;
    private const int F9Key = 0x78;
    private const string SettingsKey = @"Software\NativeDesktop\GTranslate";
    private const int MaxTextLength = 5000;
    private const int AlternateCopyWait = 450;
    private const int StandardCopyWait = 650;
    private const int StandardCopySpacing = 1500;
    private readonly string appPath;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 12 };
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private readonly Icon icon;
    private readonly HotkeyWindow hotkey = new HotkeyWindow();
    private readonly CopyGesture gesture = new CopyGesture();
    private readonly ToolStripMenuItem toggle = new ToolStripMenuItem("Enable GTranslate Hotkey");
    private readonly ToolStripMenuItem cShortcut = new ToolStripMenuItem("Ctrl+Shift+C twice");
    private readonly ToolStripMenuItem f9Shortcut = new ToolStripMenuItem("Ctrl+Shift+F9 twice");
    private int selectedKey;
    private IntPtr sourceWindow;
    private uint baseline;
    private long attemptStarted;
    private long lastStandardCopy = -StandardCopySpacing;
    private CopyStage stage;

    private enum CopyStage { WaitingForKeys, Alternate, Standard }

    [STAThread]
    private static void Main()
    {
        using (var singleton = new Mutex(false, @"Local\NativeDesktop.GTranslate.Hotkey"))
        {
            bool ownsMutex;
            try { ownsMutex = singleton.WaitOne(0); }
            catch (AbandonedMutexException) { ownsMutex = true; }
            if (!ownsMutex) return;

            try
            {
                string app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Google Translate.exe");
                if (File.Exists(app))
                {
                    Application.EnableVisualStyles();
                    using (var hotkey = new WindowsHotkey(app)) Application.Run(hotkey);
                }
            }
            finally { singleton.ReleaseMutex(); }
        }
    }

    private WindowsHotkey(string app)
    {
        appPath = app;
        icon = Icon.ExtractAssociatedIcon(appPath);
        toggle.Click += (sender, args) => SetEnabled(!toggle.Checked);
        menu.Items.Add(toggle);
        var shortcuts = new ToolStripMenuItem("Shortcut");
        cShortcut.Click += (sender, args) => ChangeShortcut(CKey);
        f9Shortcut.Click += (sender, args) => ChangeShortcut(F9Key);
        shortcuts.DropDownItems.Add(cShortcut);
        shortcuts.DropDownItems.Add(f9Shortcut);
        menu.Items.Add(shortcuts);
        menu.Items.Add("Exit GTranslate Hotkey", null, (sender, args) => ExitThread());
        tray = new NotifyIcon
        {
            Icon = icon ?? SystemIcons.Application,
            Text = "GTranslate Hotkey",
            ContextMenuStrip = menu,
            Visible = true
        };
        selectedKey = Equals(Registry.GetValue(@"HKEY_CURRENT_USER\" + SettingsKey, "ShortcutKey", CKey), F9Key)
            ? F9Key : CKey;
        UpdateMenu();
        hotkey.Pressed += OnHotkey;
        timer.Tick += (sender, args) => Poll();
        SetEnabled(true);
    }

    private void SetEnabled(bool enabled)
    {
        ResetGesture();
        if (!enabled) hotkey.Unregister();
        toggle.Checked = enabled && TryRegister(selectedKey);
    }

    private void ChangeShortcut(int key)
    {
        if (!TryRegister(key)) return;
        ResetGesture();
        selectedKey = key;
        toggle.Checked = true;
        Registry.SetValue(@"HKEY_CURRENT_USER\" + SettingsKey, "ShortcutKey", key, RegistryValueKind.DWord);
        UpdateMenu();
    }

    private bool TryRegister(int key)
    {
        if (hotkey.Register(key)) return true;
        tray.ShowBalloonTip(3500, "GTranslate Hotkey", "This shortcut is already in use. Choose another shortcut from the tray menu.", ToolTipIcon.Warning);
        return false;
    }

    private void UpdateMenu()
    {
        cShortcut.Checked = selectedKey == CKey;
        f9Shortcut.Checked = selectedKey == F9Key;
    }

    private void ResetGesture()
    {
        gesture.Reset();
        sourceWindow = IntPtr.Zero;
        timer.Stop();
    }

    private void OnHotkey()
    {
        IntPtr foreground = HotkeyWindow.GetForegroundWindow();
        long now = clock.ElapsedMilliseconds;
        if (!gesture.Press(foreground, now)) return;
        sourceWindow = foreground;
        attemptStarted = now;
        stage = CopyStage.WaitingForKeys;
        timer.Start();
    }

    private void Poll()
    {
        IntPtr foreground = HotkeyWindow.GetForegroundWindow();
        long now = clock.ElapsedMilliseconds;
        if (sourceWindow != foreground)
        {
            timer.Stop();
            return;
        }
        long elapsed = now - attemptStarted;
        if (stage == CopyStage.WaitingForKeys)
        {
            if (elapsed > 2000) timer.Stop();
            else if (HotkeyWindow.KeysReleased(selectedKey)) BeginCopy(CopyStage.Alternate, now);
            return;
        }

        uint sequence = HotkeyWindow.GetClipboardSequenceNumber();
        if (elapsed >= (stage == CopyStage.Alternate ? AlternateCopyWait : StandardCopyWait))
        {
            // One ordinary copy is a fallback for apps that ignore Ctrl+Insert.
            // Space fallback copies apart so they do not form a double Ctrl+C.
            if (stage == CopyStage.Alternate && sequence == baseline &&
                now - lastStandardCopy >= StandardCopySpacing && HotkeyWindow.KeysReleased(selectedKey))
                BeginCopy(CopyStage.Standard, now);
            else
                timer.Stop();
            return;
        }
        if (sequence == 0 || sequence == baseline) return;
        IntPtr owner = HotkeyWindow.GetClipboardOwner();
        if (!ClipboardBelongsTo(foreground, owner)) return;

        string text;
        try { text = Clipboard.GetText(TextDataFormat.UnicodeText); }
        catch (ExternalException) { return; }
        if (HotkeyWindow.GetClipboardSequenceNumber() != sequence || HotkeyWindow.GetClipboardOwner() != owner ||
            HotkeyWindow.GetForegroundWindow() != foreground) return;
        timer.Stop();
        if (String.IsNullOrWhiteSpace(text)) return;
        if (text.Length > MaxTextLength)
        {
            int length = Char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
            text = text.Substring(0, length);
        }
        ThreadPool.QueueUserWorkItem(Translate, text);
    }

    private void BeginCopy(CopyStage nextStage, long now)
    {
        baseline = HotkeyWindow.GetClipboardSequenceNumber();
        stage = nextStage;
        attemptStarted = now;
        bool standard = nextStage == CopyStage.Standard;
        if (baseline == 0 || HotkeyWindow.GetForegroundWindow() != sourceWindow ||
            !HotkeyWindow.CopySelection(standard))
        {
            timer.Stop();
            return;
        }
        if (standard) lastStandardCopy = now;
    }

    private static bool ClipboardBelongsTo(IntPtr foreground, IntPtr owner)
    {
        if (owner == IntPtr.Zero) return false;
        uint sourcePid;
        uint ownerPid;
        HotkeyWindow.GetWindowThreadProcessId(foreground, out sourcePid);
        HotkeyWindow.GetWindowThreadProcessId(owner, out ownerPid);
        return ClipboardSource.IsFromSource(sourcePid, ownerPid);
    }

    private void Translate(object capturedText)
    {
        string token = Guid.NewGuid().ToString("N");
        var access = new PipeSecurity();
        access.SetAccessRuleProtection(true, false);
        access.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,
            PipeAccessRights.FullControl, AccessControlType.Allow));

        try
        {
            using (var pipe = new NamedPipeServerStream("NativeDesktop.GTranslate." + token,
                PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 32768, access))
            {
                var connection = pipe.BeginWaitForConnection(null, null);
                using (var instance = Process.Start(new ProcessStartInfo(appPath, "--gtranslate-pipe=" + token)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(appPath)
                }))
                {
                    if (instance == null) return;
                    HotkeyWindow.AllowSetForegroundWindow(instance.Id);
                    using (var connectionReady = connection.AsyncWaitHandle)
                    {
                        if (!connectionReady.WaitOne(8000)) return;
                        pipe.EndWaitForConnection(connection);
                    }
                    byte[] data = Encoding.UTF8.GetBytes((string)capturedText);
                    pipe.Write(data, 0, data.Length);
                }
            }
        }
        catch (IOException) { }
        catch (System.ComponentModel.Win32Exception) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            hotkey.Dispose();
            tray.Dispose();
            menu.Dispose();
            if (icon != null) icon.Dispose();
        }
        base.Dispose(disposing);
    }
}
