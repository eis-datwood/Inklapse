using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>A starter head: a closed outline in a 100 × 100 box (stretched by <see cref="Aspect"/> when placed) and a skin colour to fill it with.</summary>
public sealed record HeadShape(string Name, PathNode[] Nodes, double Aspect, string Fill);

/// <summary>Ready-made heads to hang a face from, so a character does not have to start from a plain circle.</summary>
public static class HeadShapes
{
    public static IReadOnlyList<HeadShape> All { get; } = new[]
    {
        new HeadShape("Human", new[]
        {
            new PathNode(50, 0, -29, 0, 29, 0),
            new PathNode(97, 42, 0, -24, 0, 26),
            new PathNode(50, 100, 31, 0, -31, 0),
            new PathNode(3, 42, 0, 26, 0, -24)
        }, 1.3, "#F4D2B8"),
        new HeadShape("Round", FaceParts.Ellipse(50, 50, 50, 50), 1.0, "#F4D2B8"),
        new HeadShape("Oval", FaceParts.Ellipse(50, 50, 50, 50), 1.25, "#F4D2B8"),
        new HeadShape("Rounded square", RoundedBox(22), 1.05, "#F4D2B8"),
        new HeadShape("Cat", new[]
        {
            new PathNode(10, 0),
            new PathNode(50, 12, -24, 0, 24, 0),
            new PathNode(90, 0),
            new PathNode(100, 58, 0, -34, 0, 24),
            new PathNode(50, 100, 34, 0, -34, 0),
            new PathNode(0, 58, 0, 24, 0, -34)
        }, 0.92, "#E8B96B")
    };

    public static HeadShape Find(string name) => All.FirstOrDefault(shape => shape.Name == name) ?? All[0];

    /// <summary>A box with rounded corners of radius <paramref name="radius"/> (in the 100 × 100 space).</summary>
    private static PathNode[] RoundedBox(double radius)
    {
        var k = radius * 0.5523;
        return new[]
        {
            new PathNode(radius, 0, 0, 0, 0, 0),
            new PathNode(100 - radius, 0, 0, 0, k, 0),
            new PathNode(100, radius, 0, -k, 0, 0),
            new PathNode(100, 100 - radius, 0, 0, 0, k),
            new PathNode(100 - radius, 100, k, 0, 0, 0),
            new PathNode(radius, 100, 0, 0, -k, 0),
            new PathNode(0, 100 - radius, 0, k, 0, 0),
            new PathNode(0, radius, 0, 0, 0, -k)
        };
    }
}
