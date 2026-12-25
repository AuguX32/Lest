using System.Windows;
using System.Windows.Media;

namespace Lest;

/// La vérification : rien n'est coché d'avance, et sans réponse rien ne se ferme.
public partial class PromptWindow : Window
{
    readonly List<Row> _rows;
    readonly TaskCompletionSource<List<AppGroup>> _answer = new();
    public bool Remember { get; private set; }
    public Task<List<AppGroup>> Answer => _answer.Task;

    public PromptWindow(List<AppGroup> apps, string? game)
    {
        InitializeComponent();
        Icon = Artwork.WindowIcon(IconChoice.All[IconChoice.Current()]);
        _rows = apps.Select(a => new Row(a)).ToList();
        List.ItemsSource = _rows;
        TitleText.Text = game is null ? Lang.T("prompt.title") : Lang.T("prompt.title.game", game);
        Title = "Lest - " + Lang.T("prompt.title");
        SubText.Text = Lang.T("prompt.sub");
        Closed += (_, _) => _answer.TrySetResult(new());
        Loaded += (_, _) =>
        {
            if (!SlashLayer.Motion) return;
            BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (240, 1, SlashLayer.Out)));
            Lift.BeginAnimation(TranslateTransform.YProperty, SlashLayer.Keys((0, 24, null), (380, 0, SlashLayer.Out)));
        };
        SizeChanged += (_, _) => { var a = SystemParameters.WorkArea; Left = a.Right - ActualWidth - 20; Top = a.Bottom - ActualHeight - 20; };
    }

    void OnTick(object s, RoutedEventArgs e) => Count();
    void OnAll(object s, RoutedEventArgs e) { foreach (var r in _rows) { r.Selected = AllTick.IsChecked == true; r.Update(r.App); } Count(); }
    void Count()
    {
        var picked = _rows.Where(r => r.Selected).ToList();
        AllTick.IsChecked = picked.Count == _rows.Count;
        CloseButton.IsEnabled = picked.Count > 0;
        CloseText.Text = picked.Count == 0 ? Lang.T("prompt.close") : Lang.T("prompt.close.size", Lang.Size(picked.Sum(r => r.App.Memory)));
    }
    void OnCloseApps(object s, RoutedEventArgs e) => Finish(_rows.Where(r => r.Selected).Select(r => r.App).ToList());
    void OnKeep(object s, RoutedEventArgs e) => Finish(new());
    void Finish(List<AppGroup> picked)
    {
        Remember = RememberTick.IsChecked == true;
        Question.IsHitTestVisible = false;
        CloseText.Text = Lang.T("prompt.closing");
        _answer.TrySetResult(picked);
        if (picked.Count == 0) Close();
    }

    /// Ne tranche que ce qui s'est vraiment fermé, affiche le résultat, puis disparaît.
    public async Task Conclude(List<CloseResult> results, string text, bool celebrate)
    {
        var closed = results.Where(r => r.Outcome == Outcome.Closed).Select(r => r.App).ToHashSet();
        var freed = results.Sum(r => r.Freed);
        await Slash.Cut(_rows.Where(r => closed.Contains(r.App)).Select(r => List.ItemContainerGenerator.ContainerFromItem(r)).OfType<FrameworkElement>().ToList(), .8);
        if (!IsVisible) return;
        ResultSize.Text = freed > 0 ? Lang.T("result.freed", Lang.Size(freed)) : Lang.T("result.nothing");
        ResultText.Text = text;
        Question.Visibility = Visibility.Collapsed; Result.Visibility = Visibility.Visible;
        if (celebrate) { Victory.Visibility = Visibility.Visible; await Victory.PlayOnce("partie"); }
        else await Task.Delay(results.Any(r => r.Outcome != Outcome.Closed) ? 4500 : 2200);
        if (IsVisible) Close();
    }
}
