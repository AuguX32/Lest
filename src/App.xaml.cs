using System.Windows;
using System.Windows.Threading;

namespace Lest;

public partial class App : Application
{
    const long PromptFloor = 20L * 1024 * 1024; // en dessous, déranger l'utilisateur n'en vaut pas la peine
    public const long SmallApp = 5L * 1024 * 1024; // en dessous, une appli sans règle n'est ni affichée ni demandée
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
        LangLook.Apply(Resources);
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
        _main = NewWindow();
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

    MainWindow NewWindow()
    {
        var w = new MainWindow(this);
        w.Closed += (_, _) => { if (_main == w) Shutdown(); }; // la fenêtre quitte la mémoire, le veilleur reste
        return w;
    }

    /// Enregistre la langue, puis rouvre la fenêtre au même endroit : tous les textes sont relus, rien d'autre ne change.
    public void ChangeLanguage(string code)
    {
        Settings = Settings.Update(s => s.Langue = code);
        Lang.Reset();
        LangLook.Apply(Resources);
        var old = _main!;
        _main = NewWindow();
        _main.TakePlaceOf(old);
        old.Close();
        Watcher.Refresh();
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
            _main!.PrepareRelease();
            _main.SetStatus(Lang.T("status.preparing"));
            var apps = await Task.Run(() => Scanner.Scan(settings));
            var results = await Closer.CloseAll(apps.Where(a => a.Verdict == Verdict.Close));
            await _main.CutRows(results.Where(r => r.Outcome == Outcome.Closed).Select(r => r.App.Key).ToHashSet());
            results.AddRange(await Ask(apps, null, results));
            var lighter = Settings.LightenKept ? await Lighten(false) : 0;
            _main.SetStatus(Lang.Join(Describe(results), lighter > 0 ? Lang.T("result.lighter") : ""));
            if (Success.Of(results)) await _main.PlayVictory(Lang.T("result.freed", Lang.Size(results.Sum(r => r.Freed))), "libération");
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

    /// À la main, on demande pour tout ce que la fenêtre affiche sous « Demander » : la simulation et la libération disent la même chose.
    static List<AppGroup> DoubtsByHand(List<AppGroup> apps, Settings s) => apps.Where(a => a.Verdict == Verdict.Ask && (a.Memory >= SmallApp || s.Rules.ContainsKey(a.Key))).ToList();

    /// Une seule question pour tous les doutes. Sans réponse, rien ne se ferme.
    async Task<List<CloseResult>> Ask(List<AppGroup> apps, string? game, List<CloseResult> before)
    {
        var doubts = game is null ? DoubtsByHand(apps, Settings) : Doubts(apps);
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

    public static string Describe(List<CloseResult> results)
    {
        var closed = results.Where(r => r.Outcome == Outcome.Closed).ToList();
        var waiting = results.Where(r => r.Outcome == Outcome.WaitingForUser).Select(r => r.App.Name).ToList();
        var refused = results.Where(r => r.Outcome == Outcome.Refused).Select(r => r.App.Name).ToList();
        var size = Lang.Size(closed.Sum(r => r.Freed));
        return Lang.Join(closed.Count switch { 0 => Lang.T("result.none"), 1 => Lang.T("result.closed.one", size), var n => Lang.T("result.closed.other", n, size) },
            waiting.Count > 0 ? Lang.T("result.waiting", Lang.Names(waiting)) : "",
            refused.Count > 0 ? Lang.T("result.refused", Lang.Names(refused)) : "");
    }
}
