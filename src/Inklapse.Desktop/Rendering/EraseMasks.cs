using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>
/// Draws a layer's strokes with its eraser marks applied. A mark only hides strokes that existed when it was made,
/// so strokes drawn afterwards appear on top of an erased area. Masks are cached bitmaps that are updated in place
/// while an eraser drag is in progress.
/// </summary>
public static class EraseMasks
{
    private const int PageWidth = 1280;
    private const int PageHeight = 720;
    private const int MaxCached = 32;

    private sealed class Entry(WriteableBitmap bitmap)
    {
        public WriteableBitmap Bitmap { get; } = bitmap;
        public string Version { get; set; } = "";
    }

    private static readonly Dictionary<string, Entry> cache = new();

    /// <summary>
    /// Calls <paramref name="drawStrokes"/> for consecutive ranges of strokes (start inclusive, end exclusive), each inside
    /// the mask of the eraser marks that apply to it. Without marks it is a single plain call.
    /// </summary>
    public static void DrawLayer(DrawingContext context, IEnumerable<CanvasObject> items, int strokeCount, Rect page, int maskWidth, Action<int, int> drawStrokes)
    {
        var erases = items.Where(item => item.Kind == ObjectKinds.Erase).ToList();
        var boundaries = erases.Select(e => ErasePath.StrokesAffected(e.EraseAfterStrokes, strokeCount)).Where(n => n > 0).Distinct().Order().ToList();
        var start = 0;
        foreach (var end in boundaries)
        {
            var applying = erases.Where(e => ErasePath.StrokesAffected(e.EraseAfterStrokes, strokeCount) >= end).ToList();
            using (context.PushOpacityMask(new ImageBrush(MaskFor(applying, maskWidth)) { Stretch = Stretch.Fill }, page))
                drawStrokes(start, end);
            start = end;
        }
        drawStrokes(start, strokeCount);
    }

    /// <summary>
    /// Fades everything drawn until the result is disposed as one piece, which is how a layer's opacity works (overlapping strokes in a
    /// half-transparent layer do not show through each other). Opaque layers cost nothing.
    /// </summary>
    public static IDisposable FadeGroup(DrawingContext context, double opacity, Rect bounds) =>
        opacity >= 0.999 ? NoFade.Instance : context.PushOpacityMask(new SolidColorBrush(Colors.White, opacity), bounds);

    private sealed class NoFade : IDisposable
    {
        public static readonly NoFade Instance = new();
        public void Dispose() { }
    }

    private static WriteableBitmap MaskFor(List<CanvasObject> erases, int width)
    {
        var key = width + "|" + string.Join(',', erases.Select(e => e.Id.ToString("N")));
        var version = string.Join(',', erases.Select(e => $"{e.ErasePoints?.Length}:{e.EraseRadius}:{e.EraseHardness}"));
        if (!cache.TryGetValue(key, out var entry))
        {
            if (cache.Count >= MaxCached) cache.Clear();
            var height = width * PageHeight / PageWidth;
            entry = new Entry(new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul));
            cache[key] = entry;
        }
        if (entry.Version != version)
        {
            Paint(entry.Bitmap, erases);
            entry.Version = version;
        }
        return entry.Bitmap;
    }

    /// <summary>Fills the bitmap opaque white, then cuts each eraser mark out of it, drawing straight into the bitmap's memory.</summary>
    private static void Paint(WriteableBitmap bitmap, List<CanvasObject> erases)
    {
        using var buffer = bitmap.Lock();
        var info = new SKImageInfo(bitmap.PixelSize.Width, bitmap.PixelSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info, buffer.Address, buffer.RowBytes);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale((float)bitmap.PixelSize.Width / PageWidth);
        foreach (var erase in erases) EraseRenderer.Apply(canvas, erase);
        canvas.Flush();
    }
}
