using System.Runtime.InteropServices;
using System.Text;

namespace Lest;

internal static class Native
{
    public const uint QueryLimited = 0x1000, Terminate = 0x0001, Synchronize = 0x00100000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ProcessEntry
    {
        public uint Size, Usage, Pid; public nint Heap; public uint Module, Threads, ParentPid; public int Priority; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemCounters
    {
        public uint Size, PageFaults;
        public nuint PeakWs, Ws, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, PrivateUsage, PrivateWs;
        public ulong SharedCommit;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, AvailExt; }

    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }

    public delegate bool EnumProc(nint hwnd, nint lparam);

    [DllImport("kernel32", SetLastError = true)] static extern nint CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(nint snap, ref ProcessEntry e);
    [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(nint snap, ref ProcessEntry e);
    [DllImport("kernel32", SetLastError = true)] public static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32")] public static extern bool CloseHandle(nint h);
    [DllImport("kernel32", SetLastError = true)] public static extern bool TerminateProcess(nint h, uint code);
    [DllImport("kernel32")] public static extern uint WaitForSingleObject(nint h, uint ms);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint h, uint flags, StringBuilder s, ref uint size);
    [DllImport("kernel32")] static extern bool GetProcessTimes(nint h, out long create, out long exit, out long kernel, out long user);
    [DllImport("kernel32")] public static extern bool ProcessIdToSessionId(uint pid, out uint session);
    [DllImport("kernel32", EntryPoint = "K32GetProcessMemoryInfo")] static extern bool GetProcessMemoryInfo(nint h, ref MemCounters c, uint size);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MemStatus s);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc cb, nint l);
    [DllImport("user32")] public static extern bool EnumChildWindows(nint parent, EnumProc cb, nint l);
    [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, StringBuilder s, int max);
    [DllImport("user32")] public static extern int GetWindowTextLengthW(nint h);
    [DllImport("user32")] public static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport("user32")] public static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32")] public static extern bool PostMessageW(nint h, uint msg, nint w, nint l);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h, int attr, out int value, int size);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int value, int size);

    [DllImport("kernel32", EntryPoint = "K32EmptyWorkingSet")] public static extern bool EmptyWorkingSet(nint h);
    [DllImport("kernel32")] public static extern nint GetCurrentProcess();
    [DllImport("kernel32")] static extern bool SetProcessInformation(nint h, int kind, ref uint value, int size);
    [DllImport("kernel32")] static extern bool GetProcessInformation(nint h, int kind, out uint value, int size);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern int SetWindowLongW(nint h, int index, int value);
    [DllImport("user32")] public static extern bool DestroyIcon(nint h);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern nint SHGetFileInfoW(string path, uint attr, ref FileInfoW info, uint size, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileInfoW
    {
        public nint Icon; public int Index; public uint Attr;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }

    public static uint? MemoryPriority(nint h) => GetProcessInformation(h, 0, out var v, 4) ? v : null;
    public static bool SetMemoryPriority(nint h, uint v) => SetProcessInformation(h, 0, ref v, 4);
    public static int ForegroundPid() { GetWindowThreadProcessId(GetForegroundWindow(), out var pid); return (int)pid; }
    public static nint IconOf(string path) { var i = new FileInfoW(); SHGetFileInfoW(path, 0, ref i, (uint)Marshal.SizeOf<FileInfoW>(), 0x100); return i.Icon; }

    public static List<ProcessEntry> Snapshot()
    {
        var list = new List<ProcessEntry>();
        var snap = CreateToolhelp32Snapshot(2, 0);
        if (snap == -1) return list;
        try
        {
            var e = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
            if (Process32First(snap, ref e)) do list.Add(e); while (Process32Next(snap, ref e));
        }
        finally { CloseHandle(snap); }
        return list;
    }

    public static string? PathOf(nint h)
    {
        var s = new StringBuilder(1024); uint n = 1024;
        return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : null;
    }

    public static long StartOf(nint h) => GetProcessTimes(h, out var c, out _, out _, out _) ? c : 0;

    /// Mémoire réellement propre au processus : les pages partagées ne seraient pas rendues en le fermant.
    public static long MemoryOf(nint h)
    {
        var c = new MemCounters(); var size = (uint)Marshal.SizeOf<MemCounters>(); c.Size = size;
        if (GetProcessMemoryInfo(h, ref c, size)) return (long)c.PrivateWs;
        c = new MemCounters { Size = size - 16 }; // Windows plus ancien : structure sans PrivateWs
        return GetProcessMemoryInfo(h, ref c, size - 16) ? (long)c.Ws : 0;
    }

    public static (long total, long free) Ram()
    {
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        GlobalMemoryStatusEx(ref m);
        return ((long)m.TotalPhys, (long)m.AvailPhys);
    }

    static string ClassOf(nint h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }

    /// Fenêtres que l'utilisateur peut voir (ou a réduites), par processus.
    public static Dictionary<int, List<nint>> UserWindows()
    {
        var map = new Dictionary<int, List<nint>>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindowTextLengthW(h) == 0) return true;
            if ((GetWindowLongW(h, -20) & 0x80) != 0) return true; // WS_EX_TOOLWINDOW
            if (!GetWindowRect(h, out var r) || r.Right - r.Left < 2 || r.Bottom - r.Top < 2) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (ClassOf(h) == "ApplicationFrameWindow")
            {
                // Applis du Store : la fenêtre appartient à un hôte, le vrai processus est dans un enfant.
                if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
                uint real = 0;
                EnumChildWindows(h, (c, _) =>
                {
                    if (ClassOf(c) != "Windows.UI.Core.CoreWindow") return true;
                    GetWindowThreadProcessId(c, out real); return false;
                }, 0);
                if (real != 0) pid = real;
            }
            if (!map.TryGetValue((int)pid, out var l)) map[(int)pid] = l = new();
            l.Add(h);
            return true;
        }, 0);
        return map;
    }
}
