using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>
/// Paints one eraser drag onto a Skia canvas in page coordinates, removing whatever the canvas already holds there
/// (destination-out). Used for the on-screen mask and for exported video, so both erase identically.
/// </summary>
public static class EraseRenderer
{
    // A hardness at or above this is drawn as a plain, crisp circle sweep.
    private const double CrispHardness = 0.995;

    /// <summary>Removes what the canvas holds under the mark. With <paramref name="reveal"/> it instead paints opaque white (used to bring a layer mask back).</summary>
    public static void Apply(SKCanvas canvas, CanvasObject erase, bool reveal = false)
    {
        if (ErasePath.Parse(erase.ErasePoints) is not { } points) return;
        if (erase.EraseShape == ObjectKinds.RegionText)
        {
            using var letters = TextShape.Outline(TextShape.FromMark(erase));
            using var paint = new SKPaint { IsAntialias = true, Color = reveal ? SKColors.White : SKColors.Black, BlendMode = reveal ? SKBlendMode.SrcOver : SKBlendMode.DstOut };
            canvas.DrawPath(letters, paint);
            return;
        }
        if (ObjectKinds.IsRegionShape(erase.EraseShape) && points.Length == 2) { Region(canvas, points[0], points[1], erase.EraseShape == ObjectKinds.RegionEllipse, reveal); return; }
        if (erase.EraseHardness >= CrispHardness) Crisp(canvas, points, (float)erase.EraseRadius, reveal);
        else Feathered(canvas, points, (float)erase.EraseRadius, (float)erase.EraseHardness, reveal);
    }

    /// <summary>A Marquee cut: clears the rectangle or ellipse between two corners.</summary>
    private static void Region(SKCanvas canvas, (double X, double Y) a, (double X, double Y) b, bool ellipse, bool reveal)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = reveal ? SKColors.White : SKColors.Black, BlendMode = reveal ? SKBlendMode.SrcOver : SKBlendMode.DstOut };
        var rect = new SKRect((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y), (float)Math.Max(a.X, b.X), (float)Math.Max(a.Y, b.Y));
        if (ellipse) canvas.DrawOval(rect, paint); else canvas.DrawRect(rect, paint);
    }

    /// <summary>A hard edge: a round-capped line as wide as the eraser. The edge follows the eraser circle exactly.</summary>
    private static void Crisp(SKCanvas canvas, (double X, double Y)[] points, float radius, bool reveal)
    {
        using var paint = new SKPaint { IsAntialias = true, Color = reveal ? SKColors.White : SKColors.Black, BlendMode = reveal ? SKBlendMode.SrcOver : SKBlendMode.DstOut };
        if (points.Length == 1)
        {
            canvas.DrawCircle((float)points[0].X, (float)points[0].Y, radius, paint);
            return;
        }
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = radius * 2;
        paint.StrokeCap = SKStrokeCap.Round;
        paint.StrokeJoin = SKStrokeJoin.Round;
        using var path = new SKPath();
        path.MoveTo((float)points[0].X, (float)points[0].Y);
        for (var i = 1; i < points.Length; i++) path.LineTo((float)points[i].X, (float)points[i].Y);
        canvas.DrawPath(path, paint);
    }

    /// <summary>A soft edge: overlapping round dabs that are fully erasing inside <c>hardness × radius</c> and fade out to the rim.</summary>
    private static void Feathered(SKCanvas canvas, (double X, double Y)[] points, float radius, float hardness, bool reveal)
    {
        var spacing = Math.Max(1f, radius * 0.15f);
        var ink = reveal ? SKColors.White : SKColors.Black;
        var colors = new[] { ink, ink, ink.WithAlpha(0) };
        var stops = new[] { 0f, Math.Clamp(hardness, 0f, 0.99f), 1f };
        var previous = new SKPoint((float)points[0].X, (float)points[0].Y);
        Dab(canvas, previous, radius, colors, stops, reveal);
        for (var i = 1; i < points.Length; i++)
        {
            var next = new SKPoint((float)points[i].X, (float)points[i].Y);
            var length = SKPoint.Distance(previous, next);
            var steps = Math.Max(1, (int)Math.Ceiling(length / spacing));
            for (var step = 1; step <= steps; step++)
                Dab(canvas, new SKPoint(previous.X + (next.X - previous.X) * step / steps, previous.Y + (next.Y - previous.Y) * step / steps), radius, colors, stops, reveal);
            previous = next;
        }
    }

    private static void Dab(SKCanvas canvas, SKPoint center, float radius, SKColor[] colors, float[] stops, bool reveal)
    {
        using var shader = SKShader.CreateRadialGradient(center, radius, colors, stops, SKShaderTileMode.Clamp);
        using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = reveal ? SKBlendMode.SrcOver : SKBlendMode.DstOut };
        canvas.DrawCircle(center, radius, paint);
    }
}
