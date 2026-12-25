using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Lest;

/// Steam inscrit lui-même le jeu en cours dans le registre (RunningAppID).
public sealed class SteamWatcher
{
    public static string KeyPath = @"Software\Valve\Steam";
    // Logiciels vendus sur Steam qui tournent en permanence et ne sont pas des jeux.
    static readonly HashSet<uint> NotGames = new() { 431960 /* Wallpaper Engine */, 250820 /* SteamVR */, 629520 /* Soundpad */ };

    public uint Current { get; private set; }
    public string? GameName { get; private set; }

    /// Vrai si un nouveau jeu vient de démarrer ; `stopped` si le jeu en cours s'est arrêté.
    public bool Poll(out bool stopped)
    {
        var id = ReadId();
        stopped = id == 0 && Current != 0;
        if (id == Current) return false;
        Current = id;
        GameName = id == 0 ? null : FindName(id) ?? Lang.T("game.unknown");
        return id != 0;
    }

    public static uint ReadId()
    {
        using var k = Registry.CurrentUser.OpenSubKey(KeyPath);
        if (k?.GetValue("RunningAppID") is not int raw || raw == 0) return 0;
        var id = unchecked((uint)raw);
        if (NotGames.Contains(id)) return 0;
        // Après un plantage de Steam, la valeur peut rester : on vérifie qu'il tourne.
        foreach (var p in Native.Snapshot()) if (p.Exe.Equals("steam.exe", StringComparison.OrdinalIgnoreCase)) return id;
        return 0;
    }

    static string? FindName(uint id)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(KeyPath);
            if (k?.GetValue("SteamPath") is not string root) return null;
            var libs = new List<string> { root };
            var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                libs.AddRange(Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"").Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            foreach (var lib in libs)
            {
                var acf = Path.Combine(lib, "steamapps", $"appmanifest_{id}.acf");
                if (!File.Exists(acf)) continue;
                var m = Regex.Match(File.ReadAllText(acf), "\"name\"\\s+\"([^\"]+)\"");
                if (m.Success) return m.Groups[1].Value;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }
}
