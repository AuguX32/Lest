using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Lest;

public sealed class SavedRule { public string Name { get; set; } = ""; public Verdict Verdict { get; set; } }

public sealed class Settings
{
#if DEBUG
    const string RunKey = @"Software\LestTest-Run"; // un test ne touche jamais au vrai démarrage de Windows
#else
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
#endif
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lest");
    static string FilePath => Path.Combine(Dir, "reglages.json");

    public bool AutoMode { get; set; } = true;
    public string Icone { get; set; } = "Katana"; // lu aussi par le veilleur, voir IconChoice.Current
    public string Langue { get; set; } = ""; // vide : suit Windows ; lu aussi par le veilleur, voir Lang.Saved
    public bool LightenKept { get; set; } = true;
    public Dictionary<string, SavedRule> Rules { get; set; } = new();

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
        catch (JsonException)
        {
            // Fichier abîmé : on le met de côté plutôt que de l'écraser.
            try { File.Copy(FilePath, FilePath + ".abime", true); } catch (IOException) { }
            return new();
        }
    }

    public static DateTime Stamp => File.GetLastWriteTimeUtc(FilePath);

    /// La fenêtre et la partie en cours sont deux processus : on relit toujours avant d'écrire.
    public static Settings Update(Action<Settings> change) { var s = Load(); change(s); s.Save(); return s; }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static bool StartWithWindows
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Lest") is string; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("Lest", $"\"{Environment.ProcessPath}\" --discret");
            else k.DeleteValue("Lest", false);
        }
    }
}
