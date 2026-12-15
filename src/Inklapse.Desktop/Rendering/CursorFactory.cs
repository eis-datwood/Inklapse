using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>The few cursors Avalonia has no ready-made shape for, drawn once: a magnifying glass (with + or −) and the curved rotate arrow.</summary>
public static class CursorFactory
{
    private const int Size = 32;

    private static Cursor? zoomIn, zoomOut, rotate, bucket;

    public static Cursor ZoomIn => zoomIn ??= Magnifier(plus: true);
    public static Cursor ZoomOut => zoomOut ??= Magnifier(plus: false);
    public static Cursor Rotate => rotate ??= RotateArrow();
    public static Cursor Bucket => bucket ??= PaintBucket();

    private static Cursor Create(Action<SKCanvas> draw, PixelPoint hotSpot)
    {
        using var bitmap = new SKBitmap(Size, Size);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            draw(canvas);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(data.ToArray());
        return new Cursor(new Bitmap(stream), hotSpot);
    }

    private static SKPaint Ink(SKColor color, float width) =>
        new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width, Color = color, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    /// <summary>Every shape is drawn twice, a thick white line then a thin dark one, so it shows on both the dark stage and the white page.</summary>
    private static void Outlined(SKCanvas canvas, Action<SKCanvas, SKPaint> shape, float width)
    {
        using var halo = Ink(SKColors.White, width + 3);
        using var core = Ink(new SKColor(20, 20, 24), width);
        shape(canvas, halo);
        shape(canvas, core);
    }

    /// <summary>A tipped paint bucket with a drop falling from its lip; the click point is the drop, where the paint lands.</summary>
    private static Cursor PaintBucket() => Create(canvas =>
    {
        canvas.Save();
        canvas.Translate(18, 13);
        canvas.RotateDegrees(-28);
        using var body = new SKPath();
        body.MoveTo(-8, -5); body.LineTo(8, -5); body.LineTo(5, 9); body.LineTo(-5, 9); body.Close();
        using (var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(236, 238, 244) }) canvas.DrawPath(body, fill);
        using (var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(86, 140, 232) }) canvas.DrawOval(new SKRect(-7.5f, -7.5f, 7.5f, -2.5f), paint);
        Outlined(canvas, (c, paint) =>
        {
            c.DrawPath(body, paint);
            c.DrawOval(new SKRect(-8, -7.5f, 8, -2.5f), paint);
            using var handle = new SKPath();
            handle.AddArc(new SKRect(-8, -13, 8, -1), 200, 140);
            c.DrawPath(handle, paint);
        }, 1.5f);
        canvas.Restore();
        // The drop, falling from the lip of the bucket.
        using var drop = new SKPath();
        drop.MoveTo(5, 21); drop.CubicTo(7.5f, 24, 7.5f, 25.5f, 5, 27.5f); drop.CubicTo(2.5f, 25.5f, 2.5f, 24, 5, 21); drop.Close();
        Outlined(canvas, (c, paint) => c.DrawPath(drop, paint), 1.1f);
        using (var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(86, 140, 232) }) canvas.DrawPath(drop, fill);
    }, new PixelPoint(5, 27));

    private static Cursor Magnifier(bool plus) => Create(canvas =>
    {
        Outlined(canvas, (c, paint) =>
        {
            c.DrawCircle(13, 13, 8, paint);
            c.DrawLine(19, 19, 27, 27, paint);
            c.DrawLine(9, 13, 17, 13, paint);
            if (plus) c.DrawLine(13, 9, 13, 17, paint);
        }, 2);
    }, new PixelPoint(13, 13));

    /// <summary>A curved arrow with a head at each end, like the rotate cursor in most drawing programs.</summary>
    private static Cursor RotateArrow() => Create(canvas =>
    {
        Outlined(canvas, (c, paint) =>
        {
            using var arc = new SKPath();
            arc.AddArc(new SKRect(7, 7, 25, 25), 205, 130);
            c.DrawPath(arc, paint);
            Head(c, paint, 16, 16, 9, 205, clockwise: false);
            Head(c, paint, 16, 16, 9, 335, clockwise: true);
        }, 2);
    }, new PixelPoint(16, 16));

    /// <summary>An arrowhead at the end of a circular arc, pointing the way the arc was travelling.</summary>
    private static void Head(SKCanvas canvas, SKPaint paint, float cx, float cy, float radius, float degrees, bool clockwise)
    {
        var angle = degrees * Math.PI / 180;
        var tip = new SKPoint(cx + radius * (float)Math.Cos(angle), cy + radius * (float)Math.Sin(angle));
        var direction = clockwise ? angle + Math.PI / 2 : angle - Math.PI / 2; // the way the arc is heading at this end
        for (var side = -1; side <= 1; side += 2)
        {
            var back = direction + Math.PI + side * 0.6;
            canvas.DrawLine(tip, new SKPoint(tip.X + 5 * (float)Math.Cos(back), tip.Y + 5 * (float)Math.Sin(back)), paint);
        }
    }
}
