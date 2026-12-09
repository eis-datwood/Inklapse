namespace Inklapse.Core.Tools;

/// <summary>Outline maths for the Polygon tool, matching Photoshop's options: sides, corner radius, and star indent.</summary>
public static class ShapeGeometry
{
    private const int CornerSegments = 6;

    /// <summary>
    /// A regular polygon (or star) around <paramref name="center"/>. The first vertex sits at <paramref name="rotation"/> radians,
    /// so dragging the pointer around the centre spins the shape. The result is closed (first point repeated).
    /// </summary>
    /// <param name="cornerRadius">Rounds every corner by up to this many units; 0 keeps sharp corners.</param>
    /// <param name="starIndentPercent">0 draws a plain polygon; otherwise the inner vertices sit this percent closer to the centre.</param>
    public static List<(double X, double Y)> RegularPolygon((double X, double Y) center, double radius, double rotation, int sides,
        double cornerRadius = 0, double starIndentPercent = 0)
    {
        sides = Math.Clamp(sides, 3, 100);
        var vertices = new List<(double X, double Y)>();
        var star = starIndentPercent > 0;
        var inner = radius * (1 - Math.Clamp(starIndentPercent, 0, 95) / 100);
        var count = star ? sides * 2 : sides;
        for (var i = 0; i < count; i++)
        {
            var angle = rotation + i * Math.Tau / count;
            var r = star && i % 2 == 1 ? inner : radius;
            vertices.Add((center.X + r * Math.Cos(angle), center.Y + r * Math.Sin(angle)));
        }
        return RoundCorners(vertices, cornerRadius);
    }

    /// <summary>Replaces each corner of a closed polygon with a small curve. Returns a closed outline.</summary>
    public static List<(double X, double Y)> RoundCorners(IReadOnlyList<(double X, double Y)> vertices, double radius)
    {
        var result = new List<(double X, double Y)>();
        if (radius <= 0.01 || vertices.Count < 3)
        {
            result.AddRange(vertices);
            result.Add(vertices[0]);
            return result;
        }
        for (var i = 0; i < vertices.Count; i++)
        {
            var previous = vertices[(i + vertices.Count - 1) % vertices.Count];
            var corner = vertices[i];
            var next = vertices[(i + 1) % vertices.Count];
            var reach = Math.Min(radius, Math.Min(Distance(previous, corner), Distance(corner, next)) / 2);
            var entry = Toward(corner, previous, reach);
            var exit = Toward(corner, next, reach);
            for (var step = 0; step <= CornerSegments; step++)
            {
                var t = (double)step / CornerSegments;
                var u = 1 - t;
                result.Add((u * u * entry.X + 2 * u * t * corner.X + t * t * exit.X, u * u * entry.Y + 2 * u * t * corner.Y + t * t * exit.Y));
            }
        }
        result.Add(result[0]);
        return result;
    }

    private static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static (double X, double Y) Toward((double X, double Y) from, (double X, double Y) to, double distance)
    {
        var length = Distance(from, to);
        return length == 0 ? from : (from.X + (to.X - from.X) * distance / length, from.Y + (to.Y - from.Y) * distance / length);
    }
}
