using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lest;

public static class Artwork
{
    public static BitmapFrame WindowIcon(string choice) { using var s = IconChoice.Open($"icone-{choice}.ico"); return BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }

    public static ImageSource Picture(string choice, int size)
    {
        var frames = WindowIcon(choice).Decoder.Frames;
        return frames.Where(f => f.PixelWidth >= size).MinBy(f => f.PixelWidth) ?? frames.MaxBy(f => f.PixelWidth)!;
    }
}

/// L'animation d'Orion : six images, une seule lecture. Rien n'est décodé avant, rien n'est gardé après.
public sealed class KatanaPlayer : Image
{
    static readonly int[] Durations = { 650, 110, 80, 120, 190, 850 }; // celles du GIF
    int _run;

    public KatanaPlayer() { IsHitTestVisible = false; SizeChanged += (_, _) => Clip = new RectangleGeometry(new Rect(RenderSize), 12, 12); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

    /// À n'appeler que pour un aperçu demandé, ou si `Success.Of` est vrai.
    public async Task PlayOnce(string why)
    {
        var run = ++_run;
#if DEBUG
        TestHooks.Log("animation.txt", why);
#endif
        IList<BitmapFrame> frames;
        using (var s = IconChoice.Open("katana.gif")) frames = new GifBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames;
        for (var i = SlashLayer.Motion ? 0 : frames.Count - 1; i < frames.Count; i++)
        {
            Source = frames[i];
            await Task.Delay(Durations[i]);
            if (run != _run) return; // relancée ou arrêtée entre-temps
        }
    }

    public void Clear() { _run++; Source = null; }
}

public static class Success
{
    /// Vrai seulement si tout ce qui devait se fermer s'est fermé et que de la mémoire a été rendue.
    public static bool Of(IReadOnlyCollection<CloseResult> results) =>
        results.Count > 0 && results.All(r => r.Outcome == Outcome.Closed) && results.Sum(r => r.Freed) > 0;
}
