using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>Turns a flood-fill area into a transparent PNG object holding that area in the chosen colour.</summary>
public static class FillImage
{
    // Objects must be at least this big, so a tiny fill is padded with transparent pixels.
    private const int MinimumSide = 10;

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
