namespace Inklapse.Core.Brushes;

/// <summary>The built-in brush tip shapes and texture patterns.</summary>
public static class BrushCatalog
{
    public static readonly string[] Tips = { "Round", "Square", "Diamond", "Star", "Triangle", "Cross", "Chalk", "Splatter" };
    public static readonly string[] Patterns = { "Grain", "Canvas", "Paper", "Dots", "Hatch" };

    /// <summary>Unit-radius outline for polygonal tips, or null for the round tip (index 0).</summary>
    public static (double X, double Y)[]? ShapePoints(byte shape) => shape switch
    {
        1 => new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) },
        2 => new[] { (0.0, -1.0), (1.0, 0.0), (0.0, 1.0), (-1.0, 0.0) },
        3 => RadialOutline(10, i => i % 2 == 0 ? 1.0 : 0.45, startAngle: -Math.PI / 2),
        4 => new[] { (0.0, -1.0), (1.0, 0.85), (-1.0, 0.85) },
        5 => new[] { (-0.3, -1.0), (0.3, -1.0), (0.3, -0.3), (1.0, -0.3), (1.0, 0.3), (0.3, 0.3), (0.3, 1.0), (-0.3, 1.0), (-0.3, 0.3), (-1.0, 0.3), (-1.0, -0.3), (-0.3, -0.3) },
        6 => RadialOutline(18, i => 0.72 + 0.28 * Math.Abs(Math.Sin(i * 12.9898 + 1.3))),
        7 => RadialOutline(28, i => i % 2 == 0 ? 0.55 + 0.45 * Math.Abs(Math.Sin(i * 7.31 + 0.4)) : 0.25 + 0.2 * Math.Abs(Math.Sin(i * 3.7))),
        _ => null
    };

    /// <summary>A closed outline with <paramref name="points"/> vertices evenly spaced by angle and a per-vertex radius.</summary>
    private static (double X, double Y)[] RadialOutline(int points, Func<int, double> radius, double startAngle = 0) =>
        Enumerable.Range(0, points).Select(i =>
        {
            var angle = startAngle + i * Math.Tau / points;
            var r = radius(i);
            return (r * Math.Cos(angle), r * Math.Sin(angle));
        }).ToArray();
}
