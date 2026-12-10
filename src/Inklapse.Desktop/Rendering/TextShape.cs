using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>The outline of a text object's letters as a Skia path in page coordinates, laid out exactly as the video export draws them.</summary>
public static class TextShape
{
    /// <summary>
    /// A type-mask cut keeps its text origin and right edge as two points (its own box is the whole page, so it is always valid): this returns
    /// the text object those describe.
    /// </summary>
    public static CanvasObject FromMark(CanvasObject mark)
    {
        if (ErasePath.Parse(mark.ErasePoints) is not { Length: 2 } points) return mark;
        return mark with { X = points[0].X, Y = points[0].Y, Width = points[1].X - points[0].X, Height = points[1].Y - points[0].Y };
    }

    /// <summary>The box of the letters before any rotation. Rotation turns the outline about its centre.</summary>
    public static SKRect LocalBounds(CanvasObject item)
    {
        using var path = Outline(item with { Rotation = 0 });
        return path.Bounds;
    }

    public static SKPath Outline(CanvasObject item)
    {
        var path = Unrotated(item);
        if (item.Rotation != 0)
        {
            var bounds = path.Bounds;
            path.Transform(SKMatrix.CreateRotationDegrees((float)item.Rotation, bounds.MidX, bounds.MidY));
        }
        return path;
    }

    private static SKPath Unrotated(CanvasObject item)
    {
        var path = new SKPath();
        using var typeface = SKTypeface.FromFamilyName(item.FontFamily);
        using var font = new SKFont(typeface, (float)item.FontSize);
        if (item.Vertical)
        {
            foreach (var (glyph, centre, top) in TextLayout.VerticalGlyphs(item.Text, item.X + item.Width, item.Y, item.FontSize))
            {
                var width = font.MeasureText(glyph);
                using var letter = font.GetTextPath(glyph, new SKPoint((float)(centre - width / 2), (float)(top + item.FontSize)));
                path.AddPath(letter);
            }
        }
        else
        {
            foreach (var (line, top) in TextLayout.Lines(item.Text, item.Y, item.FontSize))
            {
                if (line.Length == 0) continue;
                using var letters = font.GetTextPath(line, new SKPoint((float)item.X, (float)(top + item.FontSize)));
                path.AddPath(letters);
            }
        }
        return path;
    }
}
