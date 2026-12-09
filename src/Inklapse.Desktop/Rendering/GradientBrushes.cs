using Avalonia;
using Avalonia.Media;

namespace Inklapse.Desktop.Rendering;

/// <summary>Builds the Avalonia brush for a gradient object or preview.</summary>
public static class GradientBrushes
{
    public static IBrush For(CanvasObject item) => Create(GradientCatalog.ColorsOf(item), item.GradientType);

    public static IBrush Create(IReadOnlyList<string> colors, string type)
    {
        if (type == "Reflected") colors = GradientCatalog.Mirrored(colors);
        var stops = Stops(colors);
        return type switch
        {
            "Radial" => new RadialGradientBrush { Center = RelativePoint.Center, GradientOrigin = RelativePoint.Center, RadiusX = RelativeScalar.Parse("50%"), RadiusY = RelativeScalar.Parse("50%"), GradientStops = stops },
            "Angle" => new ConicGradientBrush { Center = RelativePoint.Center, GradientStops = stops },
            _ => new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight, GradientStops = stops }
        };
    }

    /// <summary>A left-to-right strip, used for swatches and previews.</summary>
    public static IBrush Strip(IReadOnlyList<string> colors) =>
        new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative), GradientStops = Stops(colors) };

    private static GradientStops Stops(IReadOnlyList<string> colors)
    {
        var stops = new GradientStops();
        for (var i = 0; i < colors.Count; i++)
            stops.Add(new GradientStop(Color.Parse(colors[i]), colors.Count == 1 ? 0 : (double)i / (colors.Count - 1)));
        return stops;
    }
}
