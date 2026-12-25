using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Lest;

/// Au lancement d'un jeu : montre ce qui vient d'être fermé. Ne prend ni les clics ni le focus.
public partial class ToastWindow : Window
{
    readonly bool _celebrate;
    public ToastWindow(List<CloseResult> closed, bool celebrate)
    {
        _celebrate = celebrate;
        InitializeComponent();
        var a = SystemParameters.WorkArea; Left = a.Right - Width - 20; Top = a.Bottom - Height - 20;
        foreach (var r in closed.OrderByDescending(r => r.Freed).Take(5))
            Icons.Children.Add(new Image { Source = Lest.Icons.For(r.App.Path), Width = 44, Height = 44, Margin = new Thickness(11, 0, 11, 0) });
        SizeText.Text = Lang.T("result.freed", Lang.Size(closed.Sum(r => r.Freed)));
        NamesText.Text = Lang.T("toast.closed", Lang.Names(closed.Select(r => r.App.Name)));
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; Native.SetWindowLongW(h, -20, Native.GetWindowLongW(h, -20) | 0x20 | 0x80 | 0x08000000); };
    }

    public async Task Play()
    {
        Show();
        if (_celebrate) Victory.Visibility = Visibility.Visible;
        if (!SlashLayer.Motion) { Panel.Opacity = 1; Slide.X = 0; Icons.Opacity = 0; Result.Opacity = 1; if (_celebrate) await Victory.PlayOnce("partie"); await Task.Delay(2000); Close(); return; }
        Panel.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (260, 1, SlashLayer.Out)));
        Slide.BeginAnimation(TranslateTransform.XProperty, SlashLayer.Keys((0, 40, null), (380, 0, SlashLayer.Out)));
        await Task.Delay(560);
        await Slash.Cut(Icons.Children.Cast<FrameworkElement>(), .62);
        var rise = new TranslateTransform(); Result.RenderTransform = rise;
        Result.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 0, null), (240, 1, SlashLayer.Out)));
        rise.BeginAnimation(TranslateTransform.YProperty, SlashLayer.Keys((0, 14, null), (320, 0, SlashLayer.Out)));
        if (_celebrate) await Victory.PlayOnce("partie"); else await Task.Delay(2200);
        Panel.BeginAnimation(OpacityProperty, SlashLayer.Keys((0, 1, null), (220, 0, SlashLayer.In)));
        Slide.BeginAnimation(TranslateTransform.XProperty, SlashLayer.Keys((0, 0, null), (240, 30, SlashLayer.In)));
        await Task.Delay(260);
        Close();
    }
}
