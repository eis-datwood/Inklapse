using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// Hair, ears and a neck: the parts of a head that are not the face itself. They belong to every style ("Shared"), and the ones that sit behind the head
/// (back hair, ears, neck) are placed under it so only the part sticking out shows. All drawn for Inklapse.
/// </summary>
internal static class HairAndBody
{
    private const string Ink = "#27304A";
    private const string Hair = "#5B3A29";
    private const string Skin = "#F4D2B8";
    private const string Inner = "#E9AFA0";

    private static PathNode[] Smooth(params HeadShapes.Spot[] points) => HeadShapes.Through(points);

    /// <summary>A straight-sided outline: every point is a corner.</summary>
    private static PathNode[] Poly(params (double X, double Y)[] points) => points.Select(p => new PathNode(p.X, p.Y)).ToArray();

    private static FaceVariant Shape(string name, PathNode[] nodes, string fill, double stroke = 2.5, ShapeLayer[]? layers = null) =>
        new(name, nodes, true, fill, Ink, stroke, layers);

    private static HeadShapes.Spot C(double x, double y) => HeadShapes.Corner(x, y);

    /// <summary>
    /// A neck as drawn in manga: skin filled, with only its two sides outlined (the bottom is left open, as the body carries on from there). It runs from
    /// under the jaw (<paramref name="topLeft"/> to <paramref name="topRight"/>) down to the base, easing out a little; <paramref name="shoulders"/> slopes the base out to the shoulders.
    /// </summary>
    private static FaceVariant OpenNeck(string name, double topLeft, double topRight, double midLeft, double midRight, double baseLeft, double baseRight, bool shoulders = false)
    {
        const double MidY = 14, BaseY = 36;
        var fill = Smooth(C(topLeft, 0), C(topRight, 0), (midRight, MidY), C(baseRight, BaseY), C(baseLeft, BaseY), (midLeft, MidY));
        PathNode[] Side(double top, double mid, double bottom, double direction) => new[]
        {
            new PathNode(top, 0, 0, 0, 0, 6),
            new PathNode(mid, MidY, 0, -6, 0, shoulders ? 3 : 7),
            new PathNode(bottom, BaseY, shoulders ? direction * 6 : 0, shoulders ? -3 : -8, 0, 0)
        };
        var layers = new List<ShapeLayer>
        {
            new(Side(topLeft, midLeft, baseLeft, 1), false, null, Ink, 2.5, 1),
            new(Side(topRight, midRight, baseRight, -1), false, null, Ink, 2.5, 1)
        };
        if (!shoulders) layers.Add(MuscleLine(topLeft + 9, 4, topLeft + 15, 24)[0]);
        return new FaceVariant(name, fill, true, Skin, null, 0, layers.ToArray());
    }

    /// <summary>A faint line down the neck, where the muscle from the ear to the collarbone shows.</summary>
    private static ShapeLayer[] MuscleLine(double x0, double y0, double x1, double y1) =>
        new[] { new ShapeLayer(new[] { new PathNode(x0, y0, 0, 0, 1, 10), new PathNode(x1, y1, -1, -8, 0, 0) }, false, null, "#C98B80", 1.6, 0.55) };

    public static IReadOnlyList<FaceSet> Sets { get; } = Padded(new[]
    {
        // Back hair: drawn 150 wide with the head (115 wide) sitting in the middle, so it rises above and falls beside it.
        new FaceSet("Hair", false, 150, 170, 0, 0.5, 1.3, new[]
        {
            Shape("Short", Smooth((75, 6), (112, 14), (136, 42), (142, 84), (134, 112), (75, 100), (16, 112), (8, 84), (14, 42), (38, 14)), Hair),
            Shape("Bob", Smooth((75, 6), (115, 14), (138, 42), (145, 92), (142, 140), (124, 152), (104, 142), (104, 100), (46, 100), (46, 142), (26, 152), (8, 140), (5, 92), (12, 42), (35, 14)), Hair),
            Shape("Long", Smooth((75, 6), (115, 14), (140, 44), (148, 100), (146, 160), (132, 168), (108, 166), (104, 110), (46, 110), (42, 166), (18, 168), (4, 160), (2, 100), (10, 44), (35, 14)), Hair),
            Shape("Spiky", Poly((8, 104), (2, 56), (18, 34), (14, 6), (40, 24), (52, 0), (70, 22), (90, 0), (106, 24), (134, 6), (130, 34), (148, 56), (142, 104), (100, 98), (50, 98)), Hair),
            Shape("Messy", Smooth((75, 8), (100, 2), (122, 20), (144, 44), (138, 70), (148, 98), (132, 126), (112, 112), (75, 102), (38, 112), (18, 126), (2, 98), (12, 70), (6, 44), (28, 20), (50, 2)), Hair)
        }, "Shared", Behind: true, Swappable: false),

        // Front hair: bangs across the forehead, 120 wide.
        new FaceSet("Fringe", false, 120, 60, 0, 0.2, 1.05, new[]
        {
            Shape("Straight", Smooth((4, 36), (10, 14), (35, 3), (60, 0), (85, 3), (110, 14), (116, 36), C(116, 52), (104, 46), C(94, 58), (80, 47), C(68, 59), (54, 47), C(42, 58), (28, 47), C(16, 58), (6, 48)), Hair),
            Shape("Side swept", Smooth((6, 34), (14, 12), (40, 2), (70, 0), (100, 6), (116, 22), (116, 42), C(104, 36), (84, 40), (58, 44), C(34, 56), (18, 48), (8, 46)), Hair),
            Shape("Parted", Smooth((4, 40), (10, 16), (34, 3), C(60, 14), (86, 3), (110, 16), (116, 40), C(116, 56), (96, 40), (76, 28), (60, 24), (44, 28), (24, 40), C(4, 56)), Hair),
            Shape("Spiky", Poly((4, 30), (12, 10), (40, 2), (70, 0), (100, 6), (114, 18), (116, 30), (108, 58), (96, 34), (86, 60), (74, 34), (62, 62), (50, 34), (36, 60), (24, 34), (12, 58)), Hair)
        }, "Shared", Swappable: false),

        // Side ears, centred on the edge of the head so the inner half hides behind it.
        new FaceSet("Ear", true, 30, 44, 0.5, 0.52, 0.12, new[]
        {
            Shape("Round", Smooth((30, 6), (14, 1), (3, 12), (1, 28), (8, 40), (30, 38)), Skin, 2.5,
                new[] { new ShapeLayer(Smooth((26, 12), (14, 10), (9, 20), (14, 30)), false, null, Inner, 2.4) }),
            Shape("Small", Smooth((30, 12), (18, 8), (9, 16), (9, 28), (16, 36), (30, 34)), Skin),
            Shape("Large", Smooth((29, 6), (13, 1), (3, 13), (2, 30), (9, 41), (29, 39)), Skin),
            Shape("Pointed", Poly((30, 14), (2, 0), (8, 18), (14, 32), (30, 38)), Skin)
        }, "Shared", Behind: true, Swappable: false),

        // Animal ears on top of the head, tilted outwards.
        new FaceSet("Animal ear", true, 42, 50, 0.3, 0.03, 0.3, new[]
        {
            Shape("Cat", Smooth(C(4, 46), C(6, 3), C(40, 30), (40, 46)), Hair, 2.5,
                new[] { new ShapeLayer(Poly((12, 40), (13, 14), (31, 34)), true, Inner, null, 0) }),
            Shape("Fox", Smooth(C(4, 48), C(14, 0), C(40, 34), (40, 48)), Hair, 2.5,
                new[] { new ShapeLayer(Poly((13, 42), (16, 14), (32, 38)), true, "#F6E6D2", null, 0) }),
            Shape("Round", HeadsEllipse(21, 27, 18, 21), Hair, 2.5, new[] { new ShapeLayer(HeadsEllipse(21, 29, 10, 12), true, Inner, null, 0) })
        }, "Shared", Behind: true, Swappable: false),

        // An anime neck: a slim column that meets the jaw behind the chin and eases out a little at the base, with a soft muscle line. "Shoulders" adds the slope out to the shoulders.
        new FaceSet("Neck", false, 76, 36, 0, 1.0, 1.05, new[]
        {
            OpenNeck("Standard", 20, 56, 20.5, 55.5, 17, 59),
            OpenNeck("Slim", 23, 53, 23.5, 52.5, 20, 56),
            OpenNeck("Strong", 16, 60, 16.5, 59.5, 12, 64),
            OpenNeck("Shoulders", 20, 56, 20.5, 55.5, 0, 76, shoulders: true)
        }, "Shared", Behind: true, Swappable: false)
    });

    /// <summary>
    /// Hair for a head in side view facing left, in the same boxes as the front hair: the back hair covers the crown and back of the skull and falls behind the neck,
    /// leaving the face side bare; the fringe is a swoop of bangs over the forehead pointing toward the face.
    /// </summary>
    internal static IReadOnlyList<FaceSet> SideSets { get; } = Padded(new[]
    {
        new FaceSet("Hair", false, 150, 170, 0, 0.5, 1.3, new[]
        {
            Shape("Short", Smooth(C(28, 58), (32, 34), (58, 12), (96, 8), (126, 30), (140, 66), (138, 104), C(124, 128), C(108, 112), (104, 88), (88, 74), (62, 66), C(40, 68)), Hair),
            Shape("Bob", Smooth(C(28, 58), (32, 34), (58, 12), (96, 8), (126, 30), (140, 66), (142, 112), (138, 140), C(122, 152), C(106, 148), C(104, 112), (98, 92), (78, 76), (52, 68), C(38, 66)), Hair),
            Shape("Long", Smooth(C(28, 58), (32, 34), (58, 12), (96, 8), (126, 30), (140, 66), (144, 120), (142, 158), C(124, 172), C(106, 168), C(106, 120), (98, 94), (78, 76), (52, 68), C(38, 66)), Hair),
            Shape("Spiky", Poly((30, 60), (26, 30), (46, 34), (52, 8), (72, 24), (88, 2), (100, 24), (122, 10), (122, 36), (144, 50), (136, 74), (146, 98), (134, 118), (116, 100), (100, 84), (70, 72), (46, 66)), Hair),
            Shape("Messy", Smooth(C(30, 58), (36, 30), (62, 10), (94, 6), (118, 18), (140, 46), (138, 76), (146, 104), (128, 126), (112, 108), (104, 88), (80, 74), (56, 68)), Hair)
        }, "Shared", Swappable: false),
        // The neck leans back from under the jaw toward the shoulders.
        new FaceSet("Neck", false, 76, 36, 0, 1.0, 1.1, new[]
        {
            OpenNeck("Standard", 18, 50, 19, 51, 24, 56),
            OpenNeck("Slim", 21, 47, 22, 48, 26, 53),
            OpenNeck("Strong", 14, 54, 15, 55, 20, 62),
            OpenNeck("Shoulders", 18, 50, 19, 51, 24, 76, shoulders: true)
        }, "Shared", Behind: true, Swappable: false),
        new FaceSet("Fringe", false, 120, 60, 0, 0.2, 1.05, new[]
        {
            Shape("Straight", Smooth((116, 22), (96, 4), (62, 0), (30, 6), (8, 18), C(0, 46), C(18, 30), (44, 28), (72, 26), (100, 34)), Hair),
            Shape("Side swept", Smooth((116, 24), (98, 6), (64, 0), (30, 6), C(0, 30), C(22, 28), (52, 34), (84, 38), (104, 40)), Hair),
            Shape("Parted", Smooth((116, 24), (96, 4), (60, 0), (28, 8), C(6, 50), C(22, 26), (50, 22), (80, 24), (100, 34)), Hair),
            Shape("Spiky", Poly((116, 20), (98, 4), (64, 0), (34, 6), (10, 16), (0, 52), (18, 30), (26, 52), (44, 30), (56, 46), (74, 28), (96, 36)), Hair)
        }, "Shared", Swappable: false)
    });

    /// <summary>Every box gets a margin all round so thick outlines stay inside it; the drawings shift by the margin and the placed size is unchanged.</summary>
    private static FaceSet[] Padded(FaceSet[] sets)
    {
        const double Pad = 4;
        PathNode[] Shift(PathNode[] nodes) => nodes.Select(n => n with { X = n.X + Pad, Y = n.Y + Pad }).ToArray();
        return sets.Select(set => set with
        {
            Width = set.Width + 2 * Pad,
            Height = set.Height + 2 * Pad,
            RelativeWidth = set.RelativeWidth * (set.Width + 2 * Pad) / set.Width,
            Variants = set.Variants.Select(v => v with { Nodes = Shift(v.Nodes), Layers = v.Layers?.Select(l => l with { Nodes = Shift(l.Nodes) }).ToArray() }).ToArray()
        }).ToArray();
    }

    private static PathNode[] HeadsEllipse(double cx, double cy, double rx, double ry) => FaceParts.Ellipse(cx, cy, rx, ry);
}
