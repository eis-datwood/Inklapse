using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>A starter head: a closed outline in a 100 × 100 box (stretched by <see cref="Aspect"/> when placed) and a skin colour to fill it with.</summary>
public sealed record HeadShape(string Name, PathNode[] Nodes, double Aspect, string Fill);

/// <summary>
/// Ready-made heads to hang a face from. Each outline is a few points placed where a face has landmarks (crown, temple, cheekbone, jaw angle, chin)
/// and joined by smooth curves, so dragging one point reshapes the head naturally.
/// </summary>
public static class HeadShapes
{
    private const string Skin = "#F4D2B8";

    public static IReadOnlyList<HeadShape> All { get; } = new[]
    {
        new HeadShape("Adult", Through((50, 0), (79, 4), (94, 24), (96, 48), (90, 70), (76, 88), (60, 98), (50, 100), (40, 98), (24, 88), (10, 70), (4, 48), (6, 24), (21, 4)), 1.32, Skin),
        new HeadShape("Soft", Through((50, 0), (82, 8), (98, 36), (97, 62), (80, 90), (50, 100), (20, 90), (3, 62), (2, 36), (18, 8)), 1.12, Skin),
        new HeadShape("Strong jaw", Through((50, 0), (80, 3), (95, 20), (97, 50), (95, 76), (84, 94), (66, 100), (50, 100), (34, 100), (16, 94), (5, 76), (3, 50), (5, 20), (20, 3)), 1.3, Skin),
        new HeadShape("Anime", Through((50, 0), (84, 6), (99, 36), (94, 60), (76, 84), (56, 98), (50, 100), (44, 98), (24, 84), (6, 60), (1, 36), (16, 6)), 1.18, Skin),
        new HeadShape("Round", Through((50, 0), (85, 15), (100, 50), (85, 85), (50, 100), (15, 85), (0, 50), (15, 15)), 1.0, Skin),
        new HeadShape("Oval", Through((50, 0), (85, 15), (100, 50), (85, 85), (50, 100), (15, 85), (0, 50), (15, 15)), 1.28, Skin),
        new HeadShape("Cat", Through(Corner(11, 0), (30, 11), (50, 14), (70, 11), Corner(89, 0), (98, 36), (96, 70), (78, 92), (50, 100), (22, 92), (4, 70), (2, 36)), 0.92, "#E8B96B"),
        new HeadShape("Dog", Through(Corner(4, 10), (22, 2), (50, 0), (78, 2), Corner(96, 10), (100, 46), (92, 76), (70, 96), (50, 100), (30, 96), (8, 76), (0, 46)), 1.0, "#D9B38C")
    };

    public static HeadShape Find(string name) => All.FirstOrDefault(shape => shape.Name == name) ?? All[0];

    private readonly record struct Spot(double X, double Y, bool Corner)
    {
        public static implicit operator Spot((double X, double Y) point) => new(point.X, point.Y, false);
    }

    private static Spot Corner(double x, double y) => new(x, y, true);

    /// <summary>A closed smooth outline through the points (Catmull-Rom as Bézier handles); corner points keep a sharp turn.</summary>
    private static PathNode[] Through(params Spot[] points)
    {
        var count = points.Length;
        var nodes = new PathNode[count];
        for (var i = 0; i < count; i++)
        {
            var previous = points[(i + count - 1) % count];
            var next = points[(i + 1) % count];
            var p = points[i];
            if (p.Corner) { nodes[i] = new PathNode(p.X, p.Y); continue; }
            var dx = (next.X - previous.X) / 6;
            var dy = (next.Y - previous.Y) / 6;
            nodes[i] = new PathNode(p.X, p.Y, -dx, -dy, dx, dy);
        }
        return nodes;
    }
}
