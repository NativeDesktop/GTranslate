using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

internal static class ClipboardSource
{
    private const uint SnapshotProcesses = 0x00000002;
    private const uint QueryLimitedInformation = 0x1000;
    private const string WebView2Executable = "msedgewebview2.exe";

    internal static bool IsFromSource(uint sourcePid, uint ownerPid)
    {
        if (sourcePid == 0 || ownerPid == 0) return false;
        if (sourcePid == ownerPid) return true;

        string sourcePath = ExecutablePath(sourcePid);
        string ownerPath = ExecutablePath(ownerPid);
        if (String.IsNullOrEmpty(sourcePath) || String.IsNullOrEmpty(ownerPath)) return false;
        if (SameExecutable(sourcePath, ownerPath)) return true;
        if (!SameExecutable(Path.GetFileName(ownerPath), WebView2Executable)) return false;

        // WebView2 instances can share the browser process started by another
        // instance of the same desktop app. Match that host by executable path.
        var parents = ParentProcesses();
        var visited = new HashSet<uint>();
        uint parent;
        while (visited.Add(ownerPid) && parents.TryGetValue(ownerPid, out parent) && parent != 0)
        {
            string parentPath = ExecutablePath(parent);
            if (SameExecutable(sourcePath, parentPath)) return true;
            if (!SameExecutable(Path.GetFileName(parentPath), WebView2Executable)) return false;
            ownerPid = parent;
        }
        return false;
    }

    private static bool SameExecutable(string left, string right)
    {
        return String.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static string ExecutablePath(uint pid)
    {
        using (var process = OpenProcess(QueryLimitedInformation, false, pid))
        {
            if (process.IsInvalid) return null;
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
        }
    }

    private static Dictionary<uint, uint> ParentProcesses()
    {
        var parents = new Dictionary<uint, uint>();
        using (var snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0))
        {
            if (snapshot.IsInvalid) return parents;
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
            if (!Process32First(snapshot, ref entry)) return parents;
            do { parents[entry.ProcessId] = entry.ParentProcessId; }
            while (Process32Next(snapshot, ref entry));
        }
        return parents;
    }

    [DllImport("kernel32.dll")] private static extern SafeFileHandle OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(SafeFileHandle process, uint flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")] private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32First(SafeFileHandle snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Process32Next(SafeFileHandle snapshot, ref ProcessEntry entry);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage, ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId, Threads, ParentProcessId;
        public int BasePriority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExecutableFile;
    }
}
