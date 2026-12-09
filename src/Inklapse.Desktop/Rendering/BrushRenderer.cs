using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Inklapse.Desktop.Rendering;

/// <summary>Draws the dabs produced by <see cref="BrushEngine"/> onto an Avalonia drawing context.</summary>
public static class BrushRenderer
{
    private static readonly Dictionary<byte[], WriteableBitmap> maskBitmaps = new(ReferenceEqualityComparer.Instance);

    private static WriteableBitmap MaskBitmap(byte[] mask)
    {
        if (maskBitmaps.TryGetValue(mask, out var cached)) return cached;
        var bitmap = new WriteableBitmap(new PixelSize(TextureMasks.Size, TextureMasks.Size), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var frame = bitmap.Lock())
        {
            var bytes = new byte[TextureMasks.Size * TextureMasks.Size * 4];
            for (var i = 0; i < mask.Length; i++) bytes[i * 4 + 3] = mask[i];
            System.Runtime.InteropServices.Marshal.Copy(bytes, 0, frame.Address, bytes.Length);
        }
        if (maskBitmaps.Count > 64) maskBitmaps.Clear();
        maskBitmaps[mask] = bitmap;
        return bitmap;
    }

    private static readonly Dictionary<(byte, byte, byte, byte, int), IBrush> brushCache = new();
    private static readonly Dictionary<byte, Geometry> shapeCache = new();

    private static Geometry ShapeGeometry(byte shape)
    {
        if (shapeCache.TryGetValue(shape, out var cached)) return cached;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            var points = BrushCatalog.ShapePoints(shape)!;
            path.BeginFigure(new Point(points[0].X, points[0].Y), true);
            for (var i = 1; i < points.Length; i++) path.LineTo(new Point(points[i].X, points[i].Y));
            path.EndFigure(true);
        }
        shapeCache[shape] = geometry;
        return geometry;
    }

    private static IBrush DabBrush(Stamp stamp, double hardness)
    {
        var key = (stamp.R, stamp.G, stamp.B, (byte)Math.Round(255 * stamp.Alpha), (int)Math.Round(hardness * 100));
        if (brushCache.TryGetValue(key, out var cached)) return cached;
        var color = Color.FromArgb(key.Item4, stamp.R, stamp.G, stamp.B);
        IBrush brush = hardness >= 0.99
            ? new SolidColorBrush(color)
            : new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(color, 0),
                    new GradientStop(color, Math.Clamp(hardness, 0, 0.98)),
                    new GradientStop(Color.FromArgb(0, stamp.R, stamp.G, stamp.B), 1)
                }
            };
        if (brushCache.Count > 2000) brushCache.Clear();
        brushCache[key] = brush;
        return brush;
    }

    /// <summary>Draws dabs; <paramref name="origin"/> is where the page starts in the control and <paramref name="scale"/> its uniform scale.</summary>
    public static void Paint(DrawingContext context, IReadOnlyList<Stamp> stamps, InkStyle style, double scale, Point origin, Rect bounds)
    {
        var opacity = BrushEngine.GroupOpacity(style);
        var hardness = style.Hardness;
        var pushed = new List<IDisposable>();
        foreach (var mask in TextureMasks.For(style.Brush))
        {
            var tile = TextureMasks.Size * scale * 1.0;
            pushed.Add(context.PushOpacityMask(new ImageBrush(MaskBitmap(mask))
            {
                TileMode = TileMode.Tile, Stretch = Stretch.Fill,
                DestinationRect = new RelativeRect(origin.X, origin.Y, tile, tile, RelativeUnit.Absolute)
            }, bounds));
        }
        using (context.PushOpacity(opacity))
            foreach (var stamp in stamps)
            {
                var radius = stamp.Diameter / 2 * scale;
                var matrix = Matrix.CreateScale(radius, radius * stamp.Roundness) * Matrix.CreateRotation(stamp.Angle * Math.PI / 180) *
                    Matrix.CreateTranslation(origin.X + stamp.X * scale, origin.Y + stamp.Y * scale);
                using (context.PushTransform(matrix))
                {
                    if (stamp.Shape == 0) context.DrawEllipse(DabBrush(stamp, hardness), null, new Point(0, 0), 1, 1);
                    else context.DrawGeometry(DabBrush(stamp, 1), null, ShapeGeometry(stamp.Shape));
                }
            }
        for (var i = pushed.Count - 1; i >= 0; i--) pushed[i].Dispose();
    }
}
