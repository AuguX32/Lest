#if DEBUG
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lest;

/// Absent de la version finale. Variables d'environnement, pour que les processus enfants en héritent.
static partial class TestHooks
{
    static string? Env(string n) => Environment.GetEnvironmentVariable(n);
    public static void Read()
    {
        Settings.Dir = Env("LEST_DATA") ?? throw new ArgumentException("LEST_DATA requis en test");
        Program.Suffix = "-test" + Env("LEST_ID");
        Scanner.TestScope = Env("LEST_SCOPE") ?? @"Z:\rien\"; // par défaut, un test ne peut rien fermer
        SteamWatcher.KeyPath = Env("LEST_STEAMKEY") ?? @"Software\LestTestAbsent";
    }

    public static void Log(string file, string line) { if (Env("LEST_DATA") != null) File.AppendAllText(Path.Combine(Settings.Dir, file), line + "\n"); }

    static string Rules()
    {
        var a = Fake(Verdict.Close, "x.exe")[0];
        CloseResult R(Outcome o, long f) => new(a, o, f);
        var cases = new (string, bool, CloseResult[])[] { ("rien", false, new CloseResult[0]), ("fermee", true, new[] { R(Outcome.Closed, 9) }), ("deja partie, 0 octet", false, new[] { R(Outcome.Closed, 0) }),
            ("en attente", false, new[] { R(Outcome.Closed, 9), R(Outcome.WaitingForUser, 0) }), ("refusee", false, new[] { R(Outcome.Closed, 9), R(Outcome.Refused, 0) }) };
        return string.Join("\n", cases.Select(c => $"{(Success.Of(c.Item3) == c.Item2 ? "OK   " : "ECHEC")} {c.Item1} -> animation {(c.Item2 ? "oui" : "non")}"));
    }

    static List<AppGroup> Fake(Verdict v, params string[] exes) => exes.Select(e => { var g = new AppGroup { Key = "demo" + e, Name = Scanner.NameOf(e), Path = e, Verdict = v, Reason = "En arrière-plan" }; g.Procs.Add(new Proc(1, 0, e, e, 1, (120L + e.Length * 7) << 20, true)); return g; }).ToList();

    public static async void Run(App app, MainWindow main)
    {
        if (Env("LEST_BOOT") is { } id)
        {
            bool On() => Boot.List().Single(r => r.Id == id).Enabled;
            var a = On(); Boot.Set(id, false); var b = On(); Boot.Set(id, true); var c = On();
            File.WriteAllText(Path.Combine(Settings.Dir, "demarrage.txt"), $"{a} {b} {c}");
        }
        if (Env("LEST_REGLES") != null) File.WriteAllText(Path.Combine(Settings.Dir, "regles.txt"), Rules());
        if (Env("LEST_ICONES") != null)
        {
            await Task.Delay(2500);
            foreach (var b in new[] { main.IconLift, main.IconOrion, main.IconKatana, main.IconOrion }) { b.IsChecked = true; await Task.Delay(400); Log("icones.txt", $"{app.Settings.Icone} {IconChoice.All[IconChoice.Current()]}"); }
        }
        if (Env("LEST_SIMULATION") != null) await Simulation(app, main);
        if (Env("LEST_LANGUES") != null) await Languages(app);
        if (Env("LEST_MISEENPAGE") is { } pages) await Layout(app, pages);
        if (Env("LEST_LANGUES") != null || Env("LEST_MISEENPAGE") != null) { app.Shutdown(); return; }
        if (Env("LEST_SHOTS") is not { } dir) return;
        Scanner.TestScope = null; // lecture seule : on n'appelle jamais Closer ici
        var w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var demo = new[] { w + @"\explorer.exe", w + @"\regedit.exe", w + @"\notepad.exe", w + @"\System32\mspaint.exe", w + @"\System32\cmd.exe" }.Where(File.Exists).ToArray();
        await Task.Delay(3500); Shot(main, dir, "applis.png");
        var keys = main.AppList.Items.Cast<Row>().Take(4).Select(r => r.App.Key).ToHashSet();
        await Film(main, dir, "coupe-fenetre.png", main.CutRows(keys), 0, 200, 290, 420, 600, 780, 950, 1200);
        await Task.Delay(3500);
        var times = new List<double>(); var last = TimeSpan.Zero;
        void Tick(object? s, EventArgs a) { var t = ((RenderingEventArgs)a).RenderingTime; if (t != last) { if (last != TimeSpan.Zero) times.Add((t - last).TotalMilliseconds); last = t; } }
        CompositionTarget.Rendering += Tick; await main.CutRows(main.AppList.Items.Cast<Row>().Take(4).Select(r => r.App.Key).ToHashSet()); CompositionTarget.Rendering -= Tick;
        times.Sort(); File.WriteAllText(Path.Combine(dir, "fluidite.txt"), $"{times.Count} images, moyenne {1000 / times.Average():0} i/s, 95e centile {times[(int)(times.Count * .95)]:0} ms, pire {times[^1]:0} ms");
        main.TabBoot.IsChecked = true; await Task.Delay(600); Shot(main, dir, "demarrage.png");
        main.TabSettings.IsChecked = true; await Task.Delay(600); Shot(main, dir, "reglages.png");
        main.TabApps.IsChecked = true;
        var toast = new ToastWindow(Fake(Verdict.Close, demo).Select(a => new CloseResult(a, Outcome.Closed, a.Memory)).ToList(), true);
        await Film(toast, dir, "coupe-jeu.png", toast.Play(), 500, 850, 980, 1150, 1700, 2450, 2650, 3000);
        await Film(main, dir, "victoire.png", main.PlayVictory("≈ 590 Mo libérés", "film"), 100, 500, 720, 830, 920, 1100, 1700, 2400);
        var p = new PromptWindow(Fake(Verdict.Ask, demo), "Hades II"); p.Show(); await Task.Delay(600);
        foreach (Row r in p.List.Items) r.Selected = r.Name != p.List.Items.Cast<Row>().First().Name;
        p.CloseButton.IsEnabled = true; p.CloseButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await Film(p, dir, "coupe-question.png", p.Conclude(p.List.Items.Cast<Row>().Where(r => r.Selected).Select(r => new CloseResult(r.App, Outcome.Closed, r.App.Memory)).ToList(), "4 applis fermées.", true), 60, 260, 330, 620, 900, 1500, 2100, 2700);
        app.Shutdown();
    }

    /// Simule, note ce que montre chaque colonne et que rien n'a bougé, change une règle, puis clique sur « Libérer maintenant ».
    static async Task Simulation(App app, MainWindow main)
    {
        void Click(System.Windows.Controls.Button b) => b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        string Seen() => string.Join(" | ", main.SimColumns.Children.Cast<System.Windows.Controls.Border>().Select(c => string.Join(",", Tree(c).OfType<System.Windows.Controls.ItemsControl>().Single().Items.Cast<Row>().Select(r => r.App.Name).Order())));
        int Alive() => Scanner.Scan(app.Settings).Sum(g => g.Procs.Count);
        await Task.Delay(3500);
        var before = Alive(); Click(main.SimButton); await Task.Delay(700); main.UpdateLayout();
        Log("simulation.txt", "simulation : " + Seen()); Shot(main, Settings.Dir, "simulation.png");
        await Task.Delay(4000); Log("simulation.txt", $"rien ferme : {before == Alive()}, simulation active : {main.Simulating}");
        if (main.AppList.Items.Cast<Row>().FirstOrDefault(r => r.App.Name == "bascule") is { } row) { row.IsKeep = true; await Task.Delay(400); Log("simulation.txt", "bascule gardee : " + Seen()); }
        Click(main.ReleaseButton); Log("simulation.txt", $"liberation : simulation active {main.Simulating}, boutons {main.ReleaseButton.IsEnabled}/{main.SimButton.IsEnabled}");
        while (app.Busy) await Task.Delay(100);
        await Task.Delay(500); Log("simulation.txt", $"fini : {main.StatusText.Text}"); Shot(main, Settings.Dir, "apres.png");
    }

    public static async void Yes(PromptWindow p)
    {
        if (Env("LEST_YES") is null) return;
        await Task.Delay(700);
        File.WriteAllLines(Path.Combine(Settings.Dir, "question.txt"), p.List.Items.Cast<Row>().Select(r => r.App.Name).Append(p.TitleText.Text));
        foreach (Row r in p.List.Items) r.Selected = r.App.Name != "garde";
        p.CloseButton.IsEnabled = true; p.CloseButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        while (p.Result.Visibility != Visibility.Visible) await Task.Delay(100);
        File.WriteAllText(Path.Combine(Settings.Dir, "statut.txt"), p.ResultText.Text);
    }

    static async Task Film(Window win, string dir, string name, Task play, params int[] at)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); var frames = new List<BitmapSource>();
        foreach (var ms in at) { var wait = ms - (int)clock.ElapsedMilliseconds; if (wait > 0) await Task.Delay(wait); if (win.IsVisible) frames.Add(Render(win, .62)); }
        double fw = frames.Max(f => f.PixelWidth), fh = frames.Max(f => f.PixelHeight); var cols = fw > 400 ? 3 : 4;
        var d = new DrawingVisual();
        using (var c = d.RenderOpen()) for (var i = 0; i < frames.Count; i++) c.DrawImage(frames[i], new Rect(i % cols * (fw + 8), i / cols * (fh + 8), frames[i].PixelWidth, frames[i].PixelHeight));
        var sheet = new RenderTargetBitmap((int)(cols * (fw + 8)), (int)((frames.Count + cols - 1) / cols * (fh + 8)), 96, 96, PixelFormats.Pbgra32); sheet.Render(d);
        Save(sheet, Path.Combine(dir, name));
        await play;
    }
    static RenderTargetBitmap Render(Window w, double k)
    {
        var v = (FrameworkElement)w.Content; var r = new Rect(0, 0, v.ActualWidth, v.ActualHeight);
        var b = new RenderTargetBitmap((int)(r.Width * k), (int)(r.Height * k), 96 * k, 96 * k, PixelFormats.Pbgra32); var d = new DrawingVisual();
        using (var c = d.RenderOpen()) { c.DrawRectangle(w.Background, null, r); c.DrawRectangle(new VisualBrush(v) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = r }, null, r); }
        b.Render(d); return b;
    }
    static void Shot(Window w, string dir, string name) => Save(Render(w, 1.2), Path.Combine(dir, name));
    static void Save(BitmapSource b, string path) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(path); e.Save(f); }
}
#endif
