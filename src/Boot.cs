using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Lest;

/// Applis lancées avec Windows. L'interrupteur utilise le même réglage que le Gestionnaire des tâches :
/// rien n'est supprimé, et on peut le réactiver des deux côtés.
static class Boot
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    const string Store = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

    public static List<BootRow> List()
    {
        var rows = new List<BootRow>();
        using (var k = Registry.CurrentUser.OpenSubKey(Run))
            foreach (var name in k?.GetValueNames() ?? Array.Empty<string>())
            {
                if (name is "" or "Lest" || k!.GetValue(name) is not string cmd) continue;
                var m = Regex.Match(Environment.ExpandEnvironmentVariables(cmd), "^\\s*(?:\"([^\"]+)\"|(.+?\\.exe))", RegexOptions.IgnoreCase);
                var path = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                var exists = File.Exists(path);
                rows.Add(new BootRow { Id = @"Run\" + name, Name = Lang.Isolate(exists ? Scanner.NameOf(path) : name), Source = Lang.T("boot.session"), Path = exists ? path : null, Enabled = IsOn(@"Run\" + name), Toggle = true });
            }
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if (Directory.Exists(folder))
            foreach (var f in Directory.GetFiles(folder))
            {
                var file = Path.GetFileName(f);
                if (file.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                rows.Add(new BootRow { Id = @"StartupFolder\" + file, Name = Lang.Isolate(Path.GetFileNameWithoutExtension(file)), Source = Lang.T("boot.folder"), Path = f, Enabled = IsOn(@"StartupFolder\" + file), Toggle = true });
            }
        using (var root = Registry.CurrentUser.OpenSubKey(Store))
            foreach (var family in root?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (family.StartsWith("MicrosoftWindows.", StringComparison.OrdinalIgnoreCase)) continue;
                using var app = root!.OpenSubKey(family);
                foreach (var task in app?.GetSubKeyNames() ?? Array.Empty<string>())
                {
                    using var t = app!.OpenSubKey(task);
                    if (t?.GetValue("State") is not int state || state != 2) continue;
                    var name = family[(family.IndexOf('.') + 1)..].Split('_')[0];
                    rows.Add(new BootRow { Id = family + task, Name = Lang.Isolate(Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ")), Source = Lang.T("boot.store"), Enabled = true });
                    break;
                }
            }
        return rows.OrderByDescending(r => r.Enabled).ThenByDescending(r => r.Toggle).ThenBy(r => r.Name).ToList();
    }

    static (string key, string name) Split(string id) { var i = id.IndexOf('\\'); return (Approved + id[..i], id[(i + 1)..]); }

    static bool IsOn(string id)
    {
        var (key, name) = Split(id);
        using var k = Registry.CurrentUser.OpenSubKey(key);
        return k?.GetValue(name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
    }

    public static void Set(string id, bool on)
    {
        var (key, name) = Split(id);
        var data = new byte[12];
        data[0] = (byte)(on ? 2 : 3);
        if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
        using var k = Registry.CurrentUser.CreateSubKey(key);
        k.SetValue(name, data, RegistryValueKind.Binary);
    }
}
