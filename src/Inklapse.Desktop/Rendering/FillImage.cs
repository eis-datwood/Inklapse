using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>Turns a flood-fill area into a transparent PNG object holding that area in the chosen colour.</summary>
public static class FillImage
{
    // Objects must be at least this big, so a tiny fill is padded with transparent pixels.
    private const int MinimumSide = 10;

    /// <summary>The inside of a closed outline in one colour as a transparent PNG object, just big enough to hold it.</summary>
    public static CanvasObject? FromOutline(IReadOnlyList<(double X, double Y)> outline, string color, double opacity, int pageWidth, int pageHeight)
    {
        if (outline.Count < 3) return null;
        var left = (int)Math.Floor(outline.Min(p => p.X));
        var top = (int)Math.Floor(outline.Min(p => p.Y));
        var width = Math.Max(MinimumSide, (int)Math.Ceiling(outline.Max(p => p.X)) - left + 1);
        var height = Math.Max(MinimumSide, (int)Math.Ceiling(outline.Max(p => p.Y)) - top + 1);
        left = Math.Clamp(left, 0, pageWidth - width);
        top = Math.Clamp(top, 0, pageHeight - height);

        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var path = new SKPath();
            path.MoveTo((float)(outline[0].X - left), (float)(outline[0].Y - top));
            for (var i = 1; i < outline.Count; i++) path.LineTo((float)(outline[i].X - left), (float)(outline[i].Y - top));
            path.Close();
            using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = SKColor.Parse(color).WithAlpha((byte)Math.Round(255 * opacity)) };
            canvas.DrawPath(path, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new CanvasObject(Guid.NewGuid(), ObjectKinds.Image, left, top, width, height, PngBase64: Convert.ToBase64String(data.ToArray()));
    }

    public static CanvasObject Create(FillRegion region, InkStyle style, int pageWidth, int pageHeight)
    {
        var width = Math.Max(MinimumSide, region.Width);
        var height = Math.Max(MinimumSide, region.Height);
        var x = Math.Min(region.X, pageWidth - width);
        var y = Math.Min(region.Y, pageHeight - height);
        var color = SKColor.Parse(style.Color).WithAlpha((byte)Math.Round(255 * style.Opacity));

        var pixels = new SKColor[width * height];
        for (var row = 0; row < region.Height; row++)
            for (var column = 0; column < region.Width; column++)
                if (region.Mask[row * region.Width + column])
                    pixels[(region.Y - y + row) * width + (region.X - x + column)] = color;

        using var bitmap = new SKBitmap(width, height) { Pixels = pixels };
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new CanvasObject(Guid.NewGuid(), ObjectKinds.Fill, x, y, width, height, PngBase64: Convert.ToBase64String(data.ToArray()));
    }
}
