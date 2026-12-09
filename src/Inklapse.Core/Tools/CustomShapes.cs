namespace Inklapse.Core.Tools;

/// <summary>
/// The shapes offered by the Custom Shape tool. Each outline lives in a unit box (-1..1 in both directions, y pointing down)
/// and is stretched to whatever rectangle the user drags.
/// </summary>
public static class CustomShapes
{
    public const string Default = "Star";

    private static readonly Dictionary<string, Func<IReadOnlyList<(double X, double Y)>>> Builders = new()
    {
        ["Star"] = () => ShapeGeometry.RegularPolygon((0, 0), 1, -Math.PI / 2, 5, 0, 58),
        ["Heart"] = Heart,
        ["Arrow"] = () => Closed((-1, -0.25), (0.2, -0.25), (0.2, -0.7), (1, 0), (0.2, 0.7), (0.2, 0.25), (-1, 0.25)),
        ["Speech Bubble"] = () => ShapeGeometry.RoundCorners(new (double, double)[]
            { (-1, -0.8), (1, -0.8), (1, 0.4), (-0.15, 0.4), (-0.65, 0.95), (-0.55, 0.4), (-1, 0.4) }, 0.25),
        ["Lightning Bolt"] = () => Closed((0.25, -1), (-0.65, 0.1), (-0.05, 0.1), (-0.35, 1), (0.7, -0.25), (0.05, -0.25), (0.55, -1)),
        ["Plus"] = () => Closed((-0.3, -1), (0.3, -1), (0.3, -0.3), (1, -0.3), (1, 0.3), (0.3, 0.3), (0.3, 1), (-0.3, 1), (-0.3, 0.3), (-1, 0.3), (-1, -0.3), (-0.3, -0.3)),
        ["Triangle"] = () => Closed((0, -1), (1, 0.85), (-1, 0.85)),
        ["Diamond"] = () => Closed((0, -1), (1, 0), (0, 1), (-1, 0)),
        ["Hexagon"] = () => ShapeGeometry.RegularPolygon((0, 0), 1, 0, 6),
        ["Crescent"] = Crescent,
        ["Check Mark"] = () => new (double, double)[] { (-0.9, 0.05), (-0.3, 0.7), (0.9, -0.7) },
        ["Sparkle"] = () => ShapeGeometry.RegularPolygon((0, 0), 1, -Math.PI / 2, 4, 0, 72),
        ["Gear"] = Gear,
        ["Sun"] = () => ShapeGeometry.RegularPolygon((0, 0), 1, -Math.PI / 2, 12, 0, 40),
    };

    public static IReadOnlyList<string> Names { get; } = Builders.Keys.ToArray();

    /// <summary>The outline of a shape in the unit box. Unknown names fall back to the default shape.</summary>
    public static IReadOnlyList<(double X, double Y)> Outline(string name) =>
        Builders.TryGetValue(name, out var build) ? build() : Builders[Default]();

    /// <summary>The outline stretched into the rectangle between two corners (the corners may be in any order; a reversed drag mirrors the shape).</summary>
    public static List<(double X, double Y)> Fit(string name, (double X, double Y) start, (double X, double Y) end)
    {
        var (cx, cy) = ((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        var (hw, hh) = ((end.X - start.X) / 2, (end.Y - start.Y) / 2);
        return Outline(name).Select(p => (cx + hw * p.X, cy + hh * p.Y)).ToList();
    }

    private static IReadOnlyList<(double X, double Y)> Closed(params (double X, double Y)[] points) => points.Append(points[0]).ToArray();

    private static IReadOnlyList<(double X, double Y)> Heart()
    {
        var points = new List<(double X, double Y)>();
        for (var i = 0; i <= 48; i++)
        {
            var t = i * Math.Tau / 48;
            var x = 16 * Math.Pow(Math.Sin(t), 3) / 16;
            var up = (13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t)) / 17;
            points.Add((x, (-up + 0.72) / 1.72 * 2 - 1));
        }
        return points;
    }

    /// <summary>A moon: the unit circle with a shifted circle cut out of it.</summary>
    private static IReadOnlyList<(double X, double Y)> Crescent()
    {
        const double cutX = 0.45, cutRadius = 0.8;
        var x = (1 - cutRadius * cutRadius + cutX * cutX) / (2 * cutX);
        var y = Math.Sqrt(1 - x * x);
        var outerStart = Math.Atan2(-y, x);
        var innerStart = Math.Atan2(y, x - cutX);
        var points = new List<(double X, double Y)>();
        for (var i = 0; i <= 32; i++)
        {
            var a = outerStart - i * (Math.Tau - 2 * Math.Abs(outerStart)) / 32;
            points.Add((Math.Cos(a), Math.Sin(a)));
        }
        for (var i = 0; i <= 32; i++)
        {
            var a = innerStart + i * (Math.Tau - 2 * Math.Abs(innerStart)) / 32;
            points.Add((cutX + cutRadius * Math.Cos(a), cutRadius * Math.Sin(a)));
        }
        points.Add(points[0]);
        return points;
    }

    private static IReadOnlyList<(double X, double Y)> Gear()
    {
        const int teeth = 8;
        var points = new List<(double X, double Y)>();
        for (var i = 0; i < teeth; i++)
        {
            var start = i * Math.Tau / teeth;
            var step = Math.Tau / teeth / 4;
            foreach (var (offset, radius) in new[] { (0.0, 0.72), (1.0, 1.0), (2.0, 1.0), (3.0, 0.72) })
            {
                var a = start + offset * step + step * 0.5;
                points.Add((radius * Math.Cos(a), radius * Math.Sin(a)));
            }
        }
        points.Add(points[0]);
        return points;
    }
}
