namespace Inklapse.Core.Model;

/// <summary>A named gradient. <c>Colors</c> is null for "Foreground to Background", which follows the current colours.</summary>
public sealed record GradientPreset(string Name, string[]? Colors);

/// <summary>The gradient types and presets, plus helpers for the colour list a gradient object stores.</summary>
public static class GradientCatalog
{
    public const int MaxStops = 8;

    public static readonly string[] Types = { "Linear", "Radial", "Angle", "Reflected" };

    public static readonly IReadOnlyList<GradientPreset> Presets = new GradientPreset[]
    {
        new("Foreground to Background", null),
        new("Black, White", new[] { "#000000", "#FFFFFF" }),
        new("White, Black", new[] { "#FFFFFF", "#000000" }),
        new("Red, Green", new[] { "#FF0000", "#006400" }),
        new("Violet, Orange", new[] { "#5B1E9E", "#FF8A00" }),
        new("Blue, Red, Yellow", new[] { "#0A2BD6", "#FF0000", "#FFE600" }),
        new("Blue, Yellow, Blue", new[] { "#0A2BD6", "#FFE600", "#0A2BD6" }),
        new("Orange, Yellow, Orange", new[] { "#FF8A00", "#FFE600", "#FF8A00" }),
        new("Violet, Green, Orange", new[] { "#8B1E9E", "#0B7A3B", "#FF8A00" }),
        new("Yellow, Violet, Orange, Blue", new[] { "#FFE600", "#8B1E9E", "#FF8A00", "#0A2BD6" }),
        new("Copper", new[] { "#6B3A22", "#F2C9A5", "#A8603A", "#F2C9A5" }),
        new("Chrome", new[] { "#2B7BD8", "#FFFFFF", "#9FB8D6", "#FFFFFF" }),
        new("Spectrum", new[] { "#FF0000", "#FFFF00", "#00FF00", "#00FFFF", "#0000FF", "#FF00FF", "#FF0000" }),
        new("Sunset", new[] { "#2B1055", "#D53369", "#FFB347" }),
        new("Ocean", new[] { "#00C6FF", "#0072FF" }),
        new("Forest", new[] { "#134E5E", "#71B280" }),
    };

    /// <summary>The colours of a gradient object, evenly spaced from first to last.</summary>
    public static IReadOnlyList<string> ColorsOf(CanvasObject item) =>
        (item.GradientStops != null ? ParseStops(item.GradientStops) : null) ?? new[] { item.Color, item.EndColor };

    /// <summary>Joins colours into the stored form, or null for a plain two-colour gradient.</summary>
    public static string? FormatStops(IReadOnlyList<string>? colors) => colors is { Count: > 2 } ? string.Join(",", colors) : null;

    /// <summary>Parses "#RRGGBB,#RRGGBB,…" (2 to <see cref="MaxStops"/> colours), or returns null when it is malformed.</summary>
    public static string[]? ParseStops(string stops)
    {
        var colors = stops.Split(',');
        return colors.Length is >= 2 and <= MaxStops && colors.All(HexColor.IsValid) ? colors : null;
    }

    /// <summary>For Reflected gradients: the colours run out and back so the pattern mirrors.</summary>
    public static IReadOnlyList<string> Mirrored(IReadOnlyList<string> colors) => colors.Concat(colors.Reverse().Skip(1)).ToArray();
}
