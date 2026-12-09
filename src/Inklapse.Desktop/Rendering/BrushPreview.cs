using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Inklapse.Desktop.Rendering;

public sealed class BrushPreview : Control
{
    public double StrokeWidth { get; init; } = 3;
    public double InkOpacity { get; init; } = 1;
    public double Hardness { get; init; } = 1;
    public override void Render(DrawingContext context)
    {
        var y = Bounds.Height / 2;
        var points = new[]
        {
            new Point(10, y + 3), new Point(35, y - 4), new Point(63, y + 1),
            new Point(91, y - 2), new Point(120, y + 4), new Point(145, y - 2)
        };
        void DrawLayer(double width, double opacity)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(InkOpacity * opacity * 255), 245, 245, 250));
            var pen = new Pen(brush, width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            for (var i = 1; i < points.Length; i++) context.DrawLine(pen, points[i - 1], points[i]);
        }
        if (Hardness < 0.99) { DrawLayer(StrokeWidth, 0.12); DrawLayer(StrokeWidth * 0.76, 0.25); }
        DrawLayer(StrokeWidth * (Hardness < 0.99 ? 0.3 + 0.7 * Hardness : 1), Hardness < 0.99 ? 0.63 : 1);
    }
}
