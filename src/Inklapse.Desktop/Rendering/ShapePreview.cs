using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Inklapse.Desktop.Rendering;

/// <summary>Small line drawings of the Custom Shape tool's shapes, for pickers.</summary>
public static class ShapePreview
{
    public static Avalonia.Controls.Shapes.Path Create(string shapeName, double width, double height)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            var outline = CustomShapes.Fit(shapeName, (2, 2), (width - 2, height - 2));
            context.BeginFigure(new Avalonia.Point(outline[0].X, outline[0].Y), false);
            foreach (var (x, y) in outline.Skip(1)) context.LineTo(new Avalonia.Point(x, y));
            context.EndFigure(false);
        }
        return new Avalonia.Controls.Shapes.Path { Data = geometry, Stroke = Brushes.White, StrokeThickness = 1.8, StrokeJoin = PenLineJoin.Round, Width = width, Height = height };
    }
}
