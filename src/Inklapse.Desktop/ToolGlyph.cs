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
            case DrawingTool.Pencil:
                context.DrawLine(pen, P(5, 19), P(18, 6));
                context.DrawLine(pen, P(3, 21), P(7, 20));
                context.DrawLine(pen, P(17, 5), P(20, 8));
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
        }
    }
}
