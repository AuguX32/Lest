using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lest;

public partial class MainWindow : Window
{
    readonly App _app;
    readonly ObservableCollection<Row> _rows = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    bool _scanning, _cutting;
    DateTime _stamp;
    double _shownFree;

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        AppList.ItemsSource = _rows;
        _timer.Tick += async (_, _) => await RefreshAsync();
        Loaded += async (_, _) => { Intro(); _timer.Start(); await RefreshAsync(); RiseRows(); };
        StateChanged += (_, _) => { Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0); if (WindowState == WindowState.Minimized) Native.EmptyWorkingSet(Native.GetCurrentProcess()); };
        SourceInitialized += (_, _) => { var round = 2; Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, 4); };
        AutoText.Text = Lang.T("set.auto.text", Lang.T("verdict.close"), Lang.T("verdict.ask"));
        NoRules.Text = Lang.T("rules.none", Lang.T("tab.apps"));
        foreach (var (tile, name) in new[] { (IconKatana, "look.katana"), (IconLift, "look.memory"), (IconOrion, "look.monogram") }) AutomationProperties.SetName(tile, Lang.T("look.icon", Lang.T(name)));
        SimNote.Text = Lang.T("sim.note", Lang.T("apps.release"));
        _columns = new[] { new SimColumn(this, Verdict.Close, "Buoy", "legend.close"), new SimColumn(this, Verdict.Ask, "Sand", "legend.ask"), new SimColumn(this, Verdict.Keep, "Kept", "legend.keep") };
        LoadSettings();
        SetStatus();
    }

    readonly SimColumn[] _columns;
    public bool Simulating { get; private set; }

    /// Une colonne de la simulation : un verdict, le nombre d'applis, leur mémoire, et la liste.
    sealed class SimColumn
    {
        public readonly Verdict Verdict;
        readonly TextBlock _total = new() { FontSize = 13, Foreground = Paint("Soft"), Margin = new Thickness(0, 1, 0, 8) };
        readonly TextBlock _none = new() { Text = Lang.T("sim.none"), Foreground = Paint("Soft"), Margin = new Thickness(0, 5, 0, 0) };
        public readonly ItemsControl List = new() { Focusable = false };

        public SimColumn(MainWindow w, Verdict v, string brush, string title)
        {
            Verdict = v;
            List.ItemTemplate = (DataTemplate)w.Resources["SimRow"];
            var head = new StackPanel { Children = { new TextBlock { Text = Lang.T(title), Foreground = Paint(brush), FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, _total } };
            DockPanel.SetDock(head, Dock.Top);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = new StackPanel { Margin = new Thickness(0, 0, 6, 0), Children = { _none, List } } };
            w.SimColumns.Children.Add(new Border { Background = Paint("Panel"), BorderBrush = Paint(brush), BorderThickness = new Thickness(0, 3, 0, 0), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 8, 10), Margin = new Thickness(6, 0, 6, 0), Child = new DockPanel { Children = { head, scroll } } });
        }

        /// Rend la mémoire totale de la colonne.
        public long Show(IEnumerable<Row> all)
        {
            var rows = all.Where(r => r.App.Verdict == Verdict).OrderByDescending(r => r.App.Memory).ToList();
            // Même contenu : les lignes se mettent à jour seules et le défilement ne bouge pas.
            if (List.ItemsSource is not List<Row> old || !old.SequenceEqual(rows)) List.ItemsSource = rows;
            var sum = rows.Sum(r => r.App.Memory);
            _none.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _total.Text = rows.Count == 0 ? "0" : $"{rows.Count.ToString("N0", Lang.Culture)} · {Lang.Size(sum)}";
            return sum;
        }
    }

    /// Montre ou quitte la simulation. Rien n'est jamais fermé d'ici.
    public void Simulate(bool on)
    {
        if (Simulating == on) return;
        Simulating = on;
        SimButton.Content = Lang.T(on ? "sim.exit" : "sim.open");
        AppScroll.Visibility = Legend.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        SimPage.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) { ShowSimulation(); Rise(SimPage, 0); }
    }

    void ShowSimulation()
    {
        var sums = _columns.ToDictionary(c => c.Verdict, c => c.Show(_rows));
        void Line(TextBlock t, string key, long size) { t.Visibility = size > 0 ? Visibility.Visible : Visibility.Collapsed; if (size > 0) t.Text = Lang.T(key, Lang.Size(size)); }
        Line(SimGain, "sim.gain", sums[Verdict.Close]);
        Line(SimMore, "sim.more", sums[Verdict.Ask]);
        SimSmall.Text = SmallText.Text;
    }

    bool _replacing;
    public void TakePlaceOf(MainWindow old)
    {
        _replacing = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Left, Top, Width, Height) = (old.RestoreBounds.Left, old.RestoreBounds.Top, old.RestoreBounds.Width, old.RestoreBounds.Height);
        TabSettings.IsChecked = true;
        Show();
        WindowState = old.WindowState;
        SettingsPage.ScrollToVerticalOffset(old.SettingsPage.VerticalOffset);
        LangPick.Focus();
    }

    /// Au clavier, les flèches parcourent la liste ; le choix compte à la fermeture, sur Entrée ou en quittant le champ.
    void OnLanguage(object? s, EventArgs e)
    {
        if (LangPick.IsDropDownOpen || LangPick.SelectedItem is not LangRow r || r.Code == Lang.Saved()) return;
        Dispatcher.BeginInvoke(() => { if (IsVisible && r.Code != Lang.Saved()) _app.ChangeLanguage(r.Code); });
    }
    void OnLanguageKey(object s, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) OnLanguage(s, e); }

    /// Le logo est tranché à l'ouverture : les deux moitiés s'écartent sous un trait de lumière.
    void Intro()
    {
        if (!SlashLayer.Motion || _replacing) return;
        LogoCut.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (250, 1, null), (520, 1, null), (760, 0, SlashLayer.In)));
        LogoCut.BeginAnimation(Shape.StrokeDashOffsetProperty, SlashLayer.Keys((0, 36, null), (250, 36, null), (470, 0, SlashLayer.InOut)));
        foreach (var (t, x, y) in new[] { (LogoTop, 1.0, 1.0), (LogoFoot, -1.0, -1.0) })
        {
            t.BeginAnimation(TranslateTransform.XProperty, SlashLayer.Keys((0, x, null), (520, x, null), (640, -2.4 * x, SlashLayer.Out), (900, 0, SlashLayer.InOut)));
            t.BeginAnimation(TranslateTransform.YProperty, SlashLayer.Keys((0, y, null), (520, y, null), (640, -2.4 * y, SlashLayer.Out), (900, 0, SlashLayer.InOut)));
        }
    }

    void RiseRows()
    {
        if (!SlashLayer.Motion) return;
        for (var i = 0; i < Math.Min(_rows.Count, 8); i++) if (Container(_rows[i]) is { } el) Rise(el, i * 35);
    }

    static void Rise(UIElement el, int delay)
    {
        if (!SlashLayer.Motion) return;
        var t = new TranslateTransform(); el.RenderTransform = t;
        el.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (delay, 0, null), (delay + 220, 1, SlashLayer.Out)));
        t.BeginAnimation(TranslateTransform.YProperty, SlashLayer.Keys((0, 16, null), (delay, 16, null), (delay + 300, 0, SlashLayer.Out)));
    }

    string? _icon;
    void ApplyIcon()
    {
        var name = IconChoice.All.Contains(_app.Settings.Icone) ? _app.Settings.Icone : "Katana";
        if (_icon == name) return;
        _icon = name;
        Icon = Artwork.WindowIcon(name);
        LogoA.Source = LogoB.Source = Artwork.Picture(name, 32);
        (name switch { "Lift" => IconLift, "Orion" => IconOrion, _ => IconKatana }).IsChecked = true;
    }

    void OnIcon(object s, RoutedEventArgs e)
    {
        var name = (string)((RadioButton)s).Tag;
        if (_icon is null || name == _icon) return;
        _app.Settings = Settings.Update(x => x.Icone = name);
        ApplyIcon();
        Watcher.Refresh();
    }

    async void OnPreview(object s, RoutedEventArgs e) { if (!VictoryCard.IsVisible) await PlayVictory(Lang.T("look.sample"), "aperçu"); }

    /// Une lecture, puis la carte s'efface et rend sa mémoire.
    public async Task PlayVictory(string text, string why)
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        VictoryText.Text = text;
        VictoryCard.Visibility = Visibility.Visible;
        VictoryCard.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (220, 1, SlashLayer.Out)));
        if (SlashLayer.Motion) VictoryLift.BeginAnimation(TranslateTransform.YProperty, SlashLayer.Keys((0, 22, null), (340, 0, SlashLayer.Out)));
        await Victory.PlayOnce(why);
        VictoryCard.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 1, null), (220, 0, SlashLayer.In)));
        await Task.Delay(230);
        VictoryCard.Visibility = Visibility.Collapsed;
        Victory.Clear();
    }

    FrameworkElement? Container(Row r) => AppList.ItemContainerGenerator.ContainerFromItem(r) as FrameworkElement;

    /// Tranche les lignes des applis fermées, puis referme l'espace qu'elles occupaient.
    public async Task CutRows(HashSet<string> keys)
    {
        var rows = _rows.Where(r => keys.Contains(r.App.Key)).ToList();
        if (rows.Count == 0) return;
        _cutting = true;
        try
        {
            if (AppsPage.IsVisible && WindowState != WindowState.Minimized)
            {
                AppScroll.ScrollToTop(); UpdateLayout();
                var els = rows.Select(Container).OfType<FrameworkElement>().ToList();
                foreach (var el in els) el.BeginAnimation(OpacityProperty, null);
                await Slash.Cut(els);
                if (SlashLayer.Motion)
                {
                    foreach (var el in els) el.BeginAnimation(HeightProperty, SlashLayer.Keys((0, el.ActualHeight, null), (240, 0, SlashLayer.Out)));
                    await Task.Delay(250);
                }
            }
            foreach (var r in rows) _rows.Remove(r);
        }
        finally { _cutting = false; }
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_scanning || _cutting || !IsVisible || WindowState == WindowState.Minimized) return;
        _scanning = true;
        try
        {
            if (_stamp != Settings.Stamp) { _stamp = Settings.Stamp; _app.Settings = Settings.Load(); LoadSettings(); }
            if (_app.Steam.Poll(out var stopped) || stopped) SetStatus();
            var settings = _app.Settings;
            var apps = await Task.Run(() => Scanner.Scan(settings));
            if (!_cutting) Fill(apps);
        }
        finally { _scanning = false; }
    }

    void Fill(List<AppGroup> apps)
    {
        // Un réglage a pu changer pendant l'analyse : il l'emporte.
        foreach (var a in apps) if (_app.Settings.Rules.TryGetValue(a.Key, out var r) && !(a.MicInUse && r.Verdict == Verdict.Close)) (a.Verdict, a.Reason) = (r.Verdict, Lang.T("reason.choice"));
        var sorted = apps.OrderByDescending(a => a.Verdict).ThenByDescending(a => a.Memory).ToList();
        // Les miettes ne méritent pas une ligne, sauf si elles vont être fermées ou ont été réglées.
        var shown = sorted.Where(a => a.Memory >= App.SmallApp || a.Verdict == Verdict.Close || _app.Settings.Rules.ContainsKey(a.Key)).ToList();
        var hidden = sorted.Count - shown.Count;
        SmallText.Text = Lang.Join(hidden switch { 0 => "", 1 => Lang.T("apps.small.one", Lang.Size(App.SmallApp)), _ => Lang.T("apps.small.other", hidden, Lang.Size(App.SmallApp)) }, Lang.T("apps.untouched"));
        foreach (var gone in _rows.Where(r => shown.All(a => a.Key != r.App.Key)).ToList()) _rows.Remove(gone);
        var reorder = !AppList.IsMouseOver && !AppList.IsKeyboardFocusWithin; // rien ne bouge sous la souris
        for (var i = 0; i < shown.Count; i++)
        {
            var row = _rows.FirstOrDefault(r => r.App.Key == shown[i].Key);
            if (row is null) _rows.Insert(Math.Min(i, _rows.Count), new Row(shown[i], SetRule));
            else { row.Update(shown[i]); var at = _rows.IndexOf(row); if (reorder && at != i) _rows.Move(at, i); }
        }

        var (total, free) = Native.Ram();
        CountTo(free);
        TotalText.Text = "  " + Lang.T("apps.total", Lang.Size(total));
        long Sum(Verdict v) => sorted.Where(a => a.Verdict == v).Sum(a => a.Memory);
        var system = Math.Max(0, total - free - sorted.Sum(a => a.Memory));
        var blocks = new List<Block> { new("*sys", Lang.T("block.system"), system, Paint("Hull")) };
        foreach (var (v, brush) in new[] { (Verdict.Keep, "Kept"), (Verdict.Ask, "Sand"), (Verdict.Close, "Buoy") })
            blocks.AddRange(sorted.Where(a => a.Verdict == v).Select(a => new Block(a.Key, a.Name, a.Memory, Paint(brush))));
        blocks.Add(new("*free", Lang.T("legend.free"), free, Paint("Panel")));
        Hold.Show(blocks);

        Legend.Children.Clear();
        AddLegend("Hull", Lang.T("legend.system"), system); AddLegend("Kept", Lang.T("legend.keep"), Sum(Verdict.Keep)); AddLegend("Sand", Lang.T("legend.ask"), Sum(Verdict.Ask));
        AddLegend("Buoy", Lang.T("legend.close"), Sum(Verdict.Close)); AddLegend("Panel", Lang.T("legend.free"), free);
        if (Simulating) ShowSimulation();
        SimButton.IsEnabled = !_app.Busy;
        ReleaseButton.IsEnabled = !_app.Busy && sorted.Any(a => a.Verdict is Verdict.Ask or Verdict.Close);
    }

    /// Le chiffre défile seulement quand il change vraiment.
    async void CountTo(long free)
    {
        var from = _shownFree; _shownFree = free;
        if (SlashLayer.Motion && from > 0 && Math.Abs(free - from) > 100 << 20)
            for (var i = 1; i < 16 && _shownFree == free; i++) { FreeText.Text = Lang.T("apps.free", Lang.Size((long)(from + (free - from) * (1 - Math.Pow(1 - i / 16.0, 3))))); await Task.Delay(28); }
        if (_shownFree == free) FreeText.Text = Lang.T("apps.free", Lang.Size(free));
    }

    static Brush Paint(string key) => (Brush)Application.Current.Resources[key];

    void AddLegend(string brush, string label, long size)
    {
        if (size <= 0) return;
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 24, 4) };
        p.Children.Add(new Rectangle { Width = 11, Height = 11, RadiusX = 2, RadiusY = 2, Fill = Paint(brush), Stroke = Paint("Hull"), StrokeThickness = brush == "Panel" ? 1 : 0, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(new TextBlock { Text = label + "  ", Foreground = Paint("Soft"), FontSize = 13 });
        p.Children.Add(new TextBlock { Text = Lang.Size(size), FontSize = 13 });
        Legend.Children.Add(p);
    }

    public void SetStatus(string? message = null) => StatusText.Text = message ?? (
        !_app.Settings.AutoMode ? Lang.T("status.paused")
        : _app.Steam.Current != 0 ? Lang.T("status.playing", _app.Steam.GameName!)
        : Lang.T("status.waiting"));

    void SetRule(Row row, Verdict v)
    {
        _app.Settings = Settings.Update(s => s.Rules[row.App.Key] = new SavedRule { Name = row.App.Name, Verdict = v });
        row.App.Verdict = v; row.App.Reason = Lang.T("reason.choice");
        Dispatcher.BeginInvoke(() => Fill(_rows.Select(r => r.App).ToList()));
        LoadSettings();
    }

    public void LoadSettings()
    {
        AutoSwitch.IsChecked = _app.Settings.AutoMode;
        ApplyIcon();
        LightSwitch.IsChecked = _app.Settings.LightenKept;
        LangPick.ItemsSource ??= LangRow.All();
        LangPick.SelectedItem = LangPick.Items.Cast<LangRow>().First(r => r.Code == Lang.Saved());
        BootSwitch.IsChecked = Settings.StartWithWindows;
        RuleList.ItemsSource = _app.Settings.Rules.OrderBy(r => r.Value.Name)
            .Select(r => new RuleRow(r.Key, Lang.Isolate(r.Value.Name), r.Value.Verdict switch { Verdict.Close => Lang.T("verdict.close"), Verdict.Ask => Lang.T("verdict.ask"), _ => Lang.T("verdict.keep") })).ToList();
        NoRules.Visibility = _app.Settings.Rules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void OnTab(object s, RoutedEventArgs e)
    {
        if (SettingsPage is null) return;
        if (TabBoot.IsChecked == true) BootList.ItemsSource = Boot.List(); else BootList.ItemsSource = null;
        foreach (var (tab, page) in new (RadioButton, FrameworkElement)[] { (TabApps, AppsPage), (TabBoot, BootPage), (TabSettings, SettingsPage) })
        {
            var on = tab.IsChecked == true;
            page.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) Rise(page, 0);
            if (on && page == SettingsPage && PicKatana.Source is null)
                foreach (var (pic, name) in new[] { (PicKatana, "Katana"), (PicLift, "Lift"), (PicOrion, "Orion") }) pic.Source = Artwork.Picture(name, 48);
        }
    }

    async void OnRelease(object s, RoutedEventArgs e) => await _app.ReleaseByHand();
    void OnSimulate(object s, RoutedEventArgs e) => Simulate(!Simulating);
    /// La vraie libération se joue sur la liste : on quitte la simulation et on bloque les deux boutons.
    public void PrepareRelease() { Simulate(false); ReleaseButton.IsEnabled = SimButton.IsEnabled = false; }
    void OnAuto(object s, RoutedEventArgs e) { var on = AutoSwitch.IsChecked == true; _app.Settings = Settings.Update(x => x.AutoMode = on); SetStatus(); }
    void OnLight(object s, RoutedEventArgs e) { var on = LightSwitch.IsChecked == true; _app.Settings = Settings.Update(x => x.LightenKept = on); }
    void OnBootToggle(object s, RoutedEventArgs e) { var c = (CheckBox)s; Boot.Set(((BootRow)c.DataContext).Id, c.IsChecked == true); }
    void OnBootSettings(object s, RoutedEventArgs e) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true });
    void OnBoot(object s, RoutedEventArgs e) => Settings.StartWithWindows = BootSwitch.IsChecked == true;
    async void OnForget(object s, RoutedEventArgs e) { var key = (string)((Button)s).Tag; _app.Settings = Settings.Update(x => x.Rules.Remove(key)); LoadSettings(); await RefreshAsync(); }
    void OnMinimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void OnMaximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void OnClose(object s, RoutedEventArgs e) => Close();
}
