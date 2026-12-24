using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Lest;

/// Protected : jamais fermé, non modifiable. Keep / Ask / Close : modifiable par l'utilisateur.
public enum Verdict { Protected, Keep, Ask, Close }

public sealed record Proc(int Pid, int Parent, string Exe, string? Path, long Start, long Memory, bool SameSession);

public sealed class AppGroup
{
    public required string Key { get; init; }
    public required string Path { get; init; }
    public required string Name { get; init; }
    public List<Proc> Procs { get; } = new();
    public long Memory => Procs.Sum(p => p.Memory);
    public bool HasWindow { get; set; }
    public bool MicInUse { get; set; }
    public Verdict Verdict { get; set; }
    public string Reason { get; set; } = "";
}

public static class Scanner
{
    /// Mode test uniquement : hors de ce dossier, tout est protégé.
    public static string? TestScope;

    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
    static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);

    static readonly string[] GamePaths = { @"\steamapps\", @"\steam\", @"\xboxgames\", @"\riot games\", @"\epic games\", @"\gog galaxy\", @"\gog games\",
        @"\ubisoft\", @"\electronic arts\", @"\ea games\", @"\battle.net\", @"\rockstar games\", @"\roblox\", "minecraft" };
    static readonly string[] SystemPaths = { @"\windowsapps\microsoftwindows.", @"\windowsapps\microsoft.widgetsplatformruntime", @"\windowsapps\microsoft.storepurchaseapp",
        @"\windowsapps\microsoft.windowsappruntime", @"\common files\microsoft shared\" };
    static readonly string[] SyncPaths = { "onedrive", "icloud", "dropbox", @"\google\drive", "nextcloud", "megasync" };
    static readonly string[] SecurityPaths = { "easyanticheat", "battleye", "faceit", "windows defender", "bitdefender", "malwarebytes", "avast", @"\avg\",
        "norton", @"\eset\", "kaspersky", "mcafee", "sophos", "f-secure" };
    static readonly string[] HardwarePaths = { "advancedmicrodevices", @"\amd\", "nvidia", @"\intel\", "intelgraphics", "realtek", "lghub", "logitech", "logioptions", "cherry utility",
        "razer", "steelseries", "corsair", "hyperx", "roccat", "afterburner", "rivatuner", "nahimic", "dolby", "synaptics", "elgato", "voicemeeter", "fancontrol", "armoury", "asus" };

    /// Connues pour tourner en arrière-plan sans rien perdre. Fermées d'office seulement sans fenêtre ni micro actif.
    static readonly HashSet<string> SafeInBackground = new(StringComparer.OrdinalIgnoreCase) {
        "slack.exe", "ms-teams.exe", "teams.exe", "zoom.exe", "skype.exe", "whatsapp.exe", "whatsapp.root.exe", "phoneexperiencehost.exe", "copilot.exe",
        "notion.exe", "figma_agent.exe", "creative cloud.exe", "creative cloud helper.exe", "adobe desktop service.exe", "adobeipcbroker.exe", "ccxprocess.exe",
        "cclibrary.exe", "adobearm.exe", "jusched.exe", "googleupdate.exe", "microsoftedgeupdate.exe", "ituneshelper.exe" };

    public static List<AppGroup> Scan(Settings settings)
    {
        var procs = ReadProcesses();
        var byPid = procs.ToDictionary(p => p.Pid);
        var windows = Native.UserWindows();
        var mic = MicUsers();
        var games = KnownGames();
        Proc? ParentOf(Proc p) => byPid.TryGetValue(p.Parent, out var q) && q.Pid != p.Pid && q.Start != 0 && q.Start <= p.Start ? q : null;

        var hard = new Dictionary<int, string?>();
        foreach (var p in procs) hard[p.Pid] = HardReason(p, ParentOf, games);

        // Un module (WebView, sous-programme du même dossier) suit l'appli qui l'a lancé.
        Proc? Owner(Proc p)
        {
            var cur = p;
            for (var i = 0; i < 32; i++)
            {
                var parent = ParentOf(cur);
                var webview = cur.Exe.Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase);
                if (parent?.Path is null) return webview ? null : cur;
                if (hard[parent.Pid] != null && !webview) return cur;
                if (hard[parent.Pid] != null) return null;
                var inside = cur.Path!.StartsWith(System.IO.Path.GetDirectoryName(parent.Path) + "\\", StringComparison.OrdinalIgnoreCase);
                if (!webview && !inside) return cur;
                cur = parent;
            }
            return null;
        }

        var groups = new Dictionary<string, AppGroup>();
        foreach (var p in procs)
        {
            if (hard[p.Pid] != null) continue;
            var owner = Owner(p);
            if (owner?.Path is null) continue;
            var key = KeyOf(owner.Path);
            if (!groups.TryGetValue(key, out var g)) groups[key] = g = new AppGroup { Key = key, Path = owner.Path, Name = NameOf(owner.Path) };
            g.Procs.Add(p);
            g.HasWindow |= windows.ContainsKey(p.Pid);
            g.MicInUse |= mic.Any(m => p.Path!.Contains(m, StringComparison.OrdinalIgnoreCase));
        }
        foreach (var g in groups.Values) Judge(g, settings);
        return groups.Values.OrderByDescending(g => g.Memory).ToList();
    }

    static void Judge(AppGroup g, Settings settings)
    {
        if (settings.Rules.TryGetValue(g.Key, out var rule))
        {
            (g.Verdict, g.Reason) = (rule.Verdict, "Ton choix");
            if (rule.Verdict == Verdict.Close && g.MicInUse) (g.Verdict, g.Reason) = (Verdict.Ask, "Utilise ton micro en ce moment");
            return;
        }
        var low = g.Path.ToLowerInvariant();
        (g.Verdict, g.Reason) =
            HardwarePaths.Any(low.Contains) ? (Verdict.Keep, "Pilote ou périphérique")
            : g.MicInUse ? (Verdict.Ask, "Utilise ton micro en ce moment")
            : g.HasWindow ? (Verdict.Ask, "Une fenêtre est ouverte")
            : SafeInBackground.Contains(System.IO.Path.GetFileName(g.Path)) ? (Verdict.Close, "En arrière-plan, sans risque connu")
            : SyncPaths.Any(low.Contains) ? (Verdict.Ask, "Synchronise peut-être tes fichiers")
            : (Verdict.Ask, "En arrière-plan, je ne suis pas sûr");
    }

    /// Applis encore ouvertes qu'on peut alléger sans gêner : ni micro, ni pilote, plus les pages web internes de Steam.
    public static List<Proc> Lightenable(Settings settings, int foreground)
    {
        var list = Scan(settings).Where(g => !g.MicInUse && !HardwarePaths.Any(g.Path.ToLowerInvariant().Contains)
            && g.Procs.All(p => p.Pid != foreground)).SelectMany(g => g.Procs).ToList();
        if (TestScope is null) list.AddRange(ReadProcesses().Where(p => p.SameSession && p.Path != null && p.Exe.Equals("steamwebhelper.exe", StringComparison.OrdinalIgnoreCase)));
        return list;
    }

    static string? HardReason(Proc p, Func<Proc, Proc?> parentOf, HashSet<string> games)
    {
        if (p.Pid == Environment.ProcessId || string.Equals(p.Path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return "Lest";
        if (p.Path is null || p.Start == 0 || !p.SameSession) return "Système";
        if (TestScope != null && !p.Path.StartsWith(TestScope, StringComparison.OrdinalIgnoreCase)) return "Hors test";
        if (p.Path.StartsWith(Windows, StringComparison.OrdinalIgnoreCase)) return "Windows";
        var low = p.Path.ToLowerInvariant();
        if (SystemPaths.Any(low.Contains)) return "Windows";
        if (GamePaths.Any(low.Contains) || games.Contains(p.Path)) return "Jeu";
        if (SecurityPaths.Any(low.Contains)) return "Sécurité";
        var a = parentOf(p);
        for (var i = 0; a != null && i < 32; i++, a = parentOf(a))
            if (a.Exe.Equals("steam.exe", StringComparison.OrdinalIgnoreCase)) return "Lancé par Steam";
        return null;
    }

    static List<Proc> ReadProcesses()
    {
        Native.ProcessIdToSessionId((uint)Environment.ProcessId, out var mine);
        var list = new List<Proc>();
        foreach (var e in Native.Snapshot())
        {
            string? path = null; long start = 0, mem = 0;
            var h = Native.OpenProcess(Native.QueryLimited, false, e.Pid);
            if (h != 0)
            {
                path = Native.PathOf(h); start = Native.StartOf(h); mem = Native.MemoryOf(h);
                Native.CloseHandle(h);
            }
            var same = Native.ProcessIdToSessionId(e.Pid, out var s) && s == mine;
            list.Add(new Proc((int)e.Pid, (int)e.ParentPid, e.Exe, path, start, mem, same));
        }
        return list;
    }

    /// Clé stable d'une mise à jour à l'autre : les numéros de version sont retirés du chemin.
    public static string KeyOf(string path)
    {
        var k = path.ToLowerInvariant();
        k = Regex.Replace(k, @"(\\windowsapps\\[^\\_]+)_[^\\]*__([^\\]+)", "$1_$2");
        return Regex.Replace(k, @"\\(app-)?\d+(\.\d+)+[^\\]*(?=\\)", "");
    }

    public static string NameOf(string path)
    {
        lock (Names)
        {
            if (Names.TryGetValue(path, out var n)) return n;
            n = System.IO.Path.GetFileName(path).ToLowerInvariant() switch { "ms-teams.exe" => "Microsoft Teams", "phoneexperiencehost.exe" => "Mobile connecté", "ollama app.exe" => "Ollama", _ => null };
            if (n != null) return Names[path] = n;
            try { n = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (string.IsNullOrEmpty(n) || n.Length > 40) n = System.IO.Path.GetFileNameWithoutExtension(path);
            n = Regex.Replace(n, @"\.(root|exe)$", "", RegexOptions.IgnoreCase);
            return Names[path] = n;
        }
    }

    /// Jeux que Windows a lui-même reconnus (Game Bar), quel que soit le lanceur.
    static HashSet<string> KnownGames()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var root = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        foreach (var name in root?.GetSubKeyNames() ?? Array.Empty<string>())
        {
            using var k = root!.OpenSubKey(name);
            if (k?.GetValue("MatchedExeFullPath") is string { Length: > 0 } p) set.Add(p);
        }
        return set;
    }

    /// Applis qui utilisent le micro maintenant, d'après le registre de confidentialité de Windows.
    static List<string> MicUsers()
    {
        var found = new List<string>();
        using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone");
        if (root is null) return found;
        static bool Active(RegistryKey k) => k.GetValue("LastUsedTimeStart") is long s && s > 0 && k.GetValue("LastUsedTimeStop") is long e && e == 0;
        foreach (var name in root.GetSubKeyNames())
        {
            using var k = root.OpenSubKey(name);
            if (k is null) continue;
            if (name == "NonPackaged")
                foreach (var sub in k.GetSubKeyNames()) { using var a = k.OpenSubKey(sub); if (a != null && Active(a)) found.Add(sub.Replace('#', '\\')); }
            else if (Active(k)) found.Add(@"\WindowsApps\" + name.Split('_')[0] + "_");
        }
        return found;
    }
}
