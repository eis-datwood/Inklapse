using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>The few cursors Avalonia has no ready-made shape for, drawn once: a magnifying glass (with + or −) and the curved rotate arrow.</summary>
public static class CursorFactory
{
    private const int Size = 32;

    private static Cursor? zoomIn, zoomOut, rotate, bucket, dropper, nib, openHand, closedHand, move, hidden;

    public static Cursor ZoomIn => zoomIn ??= Magnifier(plus: true);
    public static Cursor ZoomOut => zoomOut ??= Magnifier(plus: false);
    public static Cursor Rotate => rotate ??= RotateArrow();
    public static Cursor Bucket => bucket ??= PaintBucket();
    public static Cursor Move => move ??= MoveArrow();
    /// <summary>No visible pointer, for tools that draw their own (a brush or eraser circle).</summary>
    public static Cursor Hidden => hidden ??= Create(_ => { }, new PixelPoint(16, 16));
    public static Cursor Eyedropper => dropper ??= Dropper();
    public static Cursor PenNib => nib ??= Nib();
    public static Cursor OpenHand => openHand ??= Hand(closed: false);
    public static Cursor ClosedHand => closedHand ??= Hand(closed: true);

    /// <summary>The PNG of the cursor drawn last, so a picture of each can be checked.</summary>
    public static byte[]? LastPng { get; private set; }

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
        LastPng = data.ToArray();
        using var stream = new MemoryStream(LastPng);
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

    /// <summary>A light shape with a dark outline, the look of the hand and pen cursors in most drawing programs.</summary>
    private static void Hollow(SKCanvas canvas, Action<SKCanvas, SKPaint> shape, float width)
    {
        using var edge = Ink(new SKColor(20, 20, 24), width + 2.4f);
        using var body = Ink(SKColors.White, width);
        shape(canvas, edge);
        shape(canvas, body);
    }

    /// <summary>An eyedropper pointing down and to the left; the click point is the tip.</summary>
    private static Cursor Dropper() => Create(canvas =>
    {
        canvas.Save();
        canvas.Translate(19, 13);
        canvas.RotateDegrees(45);
        using var glass = new SKPath();
        glass.MoveTo(-2.6f, -6); glass.LineTo(2.6f, -6); glass.LineTo(2.2f, 8); glass.LineTo(0, 13); glass.LineTo(-2.2f, 8); glass.Close();
        using (var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(236, 238, 244) }) canvas.DrawPath(glass, fill);
        Outlined(canvas, (c, paint) =>
        {
            c.DrawPath(glass, paint);
            c.DrawRect(new SKRect(-4.5f, -9, 4.5f, -6), paint);
            c.DrawRoundRect(new SKRect(-3, -15, 3, -9), 3, 3, paint);
        }, 1.4f);
        canvas.Restore();
    }, new PixelPoint(9, 23));

    /// <summary>A pen nib with its point up and to the left, as the Pen tool shows in most editors; the click point is the point.</summary>
    private static Cursor Nib() => Create(canvas =>
    {
        using var nibShape = new SKPath();
        nibShape.MoveTo(4, 4); nibShape.LineTo(14, 8); nibShape.LineTo(25, 19); nibShape.LineTo(19, 25); nibShape.LineTo(8, 14); nibShape.Close();
        using (var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(236, 238, 244) }) canvas.DrawPath(nibShape, fill);
        Outlined(canvas, (c, paint) =>
        {
            c.DrawPath(nibShape, paint);
            c.DrawLine(4, 4, 15, 15, paint);
            c.DrawCircle(16.5f, 16.5f, 2, paint);
        }, 1.4f);
    }, new PixelPoint(4, 4));

    /// <summary>The Hand tool: an open palm, and a closed fist while the canvas is being dragged.</summary>
    private static Cursor Hand(bool closed) => Create(canvas =>
    {
        Hollow(canvas, (c, paint) =>
        {
            if (closed)
            {
                foreach (var (x, y) in new[] { (10.5f, 15.5f), (13.5f, 14.5f), (16.5f, 14.5f), (19.5f, 15.5f) }) c.DrawCircle(x, y, 1.6f, paint);
                c.DrawLine(10, 21, 20, 21, paint);
                c.DrawLine(8, 20, 6, 17, paint);
            }
            else
            {
                c.DrawLine(10.5f, 17, 10.5f, 8, paint);
                c.DrawLine(14, 17, 14, 5.5f, paint);
                c.DrawLine(17.5f, 17, 17.5f, 6.5f, paint);
                c.DrawLine(21, 18, 21, 10, paint);
                c.DrawLine(9, 21, 4.5f, 15.5f, paint);
                c.DrawLine(10, 22, 20, 22, paint);
            }
        }, 3.2f);
    }, new PixelPoint(16, 16));

    /// <summary>The Move tool: a black arrow with a white edge and a small four-way move mark beside it.</summary>
    private static Cursor MoveArrow() => Create(canvas =>
    {
        using var arrow = new SKPath();
        arrow.MoveTo(5, 3); arrow.LineTo(5, 21); arrow.LineTo(9.5f, 16.5f); arrow.LineTo(13, 24); arrow.LineTo(16, 22.6f); arrow.LineTo(12.6f, 15.4f); arrow.LineTo(18.5f, 15.4f); arrow.Close();
        using (var edge = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, Color = SKColors.White, StrokeJoin = SKStrokeJoin.Round }) canvas.DrawPath(arrow, edge);
        using (var fill = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = new SKColor(20, 20, 24) }) canvas.DrawPath(arrow, fill);
        // The move mark: a small cross with an arrowhead on each end.
        Outlined(canvas, (c, paint) =>
        {
            c.DrawLine(23, 17, 23, 29, paint);
            c.DrawLine(17, 23, 29, 23, paint);
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
            {
                var tipX = 23 + dx * 6.5f; var tipY = 23 + dy * 6.5f;
                c.DrawLine(tipX, tipY, tipX - dx * 2.2f + dy * 2.2f, tipY - dy * 2.2f + dx * 2.2f, paint);
                c.DrawLine(tipX, tipY, tipX - dx * 2.2f - dy * 2.2f, tipY - dy * 2.2f - dx * 2.2f, paint);
            }
        }, 1.2f);
    }, new PixelPoint(5, 3));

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
