using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>The few cursors Avalonia has no ready-made shape for, drawn once: a magnifying glass (with + or −) and the curved rotate arrow.</summary>
public static class CursorFactory
{
    private const int Size = 32;

    private static Cursor? zoomIn, zoomOut, rotate;

    public static Cursor ZoomIn => zoomIn ??= Magnifier(plus: true);
    public static Cursor ZoomOut => zoomOut ??= Magnifier(plus: false);
    public static Cursor Rotate => rotate ??= RotateArrow();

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
