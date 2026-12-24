using System.Windows;
using System.Windows.Threading;

namespace Lest;

public partial class App : Application
{
    const long PromptFloor = 20L * 1024 * 1024; // en dessous, déranger l'utilisateur n'en vaut pas la peine
    bool _game, _releaseNow;
    public Settings Settings { get; set; } = new();
    public SteamWatcher Steam { get; } = new();
    public bool Busy { get; private set; }
    MainWindow? _main;
    PromptWindow? _prompt;

    public App Mode(bool game, bool releaseNow) { _game = game; _releaseNow = releaseNow; return this; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Deux fois moins de mémoire, et la carte graphique reste entièrement au jeu.
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        Settings = Settings.Load();
        Steam.Poll(out _);
        if (_game)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (_, _) => { Steam.Poll(out var stopped); if (stopped) _prompt?.Close(); };
            timer.Start();
            await GameStarted();
            Shutdown();
            return;
        }
        if (Settings.StartWithWindows) Settings.StartWithWindows = true; // suit l'appli si elle a été déplacée
        _main = new MainWindow(this);
        _main.Closed += (_, _) => Shutdown(); // la fenêtre quitte la mémoire, le veilleur reste
        Listen("Lest-afficher", ShowMain);
        Listen("Lest-liberer", async () => { ShowMain(); await ReleaseByHand(); });
        ShowMain();
#if DEBUG
        TestHooks.Run(this, _main);
#endif
        if (_releaseNow) await ReleaseByHand();
    }

    void Listen(string name, Action act)
    {
        var ev = new EventWaitHandle(false, EventResetMode.AutoReset, name + Lest.Program.Suffix);
        ThreadPool.RegisterWaitForSingleObject(ev, (_, _) => Dispatcher.BeginInvoke(act), null, -1, false);
    }

    void ShowMain() { _main!.Show(); if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal; _main.Activate(); }

    async Task GameStarted()
    {
        if (Steam.Current == 0) return;
        var settings = Settings;
        var apps = await Task.Run(() => Scanner.Scan(settings));
        var results = await Closer.CloseAll(apps.Where(a => a.Verdict == Verdict.Close));
        var closed = results.Where(r => r.Outcome == Outcome.Closed).ToList();
        // Une seule animation par libération, à la fin : ici s'il n'y a rien à demander, sinon après la réponse.
        if (closed.Count > 0) await new ToastWindow(closed, Doubts(apps).Count == 0 && Success.Of(results)).Play();
        await Ask(apps, Steam.GameName, results);
        if (Settings.LightenKept && Steam.Current != 0) await Lighten(true);
        if (SteamWatcher.ReadId() == 0) Lightener.Restore(); // partie déjà finie : le veilleur est peut-être passé avant nous
    }

    public async Task ReleaseByHand()
    {
        if (Busy) return;
        Busy = true;
        try
        {
            var settings = Settings;
            _main!.SetStatus("Lest prépare la lame…");
            var apps = await Task.Run(() => Scanner.Scan(settings));
            var results = await Closer.CloseAll(apps.Where(a => a.Verdict == Verdict.Close));
            await _main.CutRows(results.Where(r => r.Outcome == Outcome.Closed).Select(r => r.App.Key).ToHashSet());
            results.AddRange(await Ask(apps, null, results));
            var lighter = Settings.LightenKept ? await Lighten(false) : 0;
            _main.SetStatus(Describe(results) + (lighter > 0 ? " Les applis restantes sont allégées." : ""));
            if (Success.Of(results)) await _main.PlayVictory($"≈ {Format.Size(results.Sum(r => r.Freed))} libérés", "libération");
        }
        finally { Busy = false; }
        await _main!.RefreshAsync();
    }

    Task<int> Lighten(bool untilGameEnds)
    {
        var settings = Settings; var front = Native.ForegroundPid();
        return Task.Run(() => Lightener.Lighten(Scanner.Lightenable(settings, front), untilGameEnds));
    }

    static List<AppGroup> Doubts(List<AppGroup> apps) => apps.Where(a => a.Verdict == Verdict.Ask && a.Memory >= PromptFloor).ToList();

    /// Une seule question pour tous les doutes. Sans réponse, rien ne se ferme.
    async Task<List<CloseResult>> Ask(List<AppGroup> apps, string? game, List<CloseResult> before)
    {
        var doubts = Doubts(apps);
        if (doubts.Count == 0 || (game != null && Steam.Current == 0)) return new();
        _prompt = new PromptWindow(doubts, game);
        _prompt.Show();
#if DEBUG
        TestHooks.Yes(_prompt);
#endif
        var picked = await _prompt.Answer;
        if (_prompt.Remember)
        {
            Settings = Settings.Update(s => { foreach (var a in doubts) s.Rules[a.Key] = new SavedRule { Name = a.Name, Verdict = picked.Contains(a) ? Verdict.Close : Verdict.Keep }; });
            _main?.LoadSettings();
        }
        var results = await Closer.CloseAll(picked);
        if (picked.Count > 0) await _prompt.Conclude(results, Describe(results), game != null && Success.Of(before.Concat(results).ToList()));
        _prompt = null;
        return results;
    }

    static string Describe(List<CloseResult> results)
    {
        var closed = results.Where(r => r.Outcome == Outcome.Closed).ToList();
        var waiting = results.Where(r => r.Outcome == Outcome.WaitingForUser).Select(r => r.App.Name).ToList();
        var refused = results.Where(r => r.Outcome == Outcome.Refused).Select(r => r.App.Name).ToList();
        var text = closed.Count == 0 ? "Aucune appli fermée." : $"{Format.Count(closed.Count)}, environ {Format.Size(closed.Sum(r => r.Freed))} libérés.";
        if (waiting.Count > 0) text += $" Laissé ouvert, attend ta réponse : {string.Join(", ", waiting)}.";
        if (refused.Count > 0) text += $" Windows a refusé de fermer : {string.Join(", ", refused)}.";
        return text;
    }
}
