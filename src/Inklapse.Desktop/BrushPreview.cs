using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Inklapse.Desktop;

public sealed class BrushPreview : Control
{
    public double StrokeWidth { get; init; } = 3;
    public double InkOpacity { get; init; } = 1;
    public override void Render(DrawingContext context)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)(InkOpacity * 255), 245, 245, 250));
        var pen = new Pen(brush, StrokeWidth, lineCap: PenLineCap.Round);
        var y = Bounds.Height / 2;
        var points = new[]
        {
            new Point(10, y + 3), new Point(35, y - 4), new Point(63, y + 1),
            new Point(91, y - 2), new Point(120, y + 4), new Point(145, y - 2)
        };
        for (var i = 1; i < points.Length; i++) context.DrawLine(pen, points[i - 1], points[i]);
    }
}
