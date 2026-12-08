using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Inklapse.Desktop;

public sealed class ToolGlyph : Control
{
    public DrawingTool Tool { get; init; }
    public override void Render(DrawingContext context)
    {
        var brush = Brushes.White;
        var pen = new Pen(brush, 1.8, lineCap: PenLineCap.Round);
        var x = (Bounds.Width - 24) / 2;
        var y = (Bounds.Height - 24) / 2;
        Point P(double px, double py) => new(x + px, y + py);
        switch (Tool)
        {
            case DrawingTool.Select:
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
                break;
            case DrawingTool.Marquee:
                context.DrawRectangle(null, new Pen(brush, 1.6, dashStyle: DashStyle.Dash), new Rect(P(4, 5), P(20, 19)));
                break;
            case DrawingTool.Pencil:
                context.DrawLine(new Pen(brush, 3.5, lineCap: PenLineCap.Round), P(6, 18), P(17, 6));
                context.DrawEllipse(brush, null, P(5, 19), 3, 2);
                context.DrawLine(pen, P(16, 5), P(20, 9));
                break;
            case DrawingTool.Line:
                context.DrawLine(pen, P(4, 20), P(20, 4));
                context.DrawEllipse(brush, null, P(4, 20), 2, 2);
                context.DrawEllipse(brush, null, P(20, 4), 2, 2);
                break;
            case DrawingTool.Rectangle:
                context.DrawRectangle(null, pen, new Rect(P(4, 5), P(20, 19)));
                break;
            case DrawingTool.Ellipse:
                context.DrawEllipse(null, pen, P(12, 12), 9, 7);
                break;
            case DrawingTool.Eraser:
                context.DrawLine(pen, P(5, 17), P(15, 5));
                context.DrawLine(pen, P(15, 5), P(21, 11));
                context.DrawLine(pen, P(21, 11), P(11, 21));
                context.DrawLine(pen, P(11, 21), P(5, 17));
                context.DrawLine(pen, P(8, 14), P(14, 20));
                break;
            case DrawingTool.Gradient:
                context.DrawRectangle(null, pen, new Rect(P(3, 5), P(21, 19)));
                context.FillRectangle(new LinearGradientBrush
                {
                    StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Transparent, 1) }
                }, new Rect(P(5, 7), P(19, 17)));
                break;
            case DrawingTool.Text:
                context.DrawLine(pen, P(4, 5), P(20, 5));
                context.DrawLine(pen, P(12, 5), P(12, 20));
                context.DrawLine(pen, P(7, 20), P(17, 20));
                break;
            case DrawingTool.Image:
                context.DrawRectangle(null, pen, new Rect(P(3, 4), P(21, 20)));
                context.DrawEllipse(brush, null, P(17, 8), 2, 2);
                context.DrawLine(pen, P(5, 17), P(11, 11));
                context.DrawLine(pen, P(11, 11), P(18, 18));
                break;
        }
    }
}
