using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Lest;

/// Le coup de katana. La pointe suit une ligne unique qui traverse toutes les cibles ;
/// un temps d'arrêt, puis les moitiés glissent le long de la coupe et tombent.
public sealed class SlashLayer : Canvas
{
    const int Sweep = 230, Hold = 110, Fall = 520;
    static readonly Brush Steel = Gradient("#FFFFFF", "#B9C9CC"), Cream = Solid("#F1EFE4"), Buoy = Solid("#FF7B42"), Dark = Solid("#0B1C21"), Gold = Solid("#EBCB8B");

    public static bool Motion => SystemParameters.ClientAreaAnimation;
    public SlashLayer() { IsHitTestVisible = false; ClipToBounds = true; }

    /// Tranche les éléments et les laisse invisibles : à l'appelant de les retirer.
    public async Task Cut(IEnumerable<FrameworkElement> elements, double bladeScale = 1)
    {
        var view = new Rect(0, 0, ActualWidth, ActualHeight);
        var targets = new List<(FrameworkElement el, Rect box)>();
        foreach (var el in elements)
        {
            if (!el.IsVisible || el.ActualWidth < 1 || el.ActualHeight < 1) continue;
            var box = el.TransformToVisual(this).TransformBounds(new Rect(el.RenderSize));
            if (view.Contains(new Point(box.X + box.Width / 2, box.Y + box.Height / 2))) targets.Add((el, box));
        }
        if (targets.Count == 0) return;
        if (!Motion) { foreach (var (el, _) in targets) el.Opacity = 0; return; }

        var all = targets.Select(t => t.box).Aggregate(Rect.Union);
        var centre = new Point(all.X + all.Width / 2, all.Y + all.Height / 2);
        var tilt = Math.Clamp(Math.Atan2(all.Height, all.Width) * 180 / Math.PI, 18, 52);
        var a = (180 - tilt) * Math.PI / 180;
        var dir = new Vector(Math.Cos(a), Math.Sin(a)); // de haut-droite vers bas-gauche
        var reach = Math.Min(all.Width / 2 / Math.Abs(dir.X), all.Height / 2 / Math.Abs(dir.Y)) + 70 * bladeScale;
        Point from = centre - dir * reach, to = centre + dir * reach;

        Blade(from, to, dir, bladeScale);
        Trail(from, to, bladeScale);
        await Task.Delay(120 + Sweep + Hold);

        Sparks(centre, dir, reach, bladeScale);
        var photo = Photo(targets, all); // une seule image pour toutes les moitiés, prise avant de rien cacher
        var i = 0;
        foreach (var (el, box) in targets) Split(el, box, photo, all, centre, dir, 28 * Math.Min(i++, 6));
        await Task.Delay(Fall + 28 * Math.Min(targets.Count, 6));
        Children.Clear();
    }

    void Blade(Point from, Point to, Vector dir, double k)
    {
        // Dessiné pointe à l'origine, manche vers la droite : c'est la pointe qui suit la ligne.
        var sword = new Canvas();
        void Add(string data, Brush fill, Brush? stroke = null, double w = 0) => sword.Children.Add(new Path { Data = Geometry.Parse(data), Fill = fill, Stroke = stroke, StrokeThickness = w });
        Add("M0,0 C70,13 170,20 262,17 L262,27 C168,30 66,24 9,9 Z", Steel);
        Add("M9,9 C66,24 168,30 262,27 L262,24 C200,27 190,22 170,24.5 C150,27 140,20 118,21.5 C96,23 80,15 9,9 Z", Cream);
        Add("M262,17 L272,16.5 L272,27.5 L262,27 Z", Gold);
        Add("M272,8 L278,8 L278,36 L272,36 Z", Gold);
        Add("M278,16 C310,15 335,13 362,9 L364,20 C338,25 310,28 278,28 Z", Dark, Cream, 1);
        foreach (var x in new[] { 286, 301, 316, 331, 346 }) { var y = 22 - (x - 278) * 0.08; Add(FormattableString.Invariant($"M{x},{y - 5} L{x + 5},{y} L{x},{y + 5} L{x - 5},{y} Z"), Buoy); }

        var back = Math.Atan2(-dir.Y, -dir.X) * 180 / Math.PI; // le manche reste derrière la pointe
        var rot = new RotateTransform(back - 58); var move = new TranslateTransform(from.X, from.Y);
        sword.RenderTransform = new TransformGroup { Children = { new ScaleTransform(k, k), rot, move } };
        Children.Add(sword);

        var ready = from - dir * 34 * k; // élan : recule avant de frapper
        move.BeginAnimation(TranslateTransform.XProperty, Keys((0, from.X, null), (120, ready.X, Out), (120 + Sweep, to.X, InOut), (560, to.X + dir.X * 26, Out)));
        move.BeginAnimation(TranslateTransform.YProperty, Keys((0, from.Y, null), (120, ready.Y, Out), (120 + Sweep, to.Y, InOut), (560, to.Y + dir.Y * 26, Out)));
        rot.BeginAnimation(RotateTransform.AngleProperty, Keys((0, back - 58, null), (120, back - 68, Out), (120 + Sweep, back + 24, InOut), (560, back + 34, Out)));
        sword.BeginAnimation(OpacityProperty, Keys((0, 0, null), (90, 1, Out), (400, 1, null), (580, 0, In)));
    }

    void Trail(Point from, Point to, double k)
    {
        var len = (to - from).Length; var angle = Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI;
        void Line(double half, Brush fill, double opacity, int fade)
        {
            var grow = new ScaleTransform(0, 1);
            var p = new Path
            {
                Data = Geometry.Parse(FormattableString.Invariant($"M0,0 Q{len * .62},{-half} {len},0 Q{len * .62},{half} 0,0 Z")), Fill = fill, Opacity = opacity,
                RenderTransform = new TransformGroup { Children = { grow, new RotateTransform(angle), new TranslateTransform(from.X, from.Y) } }
            };
            Children.Add(p);
            grow.BeginAnimation(ScaleTransform.ScaleXProperty, Keys((0, 0, null), (120, 0, null), (120 + Sweep, 1, InOut)));
            grow.BeginAnimation(ScaleTransform.ScaleYProperty, Keys((0, 1, null), (120 + Sweep, 1, null), (120 + Sweep + fade, 0, Out)));
        }
        Line(13 * k, Buoy, .55, 260);
        Line(5 * k, Brushes.White, 1, 340);
    }

    void Split(FrameworkElement el, Rect box, ImageSource photo, Rect all, Point centre, Vector dir, int delay)
    {
        el.Opacity = 0;

        var c = new Point(centre.X - all.X, centre.Y - all.Y);
        var own = new RectangleGeometry(new Rect(box.X - all.X, box.Y - all.Y, box.Width, box.Height));
        var normal = new Vector(-dir.Y, dir.X); if (normal.Y < 0) normal = -normal; // vers le bas
        foreach (var lower in new[] { false, true })
        {
            var n = lower ? normal : -normal; const double far = 4000;
            var half = new PathGeometry(new[] { new PathFigure(c - dir * far, new PathSegment[] { new PolyLineSegment(new[] { c + dir * far, c + dir * far + n * far, c - dir * far + n * far }, true) }, true) });
            var clip = Geometry.Combine(own, half, GeometryCombineMode.Intersect, null);
            if (clip.IsEmpty()) continue;
            var pivot = new Point(own.Rect.X + box.Width / 2, own.Rect.Y + box.Height / 2);
            var spin = new RotateTransform(0, pivot.X, pivot.Y); var shift = new TranslateTransform();
            var img = new Image { Source = photo, Width = all.Width, Height = all.Height, Stretch = Stretch.Fill, Clip = clip, RenderTransform = new TransformGroup { Children = { spin, shift } } };
            SetLeft(img, all.X); SetTop(img, all.Y); Children.Insert(0, img);
            // Glisse d'abord sur la coupe, puis le poids l'emporte.
            var slide = dir * (lower ? 16 : -12);
            shift.BeginAnimation(TranslateTransform.XProperty, Keys((delay, 0, null), (delay + 170, slide.X, Out), (delay + Fall, slide.X * 2.4, In)));
            shift.BeginAnimation(TranslateTransform.YProperty, Keys((delay, 0, null), (delay + 170, slide.Y + (lower ? 3 : -2), Out), (delay + Fall, slide.Y + (lower ? 74 : 40), In)));
            spin.BeginAnimation(RotateTransform.AngleProperty, Keys((delay, 0, null), (delay + 170, lower ? -.6 : .4, Out), (delay + Fall, lower ? -5 : 3, In)));
            img.BeginAnimation(OpacityProperty, Keys((delay, 1, null), (delay + 220, 1, null), (delay + Fall, 0, In)));
        }
    }

    ImageSource Photo(List<(FrameworkElement el, Rect box)> targets, Rect all)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(all.Width * dpi.DpiScaleX), (int)Math.Ceiling(all.Height * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            foreach (var (el, box) in targets)
            {
                if (Lang.Rtl) dc.PushTransform(new ScaleTransform(-1, 1, box.X - all.X + box.Width / 2, 0)); // le miroir vient d'un parent, le pinceau ne le voit pas
                dc.DrawRectangle(new VisualBrush(el) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect((Point)VisualTreeHelper.GetOffset(el), el.RenderSize), Stretch = Stretch.Fill }, null, new Rect(box.X - all.X, box.Y - all.Y, box.Width, box.Height));
                if (Lang.Rtl) dc.Pop();
            }
        bmp.Render(dv); bmp.Freeze();
        return bmp;
    }

    void Sparks(Point centre, Vector dir, double reach, double k)
    {
        var rnd = new Random();
        for (var i = 0; i < 12; i++)
        {
            var at = centre + dir * ((rnd.NextDouble() * 2 - 1) * reach * .8);
            var angle = rnd.NextDouble() * 360; var d = (18 + rnd.NextDouble() * 38) * k;
            var move = new TranslateTransform(at.X, at.Y);
            var s = new Rectangle { Width = (5 + rnd.NextDouble() * 8) * k, Height = 1.8 * k, RadiusX = 1, RadiusY = 1, Fill = i % 3 == 0 ? Cream : Buoy, RenderTransform = new TransformGroup { Children = { new RotateTransform(angle), move } } };
            Children.Add(s);
            var rad = angle * Math.PI / 180;
            move.BeginAnimation(TranslateTransform.XProperty, Keys((0, at.X, null), (420, at.X + Math.Cos(rad) * d, Out)));
            move.BeginAnimation(TranslateTransform.YProperty, Keys((0, at.Y, null), (420, at.Y + Math.Sin(rad) * d + 14 * k, Out)));
            s.BeginAnimation(OpacityProperty, Keys((0, 1, null), (420, 0, In)));
        }
    }

    // Personnalité unique : départs vifs, arrivées nettes, aucun rebond (de l'acier, pas du caoutchouc).
    public static readonly KeySpline Out = Curve(.05, .7, .1, 1), In = Curve(.5, 0, .9, .5), InOut = Curve(.7, 0, .15, 1);

    public static DoubleAnimationUsingKeyFrames Keys(params (int ms, double value, KeySpline? ease)[] keys)
    {
        var anim = new DoubleAnimationUsingKeyFrames();
        foreach (var (ms, value, ease) in keys)
        {
            var t = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms));
            anim.KeyFrames.Add(ease is null ? new LinearDoubleKeyFrame(value, t) : new SplineDoubleKeyFrame(value, t, ease));
        }
        return anim;
    }

    static KeySpline Curve(double a, double b, double c, double d) { var k = new KeySpline(a, b, c, d); k.Freeze(); return k; }
    static Brush Solid(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static Brush Gradient(string a, string b) { var g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); g.Freeze(); return g; }
}
