using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Inklapse.Desktop.Rendering;

/// <summary>Vector icon for a drawing tool, drawn on a 24x24 grid centred in the control.</summary>
public sealed class ToolGlyph : Control
{
    private static readonly IBrush Ink = Brushes.White;

    public DrawingTool Tool { get; init; }
    public bool ShowFlyoutIndicator { get; init; }

    public override void Render(DrawingContext context)
    {
        var pen = new Pen(Ink, 1.8, lineCap: PenLineCap.Round);
        switch (Tool)
        {
            case DrawingTool.Select: DrawSelect(context, pen); break;
            case DrawingTool.Pen: DrawPenTool(context, pen); break;
            case DrawingTool.NodeEdit: DrawNodeTool(context, pen); break;
            case DrawingTool.Marquee: context.DrawRectangle(null, DashedPen(), new Rect(P(4, 5), P(20, 19))); break;
            case DrawingTool.EllipticalMarquee: context.DrawEllipse(null, DashedPen(), P(12, 12), 9, 7); break;
            case DrawingTool.VerticalText: DrawTextTool(context, pen, vertical: true); break;
            case DrawingTool.TextMask: DrawTextTool(context, DashedPen(), mask: true); break;
            case DrawingTool.VerticalTextMask: DrawTextTool(context, DashedPen(), vertical: true, mask: true); break;
            case DrawingTool.HardPencil: DrawHardPencil(context, pen); break;
            case DrawingTool.RoundedRectangle: context.DrawRectangle(null, pen, new Rect(P(4, 5), P(20, 19)), 4, 4); break;
            case DrawingTool.Polygon: DrawPolygon(context, pen); break;
            case DrawingTool.Star: DrawStar(context, pen); break;
            case DrawingTool.Eyedropper: DrawEyedropper(context, pen); break;
            case DrawingTool.Hand: DrawHand(context, pen); break;
            case DrawingTool.Zoom: DrawZoom(context, pen); break;
            case DrawingTool.Pencil: DrawPencil(context, pen); break;
            case DrawingTool.ColorReplacement: DrawColorReplacement(context, pen); break;
            case DrawingTool.MixerBrush: DrawMixerBrush(context, pen); break;
            case DrawingTool.Line: DrawLineTool(context, pen); break;
            case DrawingTool.Rectangle: context.DrawRectangle(null, pen, new Rect(P(4, 5), P(20, 19))); break;
            case DrawingTool.Ellipse: context.DrawEllipse(null, pen, P(12, 12), 9, 7); break;
            case DrawingTool.Eraser: DrawEraser(context, pen); break;
            case DrawingTool.BackgroundEraser: DrawEraser(context, pen); DrawScissors(context, pen); break;
            case DrawingTool.MagicEraser: DrawEraser(context, pen); DrawSparkle(context, pen); break;
            case DrawingTool.Gradient: DrawGradient(context, pen); break;
            case DrawingTool.PaintBucket: DrawPaintBucket(context, pen); break;
            case DrawingTool.Text: DrawTextTool(context, pen); break;
        }
        if (ShowFlyoutIndicator) DrawFlyoutIndicator(context);
    }

    /// <summary>Maps a point on the 24x24 icon grid to control coordinates.</summary>
    /// <summary>
    /// A coordinate frame for icons drawn along the 45° diagonal: (along, across) measured from a tip at grid point
    /// (<paramref name="tipX"/>, <paramref name="tipY"/>), with "along" running toward the upper right.
    /// </summary>
    private Func<double, double, Point> Diagonal(double tipX, double tipY) =>
        (along, across) => P(tipX + (along + across) * 0.7071, tipY + (across - along) * 0.7071);

    private void FillPolygon(DrawingContext context, params Point[] points)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(points[0], true);
            foreach (var point in points.Skip(1)) path.LineTo(point);
            path.EndFigure(true);
        }
        context.DrawGeometry(Ink, null, shape);
    }

    private Point P(double px, double py) => new((Bounds.Width - 24) / 2 + px, (Bounds.Height - 24) / 2 + py);

    private static Pen DashedPen() => new(Ink, 1.6, dashStyle: DashStyle.Dash);

    /// <summary>A pen nib: the tapered body, the split and the round eye.</summary>
    private void DrawPenTool(DrawingContext context, Pen pen)
    {
        var nib = new StreamGeometry();
        using (var path = nib.Open())
        {
            path.BeginFigure(P(12, 3), false);
            path.LineTo(P(18, 12));
            path.LineTo(P(15, 19));
            path.LineTo(P(9, 19));
            path.LineTo(P(6, 12));
            path.EndFigure(true);
        }
        context.DrawGeometry(null, pen, nib);
        context.DrawLine(pen, P(12, 12), P(12, 19));
        context.DrawEllipse(Ink, null, P(12, 11), 1.6, 1.6);
        context.DrawLine(pen, P(8, 21), P(16, 21));
    }

    /// <summary>A hollow arrow pointing at a node: the direct selection tool.</summary>
    private void DrawNodeTool(DrawingContext context, Pen pen)
    {
        var arrow = new StreamGeometry();
        using (var path = arrow.Open())
        {
            path.BeginFigure(P(6, 3), false);
            path.LineTo(P(6, 18));
            path.LineTo(P(10, 14));
            path.LineTo(P(13, 21));
            path.LineTo(P(15.5, 20));
            path.LineTo(P(12.5, 13));
            path.LineTo(P(18, 13));
            path.EndFigure(true);
        }
        context.DrawGeometry(null, pen, arrow);
    }

    private void DrawSelect(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(12, 3), P(12, 21));
        context.DrawLine(pen, P(3, 12), P(21, 12));
        context.DrawLine(pen, P(12, 3), P(9, 6));
        context.DrawLine(pen, P(12, 3), P(15, 6));
        context.DrawLine(pen, P(12, 21), P(9, 18));
        context.DrawLine(pen, P(12, 21), P(15, 18));
        context.DrawLine(pen, P(3, 12), P(6, 9));
        context.DrawLine(pen, P(3, 12), P(6, 15));
        context.DrawLine(pen, P(21, 12), P(18, 9));
        context.DrawLine(pen, P(21, 12), P(18, 15));
    }

    private void DrawHardPencil(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(5, 19), P(17, 7));
        context.DrawLine(pen, P(17, 7), P(20, 10));
        context.DrawLine(pen, P(20, 10), P(8, 21));
        context.DrawLine(pen, P(5, 19), P(8, 21));
    }

    private void DrawPolygon(DrawingContext context, Pen pen)
    {
        var g = new StreamGeometry();
        using (var path = g.Open())
        {
            for (var i = 0; i < 6; i++)
            {
                var a = i * Math.Tau / 6 - Math.PI / 2;
                var pt = P(12 + 9 * Math.Cos(a), 12 + 9 * Math.Sin(a));
                if (i == 0) path.BeginFigure(pt, false); else path.LineTo(pt);
            }
            path.EndFigure(true);
        }
        context.DrawGeometry(null, pen, g);
    }

    private void DrawStar(DrawingContext context, Pen pen)
    {
        var g = new StreamGeometry();
        using (var path = g.Open())
        {
            for (var i = 0; i < 10; i++)
            {
                var a = i * Math.Tau / 10 - Math.PI / 2;
                var r = i % 2 == 0 ? 10.0 : 4.2;
                var pt = P(12 + r * Math.Cos(a), 12.5 + r * Math.Sin(a));
                if (i == 0) path.BeginFigure(pt, false); else path.LineTo(pt);
            }
            path.EndFigure(true);
        }
        context.DrawGeometry(null, pen, g);
    }

    /// <summary>Pipette pointing to the lower left: a pointed glass tube, a collar, and a rubber bulb at the top right.</summary>
    private void DrawEyedropper(DrawingContext context, Pen pen)
    {
        var a = Diagonal(3, 21);
        FillPolygon(context, a(0, 0), a(0.6, -0.5), a(10, -1.7), a(10, 1.7), a(0.6, 0.5));
        FillPolygon(context, a(10.8, -3.2), a(12.4, -3.2), a(12.4, 3.2), a(10.8, 3.2));
        FillPolygon(context, a(13.2, -2.3), a(17.5, -2.3), a(17.5, 2.3), a(13.2, 2.3));
        context.DrawEllipse(Ink, null, a(17.8, 0), 2.7, 2.7);
    }

    private void DrawHand(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(7, 12), P(7, 7));
        context.DrawLine(pen, P(10.5, 11), P(10.5, 4));
        context.DrawLine(pen, P(14, 11), P(14, 5));
        context.DrawLine(pen, P(17.5, 12), P(17.5, 8));
        context.DrawLine(pen, P(7, 12), P(7, 15));
        context.DrawLine(pen, P(17.5, 12), P(17.5, 16));
        context.DrawLine(pen, P(7, 15), P(11, 21));
        context.DrawLine(pen, P(17.5, 16), P(14, 21));
        context.DrawLine(pen, P(11, 21), P(14, 21));
    }

    private void DrawZoom(DrawingContext context, Pen pen)
    {
        context.DrawEllipse(null, pen, P(10, 10), 6.5, 6.5);
        context.DrawLine(pen, P(15, 15), P(21, 21));
        context.DrawLine(pen, P(7.5, 10), P(12.5, 10));
        context.DrawLine(pen, P(10, 7.5), P(10, 12.5));
    }

    /// <summary>Photoshop-style paintbrush: bristles with a rounded point at the lower left, a ferrule, then a tapered handle.</summary>
    private void DrawPencil(DrawingContext context, Pen pen)
    {
        var a = Diagonal(3.5, 20.5);
        var bristles = new StreamGeometry();
        using (var path = bristles.Open())
        {
            path.BeginFigure(a(0, 0), true);
            path.CubicBezierTo(a(1.5, -1.8), a(3.5, -3.2), a(7, -3));
            path.LineTo(a(7, 3));
            path.CubicBezierTo(a(3.5, 3.2), a(1.2, 1.6), a(0, 0));
            path.EndFigure(true);
        }
        context.DrawGeometry(Ink, null, bristles);
        FillPolygon(context, a(7.6, -3), a(11, -3), a(11, 3), a(7.6, 3));
        FillPolygon(context, a(11.8, -2.2), a(21.5, -1.3), a(21.5, 1.3), a(11.8, 2.2));
        context.DrawEllipse(Ink, null, a(21.5, 0), 1.3, 1.3);
    }

    private void DrawColorReplacement(DrawingContext context, Pen pen)
    {
        context.DrawLine(new Pen(Ink, 3, lineCap: PenLineCap.Round), P(10, 18), P(19, 6));
        context.DrawLine(pen, P(3, 5), P(9, 5));
        context.DrawLine(pen, P(9, 5), P(9, 10));
        context.DrawLine(pen, P(9, 10), P(3, 10));
        context.DrawLine(pen, P(3, 10), P(3, 5));
        context.DrawEllipse(Ink, null, P(9, 20), 2.5, 2);
    }

    private void DrawMixerBrush(DrawingContext context, Pen pen)
    {
        context.DrawLine(new Pen(Ink, 3, lineCap: PenLineCap.Round), P(12, 18), P(20, 5));
        context.DrawEllipse(Ink, null, P(5, 8), 2.5, 3.5);
        context.DrawEllipse(Ink, null, P(9, 17), 2.5, 3);
    }

    private void DrawScissors(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(2, 3), P(8, 9));
        context.DrawLine(pen, P(8, 3), P(2, 9));
    }

    private void DrawSparkle(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(5, 2), P(5, 8));
        context.DrawLine(pen, P(2, 5), P(8, 5));
    }

    private void DrawLineTool(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(4, 20), P(20, 4));
        context.DrawEllipse(Ink, null, P(4, 20), 2, 2);
        context.DrawEllipse(Ink, null, P(20, 4), 2, 2);
    }

    private void DrawEraser(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(5, 17), P(15, 5));
        context.DrawLine(pen, P(15, 5), P(21, 11));
        context.DrawLine(pen, P(21, 11), P(11, 21));
        context.DrawLine(pen, P(11, 21), P(5, 17));
        context.DrawLine(pen, P(8, 14), P(14, 20));
    }

    private void DrawGradient(DrawingContext context, Pen pen)
    {
        context.DrawRectangle(null, pen, new Rect(P(3, 5), P(21, 19)));
        context.FillRectangle(new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Transparent, 1) }
        }, new Rect(P(5, 7), P(19, 17)));
    }

    private void DrawPaintBucket(DrawingContext context, Pen pen)
    {
        context.DrawLine(pen, P(4, 12), P(11, 5));
        context.DrawLine(pen, P(11, 5), P(19, 13));
        context.DrawLine(pen, P(19, 13), P(12, 20));
        context.DrawLine(pen, P(12, 20), P(4, 12));
        context.DrawLine(pen, P(6, 10), P(15, 9));
        context.DrawEllipse(Brushes.White, null, P(21, 18), 2, 2.5);
    }

    /// <summary>A "T"; vertical type adds a downward arrow beside it, and the mask tools draw it dashed like a selection.</summary>
    private void DrawTextTool(DrawingContext context, Pen pen, bool vertical = false, bool mask = false)
    {
        var shift = vertical ? 3 : 0;
        context.DrawLine(pen, P(5 + shift, 5), P(19 + shift, 5));
        context.DrawLine(pen, P(12 + shift, 5), P(12 + shift, 20));
        if (!mask) context.DrawLine(pen, P(8 + shift, 20), P(16 + shift, 20));
        if (!vertical) return;
        var arrow = new Pen(Ink, 1.6, lineCap: PenLineCap.Round);
        context.DrawLine(arrow, P(4, 6), P(4, 19));
        context.DrawLine(arrow, P(2, 16.5), P(4, 19));
        context.DrawLine(arrow, P(6, 16.5), P(4, 19));
    }

    /// <summary>Small triangle in the bottom-right corner marking a tool that has a flyout.</summary>
    private void DrawFlyoutIndicator(DrawingContext context)
    {
        var corner = new StreamGeometry();
        using (var path = corner.Open())
        {
            path.BeginFigure(P(18, 22), true);
            path.LineTo(P(22, 18));
            path.LineTo(P(22, 22));
            path.EndFigure(true);
        }
        context.DrawGeometry(Brush.Parse("#B6BECC"), null, corner);
    }
}
