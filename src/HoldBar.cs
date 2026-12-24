using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lest;

public sealed record Block(string Key, string Label, double Value, Brush Fill);

/// La soute : toute la RAM en une barre, un bloc par appli. Un bloc fermé tombe par-dessus bord.
public sealed class HoldBar : Canvas
{
    readonly Dictionary<string, Border> _blocks = new();
    List<Block> _data = new();

    public HoldBar() { SizeChanged += (_, _) => Arrange(false); }

    public void Show(List<Block> data) { _data = data; Arrange(SystemParameters.ClientAreaAnimation); }

    void Arrange(bool animate)
    {
        var total = _data.Sum(b => b.Value);
        if (ActualWidth <= 0 || total <= 0) return;
        foreach (var key in _blocks.Keys.Except(_data.Select(b => b.Key)).ToList()) { Jettison(_blocks[key], animate); _blocks.Remove(key); }
        double x = 0;
        foreach (var b in _data)
        {
            var w = ActualWidth * b.Value / total;
            var fresh = !_blocks.TryGetValue(b.Key, out var el);
            if (fresh)
            {
                el = new Border { CornerRadius = new CornerRadius(3), Height = 56, Width = 0 };
                SetTop(el, 0); SetLeft(el, x); Children.Add(el); _blocks[b.Key] = el;
            }
            el!.Background = b.Fill;
            el.ToolTip = $"{b.Label} · {Format.Size((long)b.Value)}";
            Move(el, WidthProperty, Math.Max(1, w - 2), animate);
            Move(el, LeftProperty, x, animate && !fresh);
            x += w;
        }
    }

    static void Move(UIElement el, DependencyProperty p, double to, bool animate)
    {
        if (!animate) { el.BeginAnimation(p, null); el.SetValue(p, to); return; }
        el.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    void Jettison(Border el, bool animate)
    {
        if (!animate) { Children.Remove(el); return; }
        var t = new TranslateTransform(); var r = new RotateTransform(0);
        el.RenderTransform = new TransformGroup { Children = { r, t } };
        var fall = new DoubleAnimation(90, TimeSpan.FromMilliseconds(620)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        fall.Completed += (_, _) => Children.Remove(el);
        r.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(9, TimeSpan.FromMilliseconds(620)));
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(620)));
        t.BeginAnimation(TranslateTransform.YProperty, fall);
    }
}
