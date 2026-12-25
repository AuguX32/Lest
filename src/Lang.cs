using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace Lest;

/// Tous les textes affichés. Un fichier par langue (`langues/xx.txt`), embarqué dans l'EXE ; seule la langue choisie est lue.
/// Sans WPF : le veilleur s'en sert aussi, mais il ne lit que les quatre lignes `tray.*` placées en tête de fichier.
public static class Lang
{
    public static readonly string[] Codes = { "ar", "bg", "ca", "cs", "da", "de", "el", "en", "es", "fa", "fi", "fr", "he", "hi", "hr", "hu", "id", "it", "ja", "ko",
        "ms", "nb", "nl", "pl", "pt-BR", "pt-PT", "ro", "ru", "sk", "sv", "th", "tr", "uk", "vi", "zh-Hans", "zh-Hant" };

    static string? _code;
    internal static Dictionary<string, string>? _texts, _english; // `internal` pour les tests
    static CultureInfo? _culture;

    public static string Code => _code ??= Choose();
    public static bool Rtl => Code is "ar" or "he" or "fa";
    static bool Cjk => Code is "ja" or "zh-Hans" or "zh-Hant";

    /// Relit le choix enregistré, puis les langues de Windows.
    public static void Reset() { _code = null; _texts = null; _culture = null; }

    /// Le choix explicite, ou "" pour suivre Windows. Lecture directe, comme IconChoice : le veilleur ne charge pas le moteur JSON.
    public static string Saved()
    {
        try
        {
            var text = File.ReadAllText(Path.Combine(Settings.Dir, "reglages.json"));
            foreach (var c in Codes) if (text.Contains($"\"Langue\": \"{c}\"", StringComparison.Ordinal)) return c;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return "";
    }

    static string Choose()
    {
        var saved = Saved();
        if (saved != "") return saved;
        foreach (var tag in WindowsLanguages()) if (Match(tag) is { } c) return c;
        return "en";
    }

    /// Étiquette Windows (« de-AT », « zh-HK ») vers une langue fournie, ou null.
    public static string? Match(string tag)
    {
        var p = tag.ToLowerInvariant().Split('-', '_');
        switch (p[0])
        {
            case "zh": return p.Contains("hant") || !p.Contains("hans") && (p.Contains("tw") || p.Contains("hk") || p.Contains("mo")) ? "zh-Hant" : "zh-Hans";
            case "pt": return p.Length == 1 || p.Contains("br") ? "pt-BR" : "pt-PT";
            case "no" or "nn": return "nb";
            case "iw": return "he";
            case "in": return "id";
        }
        return Array.IndexOf(Codes, p[0]) >= 0 ? p[0] : null;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool GetUserPreferredUILanguages(uint flags, out uint count, char[]? buffer, ref uint size);

    static string[] WindowsLanguages()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("LEST_WINLANG") is { } fake) return fake.Split(',');
#endif
        uint size = 0;
        if (!GetUserPreferredUILanguages(8, out _, null, ref size) || size == 0) return Array.Empty<string>();
        var b = new char[size];
        return GetUserPreferredUILanguages(8, out _, b, ref size) ? new string(b).Split('\0', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
    }

    static StreamReader? Open(string code) => typeof(Lang).Assembly.GetManifestResourceStream($"langue-{code}.txt") is { } s ? new StreamReader(s) : null;

    /// Une ligne = « clé = texte ». `prefix` arrête la lecture dès qu'on sort du groupe demandé.
    public static Dictionary<string, string> Read(string code, string? prefix = null)
    {
        var d = new Dictionary<string, string>(prefix is null ? 96 : 4);
        using var r = Open(code);
        while (r?.ReadLine() is { } line)
        {
            var i = line.IndexOf(" = ", StringComparison.Ordinal);
            if (i <= 0 || line[0] == '#') continue;
            if (prefix != null && !line.StartsWith(prefix, StringComparison.Ordinal)) break;
            d[line[..i]] = line[(i + 3)..];
        }
        return d;
    }

    /// Pour le veilleur : rien n'est gardé en mémoire après usage.
    public static Dictionary<string, string> Tray() { var d = Read(Code, "tray."); return d.Count == 4 ? d : Read("en", "tray."); }

    static string English(string key) => (_english ??= Read("en")).TryGetValue(key, out var v) ? v : key;

    public static string T(string key) => (_texts ??= Read(Code)).TryGetValue(key, out var v) ? v : English(key);

    public static string T(string key, params object[] args)
    {
        // Un nom d'appli ou de jeu garde son sens de lecture dans une phrase arabe ou hébraïque.
        for (var i = 0; i < args.Length; i++) args[i] = args[i] switch { int n => n.ToString("N0", Culture), string s => Isolate(s), var o => o };
        try { return string.Format(T(key), args); }
        catch (FormatException) { return string.Format(English(key), args); }
    }

    public static string Isolate(string s) => !Rtl || s.Length == 0 || s[0] == '\u200F' ? s : s.Any(c => c is >= '\u0590' and < '\u0800') ? "\u200F" + s + "\u200F" : "\u200F\u200E" + s + "\u200E\u200F";

    public static string Names(IEnumerable<string> names) { var l = string.Join(Cjk ? "、" : Code is "ar" or "fa" ? "، " : ", ", names.Select(Isolate)); return Rtl ? "\u200F" + l : l; }

    /// Met des phrases bout à bout.
    public static string Join(params string[] sentences) => string.Join(Cjk ? "" : " ", sentences.Where(s => s != ""));

    /// Les formats personnalisés de Windows s'ils sont dans la langue affichée, sinon ceux de la langue.
    public static CultureInfo Culture => _culture ??= FindCulture();
    static CultureInfo FindCulture()
    {
        var here = CultureInfo.CurrentCulture;
        if (Match(here.Name) == Code && here.Name != "") return here;
        var c = (CultureInfo)CultureInfo.GetCultureInfo(Code switch { "ar" => "ar-SA", "es" => "es-ES", "zh-Hans" => "zh-CN", "zh-Hant" => "zh-TW", _ => Code }).Clone();
        if (Code == "fa") c.NumberFormat.NumberDecimalSeparator = "."; // « / » se lirait comme une fraction avec des chiffres européens
        return c;
    }

    public static string Size(long bytes)
    {
        var mb = bytes / 1048576.0;
        var s = mb >= 1000 ? T("unit.gb").Replace("{0}", (mb / 1024).ToString("0.0", Culture)) : T("unit.mb").Replace("{0}", Math.Max(1, Math.Round(mb)).ToString("0", Culture));
        return Isolate(s); // sinon « 2.5 GB » se lit « GB 2.5 » en hébreu
    }
}
