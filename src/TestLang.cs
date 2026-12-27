#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lest;

/// Contrôles de langue dans la vraie interface. Absent de la version finale ; n'appelle jamais Closer.
static partial class TestHooks
{
    static void Lang31(string line) => Log("langues.txt", line);
    static void Expect(string what, object got, object want) => Lang31($"{(Equals(got, want) ? "OK   " : "ECHEC")} {what} : {got}{(Equals(got, want) ? "" : $" (attendu {want})")}");
    static MainWindow Current => Application.Current.Windows.OfType<MainWindow>().Last();

    static async Task Languages(App app)
    {
        // 1. Langue de Windows -> langue de Lest
        foreach (var (tag, want) in new[] { ("fr-CA", "fr"), ("en-GB", "en"), ("de-AT", "de"), ("pt", "pt-BR"), ("pt-BR", "pt-BR"), ("pt-PT", "pt-PT"), ("pt-AO", "pt-PT"), ("zh-CN", "zh-Hans"), ("zh-Hans-HK", "zh-Hans"), ("zh-SG", "zh-Hans"), ("zh-TW", "zh-Hant"), ("zh-HK", "zh-Hant"),
            ("zh-Hant-MO", "zh-Hant"), ("nn-NO", "nb"), ("no", "nb"), ("iw", "he"), ("in-ID", "id"), ("ar-MA", "ar"), ("es-419", "es"), ("JA-jp", "ja"), ("is-IS", "-"), ("sw", "-"), ("", "-") }) Expect("Windows " + (tag == "" ? "(vide)" : tag), Lang.Match(tag) ?? "-", want);
        string Start(string? saved, string win) { Settings.Update(s => s.Langue = saved ?? ""); Environment.SetEnvironmentVariable("LEST_WINLANG", win); Lang.Reset(); return Lang.Code; }
        Expect("1er choix Windows non fourni, 2e fourni", Start(null, "is-IS,sv-SE"), "sv"); Expect("aucune langue Windows fournie", Start(null, "is-IS,sw-KE"), "en"); Expect("Windows ne répond rien", Start(null, ","), "en");
        Expect("choix explicite plus fort que Windows", Start("ja", "de-DE"), "ja"); Expect("choix inconnu dans le fichier", Start("xx", "it-IT"), "it");

        // 2. Repli sur l'anglais
        Start("ko", ""); _ = Lang.T("tab.apps"); Lang._texts!.Remove("tab.boot"); Expect("texte manquant", Lang.T("tab.boot"), "Startup");
        Lang._texts["status.playing"] = "cassé {7}"; Expect("texte mal formé", Lang.T("status.playing", "Hades II"), "Hades II is running."); Expect("clé inconnue", Lang.T("rien.du.tout"), "rien.du.tout");
        Expect("fichier de langue absent", Lang.Read("zz").Count, 0);

        // 3. Formats locaux
        foreach (var (c, want) in new[] { ("fr", "12,3 Go"), ("en", "12.3 GB"), ("de", "12,3 GB"), ("ru", "12,3 ГБ"), ("ja", "12.3 GB"), ("ar", "12.3 غيغابايت"), ("fa", "12.3 گیگابایت"), ("fi", "12,3 Gt") }) { Start(c, ""); Expect("taille " + c, Lang.Size((long)(12.3 * (1L << 30))).Trim('\u200f', '\u200e'), want); }

        // Ordre réellement affiché, mesuré sur le texte dessiné : le premier caractère doit être à gauche du dernier.
        foreach (var c in new[] { "he", "ar", "fa" }) foreach (var raw in new[] { ".NET Host", "Notepad++", "2.5 GB" })
        {
            Start(c, ""); var shown = Lang.Isolate(raw); var tb = new TextBlock { Text = shown, FlowDirection = FlowDirection.RightToLeft, FontSize = 20 }; tb.Measure(new Size(900, 90)); tb.Arrange(new Rect(0, 0, 900, 90));
            double X(int i) => -tb.ContentStart.GetPositionAtOffset(1 + shown.IndexOf(raw) + i)!.GetCharacterRect(System.Windows.Documents.LogicalDirection.Forward).X; // repère en miroir
            Expect($"ordre affiché {c} « {raw} »", X(0) < X(1) && X(1) < X(raw.Length - 1), true);
        }

        // 4. Le sélecteur : enregistre, garde les règles, remplace la fenêtre, prévient le veilleur
        Start("en", "fr-FR"); Settings.Update(s => { s.Rules["c:\\demo\\app.exe"] = new SavedRule { Name = "Démo & Cie", Verdict = Verdict.Close }; s.AutoMode = false; s.Icone = "Lift"; });
        app.ChangeLanguage("en"); await Task.Delay(700);
        foreach (var c in new[] { "ar", "de", "" })
        {
            var before = Current; before.LangPick.SelectedItem = before.LangPick.Items.Cast<LangRow>().First(r => r.Code == c); before.LangPick.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
            before.LangPick.IsDropDownOpen = true; await Task.Delay(250); before.LangPick.IsDropDownOpen = false; await Task.Delay(900);
            var s = Settings.Load(); var rule = s.Rules["c:\\demo\\app.exe"];
            Expect($"sélecteur « {c} »", $"{s.Langue}|{Lang.Code}|{Current.TabSettings.Content}|{Current.Root.FlowDirection}|{(before != Current && Application.Current.Windows.OfType<MainWindow>().Count() == 1)}",
                $"{c}|{(c == "" ? "fr" : c)}|{Lang.Read(c == "" ? "fr" : c)["tab.settings"]}|{(c == "ar" ? "RightToLeft" : "LeftToRight")}|True");
            Expect("  règle et réglages intacts", $"{rule.Name}|{rule.Verdict}|{s.AutoMode}|{s.Icone}", "Démo & Cie|Close|False|Lift");
        }
        Settings.Update(s => { s.Rules.Clear(); s.AutoMode = true; s.Icone = "Katana"; });
    }

    /// Chaque fenêtre dans chaque langue : aucun texte coupé, chaque caractère a sa police, sens de lecture, noms d'accessibilité.
    static async Task Layout(App app, string dir)
    {
        Scanner.TestScope = null; // lecture seule, pour remplir la liste
        var shots = Env("LEST_SHOTLANGS")!.Split(','); int problems = 0;
        var w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var demo = new[] { w + @"\explorer.exe", w + @"\regedit.exe", w + @"\notepad.exe", w + @"\System32\mspaint.exe", w + @"\System32\cmd.exe" }.Where(File.Exists).ToArray();
        // Témoin : le détecteur doit voir un texte volontairement coupé.
        var trap = new Border { Width = 40, Height = 20, Child = new TextBlock { Text = "Texte volontairement coupé" } }; var tw = new Window { Content = trap, ShowInTaskbar = false, ShowActivated = false }; tw.Show(); await Task.Delay(60);
        var seen = 0; Clipped(trap, "témoin", _ => seen++); tw.Close(); Lang31(seen > 0 ? "OK    témoin : un texte coupé est bien détecté" : "ECHEC témoin : détecteur aveugle");
        var only = Env("LEST_ONLY")?.Split(',') ?? Lang.Codes;
        foreach (var c in only)
        {
            void Bad(string m) { problems++; Lang31($"ECHEC {c} {m}"); }
            app.ChangeLanguage(c); await Task.Delay(120);
            var fonts = (LangLook.Body, LangLook.Sign);
            foreach (var chain in new[] { fonts.Item1, fonts.Item2 })
            {
                var faces = chain.Split(", ").Select(f => new Typeface(f)).Select(t => t.TryGetGlyphTypeface(out var g) ? g : null).ToList();
                if (faces.Any(f => f is null)) Bad("police absente : " + chain);
                var missing = Lang.Read(c).Values.SelectMany(v => v).Distinct().Where(ch => ch is not ('\u200f' or '\u200c') && !faces.Any(f => f != null && f.CharacterToGlyphMap.ContainsKey(ch))).ToArray();
                if (missing.Length > 0) Bad($"sans police dans « {chain} » : {string.Join(" ", missing.Select(ch => $"{ch} U+{(int)ch:X4}"))}");
            }
            var m = Current; var shot = shots.Contains(c);
            foreach (var width in new[] { 780.0, 940.0 })
            {
                m.Width = width; m.UpdateLayout();
                m.TabApps.IsChecked = true; m.SetStatus(); await m.RefreshAsync(); await Task.Delay(width > 900 ? 500 : 60); m.UpdateLayout(); Clipped(m.Root, $"applis {width}", Bad); if (shot && width > 900) Shot(m, dir, $"{c}-applis.png");
                m.Simulate(true); await Task.Delay(width > 900 ? 400 : 60); m.UpdateLayout(); Clipped(m.Root, $"simulation {width}", Bad); if (shot && width > 900) Shot(m, dir, $"{c}-simulation.png"); m.Simulate(false);
                m.TabBoot.IsChecked = true; await Task.Delay(30); m.UpdateLayout(); Clipped(m.Root, $"démarrage {width}", Bad); if (shot && width > 900) { await Task.Delay(350); Shot(m, dir, $"{c}-demarrage.png"); }
                m.TabSettings.IsChecked = true; await Task.Delay(30); m.UpdateLayout(); Clipped(m.Root, $"réglages {width}", Bad); if (shot && width > 900) { await Task.Delay(350); Shot(m, dir, $"{c}-reglages.png"); }
            }
            foreach (var box in Tree(m.Root).OfType<Control>().Where(x => x.Focusable && x.IsVisible && x is CheckBox or RadioButton or Button or ComboBox))
            {
                var name = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(box)?.GetName();
                if (string.IsNullOrWhiteSpace(name)) Bad("sans nom d'accessibilité : " + box.GetType().Name + " " + box.Name);
            }
            if (m.Root.FlowDirection != (Lang.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight)) Bad("sens de lecture");
            var p = new PromptWindow(Fake(Verdict.Ask, demo), "Hades II") { Opacity = 1 }; p.Show();
            foreach (var g in p.List.Items.Cast<Row>()) g.App.Reason = Lang.T("reason.unsure");
            foreach (Row r in p.List.Items) { r.Selected = r.Name != p.List.Items.Cast<Row>().First().Name; r.Update(r.App); }
            p.CloseText.Text = Lang.T("prompt.close.size", Lang.Size(1023L << 20)); p.CloseButton.IsEnabled = true;
            await Task.Delay(shot ? 500 : 60); p.UpdateLayout(); Clipped((FrameworkElement)p.Content, "question", Bad); if (shot) Shot(p, dir, $"{c}-question.png");
            p.Question.Visibility = Visibility.Collapsed; p.Result.Visibility = Visibility.Visible; p.Victory.Visibility = Visibility.Visible;
            p.ResultSize.Text = Lang.T("result.freed", Lang.Size(1023L << 20)); p.ResultText.Text = App.Describe(Fake(Verdict.Ask, demo).Select((a, i) => new CloseResult(a, i == 3 ? Outcome.WaitingForUser : i == 4 ? Outcome.Refused : Outcome.Closed, 300L << 20)).ToList());
            await Task.Delay(40); p.UpdateLayout(); Clipped((FrameworkElement)p.Content, "résultat", Bad); if (shot) Shot(p, dir, $"{c}-resultat.png");
            p.Close();
            var t = new ToastWindow(Fake(Verdict.Close, demo).Select(a => new CloseResult(a, Outcome.Closed, a.Memory)).ToList(), true); t.Show(); t.Panel.Opacity = 1; t.Slide.X = 0; t.Icons.Visibility = Visibility.Collapsed; t.Result.Opacity = 1; t.Victory.Visibility = Visibility.Visible;
            await Task.Delay(40); t.UpdateLayout(); Clipped((FrameworkElement)t.Content, "notification", Bad); if (shot) Shot(t, dir, $"{c}-notification.png");
            t.Close();
            if (Lang.Rtl && shot)
            {
                m.TabApps.IsChecked = true; await m.RefreshAsync(); await Task.Delay(500);
                await Film(m, dir, $"{c}-coupe.png", m.CutRows(m.AppList.Items.Cast<Row>().Take(4).Select(r => r.App.Key).ToHashSet()), 200, 420, 600);
            }
        }
        Lang31($"{only.Length} langues affichées, {problems} problème(s)");
    }

    static IEnumerable<DependencyObject> Tree(DependencyObject o)
    {
        yield return o;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in Tree(VisualTreeHelper.GetChild(o, i))) yield return x;
    }

    static void Clipped(FrameworkElement root, string where, Action<string> bad)
    {
        foreach (var e in Tree(root).OfType<TextBlock>().Where(e => e.IsVisible && e.ActualWidth > 0))
        {
            var text = string.IsNullOrEmpty(e.Text) ? new System.Windows.Documents.TextRange(e.ContentStart, e.ContentEnd).Text : e.Text;
            if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(e) is { } g && !g.Bounds.Contains(new Rect(1, 1, Math.Max(0, e.ActualWidth - 2), Math.Max(0, e.ActualHeight - 2)))) bad($"{where} : coupé « {text} »");
            // Un parent trop étroit peut aussi rogner sans que le texte le sache.
            var r = e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize));
            if (r.Left < -1 || r.Right > root.ActualWidth + 1) bad($"{where} : hors fenêtre « {text} »");
            if (e.TextWrapping == TextWrapping.NoWrap && Row(e) is { } reason && reason == text)
            {
                var need = new FormattedText(text, Lang.Culture, e.FlowDirection, new Typeface(e.FontFamily, e.FontStyle, e.FontWeight, e.FontStretch), e.FontSize, Brushes.Black, 1).Width;
                if (need > e.ActualWidth + 1) bad($"{where} : raison abrégée « {text} » ({need:0} > {e.ActualWidth:0})");
            }
        }
        foreach (var v in Tree(root).OfType<Viewbox>().Where(v => v.IsVisible && v.Child is FrameworkElement)) { var k = v.ActualWidth / Math.Max(1, ((FrameworkElement)v.Child).ActualWidth); if (k is > 0 and < .6) bad($"{where} : texte réduit à {k:P0}"); }
        static string? Row(TextBlock e) => (e.DataContext as Row)?.Reason;
    }
}
#endif
