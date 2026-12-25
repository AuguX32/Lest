using System.Runtime.InteropServices;

namespace Lest;

/// Un seul .exe, trois rôles, pour que la mémoire ne serve qu'au moment utile :
///   --discret       veilleur : icône et attente d'un jeu, sans charger la moindre interface
///   --partie        un jeu démarre : ferme, demande, allège, puis quitte
///   (rien)          la fenêtre ; elle quitte la mémoire quand on la ferme
public static class Program
{
    public static string Suffix = "";

    [STAThread]
    public static int Main(string[] args)
    {
#if DEBUG
        TestHooks.Read();
#endif
        if (args.Contains("--discret")) { Watcher.Run(); return 0; }
        if (args.Contains("--partie")) return RunApp(true, false);
        Watcher.TakeOver();
        Watcher.Spawn("--discret"); // se termine aussitôt s'il y en a déjà un
        return RunApp(false, args.Contains("--liberer"));
    }

    // Hors de Main : le veilleur ne doit jamais charger WPF.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int RunApp(bool game, bool release)
    {
        if (game && !Settings.Load().AutoMode) return 0;
        using var single = new Mutex(true, (game ? "Lest-partie" : "Lest-fenetre") + Suffix, out var first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, (release ? "Lest-liberer" : "Lest-afficher") + Suffix);
        if (!first) { if (!game) show.Set(); return 0; }
        var app = new App().Mode(game, release);
        app.InitializeComponent();
        return app.Run();
    }
}

/// Le veilleur, en Win32 pur. Il dort jusqu'à ce que Steam écrive dans le registre.
static class Watcher
{
    delegate nint WndProc(nint h, uint m, nint w, nint l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WndClass { public uint Style; public nint Proc; public int A, B; public nint Instance, Icon, Cursor, Brush; public string? Menu; public string Name; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NotifyData
    {
        public int Size; public nint Hwnd; public uint Id, Flags, Callback; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)] struct Msg { public nint Hwnd; public uint Id; public nint W, L; public uint Time; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct ProcInfo { public nint Process, Thread; public int Pid, Tid; }
    [StructLayout(LayoutKind.Sequential)] struct Startup { public int Size; public nint A, Desktop, Title; public int X, Y, Xs, Ys, Xc, Yc, Fill, Flags; public short Show, Cb; public nint C, In, Out, Err; }

    [DllImport("user32", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WndClass c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32")] static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
    [DllImport("user32")] static extern bool PeekMessageW(out Msg m, nint h, uint min, uint max, uint remove);
    [DllImport("user32")] static extern nint DispatchMessageW(ref Msg m);
    [DllImport("user32")] static extern uint MsgWaitForMultipleObjectsEx(uint n, nint[] handles, uint ms, uint mask, uint flags);
    [DllImport("user32")] static extern nint LoadImageW(nint inst, nint name, uint type, int w, int h, uint flags);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32")] static extern nint CreatePopupMenu();
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(nint m, uint flags, nint id, string text);
    [DllImport("user32")] static extern int TrackPopupMenu(nint m, uint flags, int x, int y, int r, nint h, nint rect);
    [DllImport("user32")] static extern bool DestroyMenu(nint m);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint msg, ref NotifyData d);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern nint GetModuleHandleW(string? n);
    [DllImport("kernel32")] static extern nint CreateEventW(nint a, bool manual, bool initial, nint name);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string? app, System.Text.StringBuilder cmd, nint a, nint b, bool inherit, uint flags, nint env, nint dir, ref Startup s, out ProcInfo p);
    [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int RegOpenKeyExW(nint root, string sub, uint opt, uint access, out nint key);
    [DllImport("advapi32")] static extern int RegNotifyChangeKeyValue(nint key, bool tree, uint filter, nint ev, bool async);
    [DllImport("advapi32")] static extern int RegCloseKey(nint key);

    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? name);

    const uint Callback = 0x8001, IconChanged = 0x8002; // icône ou langue
    static string ClassName => "LestVeille" + Program.Suffix;
    static readonly WndProc Proc = OnMessage;
    static NotifyData _icon;
    static uint _taskbarCreated;
    static bool _quit;

    public static void Run()
    {
        using var single = new Mutex(true, "Lest-veille" + Program.Suffix, out var first);
        if (!first) return;

        var inst = GetModuleHandleW(null);
        var cls = new WndClass { Proc = Marshal.GetFunctionPointerForDelegate(Proc), Instance = inst, Name = ClassName };
        RegisterClassW(ref cls);
        var hwnd = CreateWindowExW(0x80, ClassName, "Lest", 0, 0, 0, 0, 0, 0, 0, inst, 0);
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        _icon = new NotifyData
        {
            Size = Marshal.SizeOf<NotifyData>(), Hwnd = hwnd, Id = 1, Flags = 7, Callback = Callback, Tip = Lang.Tray()["tray.tip"], Info = "", Title = "",
            Icon = TrayIcon()
        };
        Shell_NotifyIconW(0, ref _icon);

        var changed = new[] { CreateEventW(0, false, false, 0) };
        nint key = 0;
        var armed = false;
        uint game = 0;
        while (!_quit)
        {
            if (key == 0 && RegOpenKeyExW(unchecked((nint)0x80000001), SteamWatcher.KeyPath, 0, 0x10, out key) != 0) key = 0;
            // On s'abonne avant de lire, sinon un changement entre les deux passerait inaperçu.
            if (key != 0 && !armed)
            {
                armed = RegNotifyChangeKeyValue(key, false, 4, changed[0], true) == 0;
                if (!armed) { RegCloseKey(key); key = 0; }
            }
            var now = SteamWatcher.ReadId();
            if (now != game)
            {
                if (now != 0) Spawn("--partie"); else Lightener.Restore();
                game = now;
            }
            else if (now == 0) Lightener.Restore(); // reste d'une partie interrompue
            Native.EmptyWorkingSet(Native.GetCurrentProcess()); // il va dormir longtemps

            while (!_quit)
            {
                var ms = key == 0 ? 60000u : game != 0 ? 30000u : uint.MaxValue; // en jeu : repère un plantage de Steam
                var r = MsgWaitForMultipleObjectsEx(1, changed, ms, 0x4FF, 4);
                while (PeekMessageW(out var m, 0, 0, 0, 1)) DispatchMessageW(ref m);
                if (r == 0) armed = false;
                if (r is 0 or 258) break;
            }
        }
        Shell_NotifyIconW(2, ref _icon);
    }

    static nint OnMessage(nint h, uint m, nint w, nint l)
    {
        if (m == _taskbarCreated && m != 0) Shell_NotifyIconW(0, ref _icon); // l'explorateur a redémarré
        else if (m == IconChanged)
        {
            Lang.Reset();
            var old = _icon.Icon; _icon.Icon = TrayIcon(); _icon.Tip = Lang.Tray()["tray.tip"];
            Shell_NotifyIconW(1, ref _icon); Native.DestroyIcon(old);
            Native.EmptyWorkingSet(Native.GetCurrentProcess());
        }
        else if (m == Callback && (int)l == 0x202) Spawn("");
        else if (m == Callback && (int)l == 0x205)
        {
            var menu = CreatePopupMenu(); var t = Lang.Tray();
            AppendMenuW(menu, 0, 1, t["tray.open"]); AppendMenuW(menu, 0, 2, t["tray.release"]); AppendMenuW(menu, 0x800, 0, ""); AppendMenuW(menu, 0, 3, t["tray.quit"]);
            GetCursorPos(out var p); SetForegroundWindow(h);
            var pick = TrackPopupMenu(menu, 0x100u | 0x20 | (Lang.Rtl ? 0x8000u : 0), p.X, p.Y, 0, h, 0);
            DestroyMenu(menu);
            if (pick == 1) Spawn(""); else if (pick == 2) Spawn("--liberer"); else if (pick == 3) _quit = true;
        }
        else if (m is 0x10 or 0x16 && (m == 0x10 || w != 0)) _quit = true; // WM_CLOSE ou fin de session
        else return DefWindowProcW(h, m, w, l);
        return 0;
    }

    /// Katana est déjà l'icône de l'EXE ; les variantes ne sont lues que si elles sont choisies.
    static nint TrayIcon()
    {
        int choice = IconChoice.Current(), size = GetSystemMetrics(49);
        nint icon = choice == 0 ? 0 : IconChoice.Load(choice, size);
        if (icon == 0) icon = LoadImageW(GetModuleHandleW(null), 32512, 1, size, size, 0);
#if DEBUG
        TestHooks.Log("tray.txt", $"{IconChoice.All[choice]} {size}px {Lang.Code} {(icon != 0 ? "ok" : "ECHEC")}");
#endif
        return icon;
    }

    public static void Refresh() { var h = FindWindowW(ClassName, null); if (h != 0) Native.PostMessageW(h, IconChanged, 0, 0); }

    public static void Spawn(string arg)
    {
        var s = new Startup { Size = Marshal.SizeOf<Startup>() };
        if (!CreateProcessW(null, new($"\"{Environment.ProcessPath}\" {arg}"), 0, 0, false, 0, 0, 0, ref s, out var p)) return;
        Native.CloseHandle(p.Process); Native.CloseHandle(p.Thread);
    }

    /// Quand l'utilisateur ouvre cette version, elle remplace un Lest plus ancien encore ouvert.
    public static void TakeOver()
    {
        foreach (var e in Native.Snapshot())
        {
            if (!e.Exe.Equals("Lest.exe", StringComparison.OrdinalIgnoreCase) || e.Pid == Environment.ProcessId) continue;
            var h = Native.OpenProcess(Native.QueryLimited | Native.Terminate | Native.Synchronize, false, e.Pid);
            if (h == 0) continue;
            var path = Native.PathOf(h);
            var ours = path != null && !path.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
                && System.Diagnostics.FileVersionInfo.GetVersionInfo(path).ProductName == "Lest"
                && (Scanner.TestScope is null || path.StartsWith(Scanner.TestScope, StringComparison.OrdinalIgnoreCase));
            if (ours && Native.TerminateProcess(h, 0)) Native.WaitForSingleObject(h, 3000);
            Native.CloseHandle(h);
        }
    }
}
