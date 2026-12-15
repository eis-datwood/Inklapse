using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>
/// A layer that blends or has a mask is drawn as a picture of its own, so the screen can combine it with what is beneath. Pictures are
/// kept until the layer's content changes (its <c>key</c>) or the size they are needed at does.
/// </summary>
public sealed class LayerRasters
{
    private sealed class Entry
    {
        public WriteableBitmap? Bitmap;
        public int Key;
    }

    private readonly Dictionary<string, Entry> entries = new();

    public WriteableBitmap Get(string id, int key, int width, int height, Func<ProjectLayer> layer, IReadOnlyList<int> frames, bool ignoreMask, double tick = 0)
    {
        if (!entries.TryGetValue(id, out var entry)) entries[id] = entry = new Entry();
        if (entry.Bitmap == null || entry.Bitmap.PixelSize.Width != width || entry.Bitmap.PixelSize.Height != height)
        {
            entry.Bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            entry.Key = key + 1;
        }
        if (entry.Key != key)
        {
            using var buffer = entry.Bitmap.Lock();
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, buffer.Address, buffer.RowBytes);
            VideoExport.DrawLayerOnly(surface.Canvas, layer(), 1280, 720, frames, width / 1280f, ignoreMask, tick);
            surface.Canvas.Flush();
            entry.Key = key;
        }
        return entry.Bitmap;
    }

    /// <summary>True when the layer must be drawn as a picture: it blends with what is beneath it, or one of the shown drawings has a mask.</summary>
    public static bool Needed(ProjectLayer layer, IEnumerable<int> frames) =>
        layer.BlendMode != BlendModes.Normal || (layer.Shared ? new[] { 0 } : frames).Any(frame => layer.Content[frame].Objects.Any(item => item.Kind == ObjectKinds.Mask));
}
