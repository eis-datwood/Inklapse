using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>One drawing of a face part (an open mouth, a happy eye): path nodes in a box, and how it is painted.</summary>
public sealed record FaceVariant(string Name, PathNode[] Nodes, bool Closed, string? Fill, string? Stroke, double StrokeWidth);

/// <summary>
/// A feature of a face with several drawings to swap between. A pair (eyes, brows, cheeks) is placed twice, mirrored. <c>Width</c> and <c>Height</c> are the box
/// each drawing is made in; <c>FromCentreX</c>, <c>AtY</c> and <c>RelativeWidth</c> say where it sits on the part it is placed on (fractions of that part's box).
/// </summary>
public sealed record FaceSet(string Name, bool Pair, double Width, double Height, double FromCentreX, double AtY, double RelativeWidth, FaceVariant[] Variants);

/// <summary>A starter library of eyes, brows, noses and mouths that drop onto a head as swap sets, ready to cut between.</summary>
public static class FaceParts
{
    private const string Ink = "#27304A";
    private const double Kappa = 0.5523;

    private static PathNode[] Ellipse(double cx, double cy, double rx, double ry) => new[]
    {
        new PathNode(cx, cy - ry, -Kappa * rx, 0, Kappa * rx, 0),
        new PathNode(cx + rx, cy, 0, -Kappa * ry, 0, Kappa * ry),
        new PathNode(cx, cy + ry, Kappa * rx, 0, -Kappa * rx, 0),
        new PathNode(cx - rx, cy, 0, Kappa * ry, 0, -Kappa * ry)
    };

    /// <summary>A curved line from (x0, y0) to (x1, y1) that bows down (positive) or up (negative) by <paramref name="bow"/>.</summary>
    private static PathNode[] Curve(double x0, double y0, double x1, double y1, double bow)
    {
        var reach = (x1 - x0) * 0.3;
        return new[] { new PathNode(x0, y0, 0, 0, reach, bow * 1.33), new PathNode(x1, y1, -reach, bow * 1.33, 0, 0) };
    }

    private static PathNode[] Line(double x0, double y0, double x1, double y1) => new[] { new PathNode(x0, y0), new PathNode(x1, y1) };

    private static FaceVariant Dot(string name, double cx, double cy, double rx, double ry, string fill) => new(name, Ellipse(cx, cy, rx, ry), true, fill, null, 0);
    private static FaceVariant Stroke(string name, PathNode[] nodes, double width) => new(name, nodes, false, null, Ink, width);

    public static IReadOnlyList<FaceSet> Sets { get; } = new[]
    {
        new FaceSet("Eye", true, 40, 48, 0.2, 0.42, 0.16, new[]
        {
            Dot("Dot", 20, 24, 10, 14, Ink),
            Dot("Wide", 20, 24, 14, 19, Ink),
            Dot("Tiny", 20, 24, 6, 8, Ink),
            Stroke("Happy", Curve(5, 30, 35, 30, -20), 6),
            Stroke("Closed", Curve(5, 18, 35, 18, 14), 6),
            Stroke("Flat", Line(6, 24, 34, 24), 6),
            new FaceVariant("Ring", Ellipse(20, 24, 14, 18), true, "#FFFFFF", Ink, 5)
        }),
        new FaceSet("Brow", true, 44, 20, 0.2, 0.28, 0.18, new[]
        {
            Stroke("Neutral", Curve(4, 12, 40, 12, -3), 5),
            Stroke("Raised", Curve(4, 16, 40, 10, -6), 5),
            Stroke("Angry", Line(4, 5, 40, 16), 6),
            Stroke("Sad", Line(4, 16, 40, 5), 6)
        }),
        new FaceSet("Nose", false, 30, 22, 0, 0.55, 0.1, new[]
        {
            new FaceVariant("Cat", new[] { new PathNode(2, 3), new PathNode(28, 3), new PathNode(15, 19, 0, -6, 0, -6) }, true, "#E8909C", null, 0),
            Dot("Dot", 15, 11, 8, 6, Ink),
            Dot("Button", 15, 11, 11, 8, "#E8909C")
        }),
        new FaceSet("Mouth", false, 64, 40, 0, 0.7, 0.28, new[]
        {
            Stroke("Smile", Curve(6, 10, 58, 10, 22), 5),
            new FaceVariant("Grin", new[]
            {
                new PathNode(4, 6, 0, 0, 0, 24), new PathNode(32, 36, -22, 0, 22, 0), new PathNode(60, 6, 0, 24, 0, 0)
            }, true, "#7A2E3A", Ink, 4),
            new FaceVariant("Open", Ellipse(32, 22, 18, 16), true, "#7A2E3A", Ink, 4),
            new FaceVariant("Oh", Ellipse(32, 22, 8, 11), true, "#7A2E3A", Ink, 4),
            Stroke("Flat", Line(10, 20, 54, 20), 5),
            Stroke("Sad", Curve(8, 28, 56, 28, -18), 5),
            Stroke("Smirk", Curve(8, 22, 56, 12, 10), 5)
        }),
        new FaceSet("Cheek", true, 40, 26, 0.3, 0.6, 0.14, new[]
        {
            Dot("Blush", 20, 13, 17, 10, "#F2A5B0"),
            Dot("Round", 20, 13, 11, 11, "#F2A5B0")
        })
    };

    public static FaceSet? Find(string name) => Sets.FirstOrDefault(set => set.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The nodes flipped left to right inside a box of <paramref name="width"/>, for the other side of a pair.</summary>
    public static PathNode[] Mirror(PathNode[] nodes, double width) =>
        nodes.Select(n => n with { X = width - n.X, InX = -n.InX, OutX = -n.OutX }).ToArray();

    /// <summary>
    /// The shapes for a feature placed on a part whose box is (<paramref name="partX"/>, <paramref name="partY"/>, <paramref name="partWidth"/>, <paramref name="partHeight"/>):
    /// one shape per drawing, all in one box, linked to <paramref name="parent"/>. Each side of a pair is its own swap set ("Eye L", "Eye R"); the first drawing
    /// shows and the rest start hidden. Names are unique per drawing ("Mouth Grin") so saved clips can address them.
    /// </summary>
    public static CanvasObject[] Place(FaceSet set, double partX, double partY, double partWidth, double partHeight, Guid? parent, string? group)
    {
        var scale = Math.Max(0.05, partWidth * set.RelativeWidth / set.Width);
        var width = set.Width * scale;
        var height = set.Height * scale;
        var centreY = partY + partHeight * set.AtY;
        var sides = set.Pair ? new[] { (Label: " L", Sign: -1), (Label: " R", Sign: 1) } : new[] { (Label: "", Sign: 0) };
        var result = new List<CanvasObject>();
        foreach (var (label, sign) in sides)
        {
            var centreX = partX + partWidth / 2 + sign * partWidth * set.FromCentreX;
            var swapName = set.Name + label;
            for (var i = 0; i < set.Variants.Length; i++)
            {
                var variant = set.Variants[i];
                var nodes = sign > 0 ? Mirror(variant.Nodes, set.Width) : variant.Nodes;
                result.Add(new CanvasObject(Guid.NewGuid(), ObjectKinds.Shape, centreX - width / 2, centreY - height / 2, width, height,
                    Name: $"{swapName} {variant.Name}", Group: group, Parent: parent, Opacity: i == 0 ? 1 : 0, SwapSet: swapName,
                    Nodes: nodes.Select(n => new PathNode(n.X * scale, n.Y * scale, n.InX * scale, n.InY * scale, n.OutX * scale, n.OutY * scale)).ToArray(),
                    PathClosed: variant.Closed, FillColor: variant.Fill, StrokeColor: variant.Stroke, StrokeWidth: variant.Stroke == null ? 0 : variant.StrokeWidth * scale,
                    SourceWidth: width, SourceHeight: height));
            }
        }
        return result.ToArray();
    }
}
