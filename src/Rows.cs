using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lest;

public static class Format
{
    static readonly System.Globalization.CultureInfo Fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
    public static string Count(int n) => n == 1 ? "1 appli fermée" : $"{n} applis fermées";
    public static string Size(long bytes)
    {
        var mb = bytes / 1048576.0;
        return mb >= 1000 ? (mb / 1024).ToString("0.0", Fr) + " Go" : Math.Max(1, Math.Round(mb)).ToString("0", Fr) + " Mo";
    }
}

public static class Icons
{
    static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    public static ImageSource? For(string path)
    {
        if (Cache.TryGetValue(path, out var img)) return img;
        try
        {
            var ico = Native.IconOf(path);
            if (ico != 0)
                try { img = Imaging.CreateBitmapSourceFromHIcon(ico, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); img.Freeze(); }
                finally { Native.DestroyIcon(ico); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception) { }
        return Cache[path] = img;
    }
}

public sealed class Row : INotifyPropertyChanged
{
    readonly Action<Row, Verdict>? _setRule;
    public AppGroup App { get; private set; }
    public Row(AppGroup app, Action<Row, Verdict>? setRule = null) { App = app; _setRule = setRule; }

    public string Name => App.Name;
    public string Reason => App.Reason;
    public string Memory => Format.Size(App.Memory);
    public ImageSource? Icon => Icons.For(App.Path);
    public bool Selected { get; set; }
    public bool IsKeep { get => App.Verdict == Verdict.Keep; set => Set(value, Verdict.Keep); }
    public bool IsAsk { get => App.Verdict == Verdict.Ask; set => Set(value, Verdict.Ask); }
    public bool IsClose { get => App.Verdict == Verdict.Close; set => Set(value, Verdict.Close); }

    void Set(bool on, Verdict v) { if (on && App.Verdict != v) _setRule?.Invoke(this, v); }
    public void Update(AppGroup app) { App = app; PropertyChanged?.Invoke(this, new(null)); }
    public event PropertyChangedEventHandler? PropertyChanged;
}

/// Appli lancée avec Windows. `Toggle` est faux pour celles que seul Windows peut régler.
public sealed class BootRow
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Source { get; init; }
    public string? Path { get; init; }
    public bool Enabled { get; set; }
    public bool Toggle { get; init; }
    public ImageSource? Icon => Path is null ? null : Icons.For(Path);
    public Visibility SwitchVisibility => Toggle ? Visibility.Visible : Visibility.Collapsed;
    public Visibility LinkVisibility => Toggle ? Visibility.Collapsed : Visibility.Visible;
}

public sealed record RuleRow(string Key, string Name, string Text);
