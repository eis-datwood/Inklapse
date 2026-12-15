using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>One drawing of a face part (an open mouth, a happy eye): path nodes in a box, and how it is painted.</summary>
public sealed record FaceVariant(string Name, PathNode[] Nodes, bool Closed, string? Fill, string? Stroke, double StrokeWidth, ShapeLayer[]? Layers = null);

/// <summary>
/// A feature of a face with several drawings to swap between. A pair (eyes, brows, cheeks) is placed twice, mirrored. <c>Width</c> and <c>Height</c> are the box
/// each drawing is made in (<c>Style</c> groups sets that match, such as Human, Anime or Cat); <c>FromCentreX</c>, <c>AtY</c> and <c>RelativeWidth</c> say where it sits on the part it is placed on (fractions of that part's box).
/// </summary>
public sealed record FaceSet(string Name, bool Pair, double Width, double Height, double FromCentreX, double AtY, double RelativeWidth, FaceVariant[] Variants, string Style = "Cartoon", bool Behind = false,
    double Shift = 0, double FarScale = 1, bool FarIsLeft = false, string View = "Front", double Look = 0,
    bool Swappable = true);

/// <summary>A starter library of eyes, brows, noses and mouths that drop onto a head as swap sets, ready to cut between.</summary>
public static partial class FaceParts
{
    private const string Ink = "#27304A";
    private const double Kappa = 0.5523;

    public static PathNode[] Ellipse(double cx, double cy, double rx, double ry) => new[]
    {
        new PathNode(cx, cy - ry, -Kappa * rx, 0, Kappa * rx, 0),
        new PathNode(cx + rx, cy, 0, -Kappa * ry, 0, Kappa * ry),
        new PathNode(cx, cy + ry, Kappa * rx, 0, -Kappa * rx, 0),
        new PathNode(cx - rx, cy, 0, Kappa * ry, 0, -Kappa * ry)
    };

    /// <summary>A curved line from (x0, y0) to (x1, y1) that bows down (positive) or up (negative) by <paramref name="bow"/>.</summary>
    internal static PathNode[] Curve(double x0, double y0, double x1, double y1, double bow)
    {
        var reach = (x1 - x0) * 0.3;
        return new[] { new PathNode(x0, y0, 0, 0, reach, bow * 1.33), new PathNode(x1, y1, -reach, bow * 1.33, 0, 0) };
    }

    internal static PathNode[] Line(double x0, double y0, double x1, double y1) => new[] { new PathNode(x0, y0), new PathNode(x1, y1) };

    /// <summary>A closed almond (an eye opening) from x0 to x1 about the line y = ym, <paramref name="up"/> high at the top and <paramref name="down"/> at the bottom.</summary>
    internal static PathNode[] Almond(double x0, double x1, double ym, double up, double down)
    {
        var reach = (x1 - x0) * 0.28;
        return new[] { new PathNode(x0, ym, reach, down, reach, -up), new PathNode(x1, ym, -reach, -up, -reach, down) };
    }

    /// <summary>A D shape (flat top, rounded bottom), used for open mouths.</summary>
    internal static PathNode[] DShape(double x0, double x1, double top, double bottom) => new[]
    {
        new PathNode(x0, top, 0, 0, 0, (bottom - top) * 0.7),
        new PathNode((x0 + x1) / 2, bottom, -(x1 - x0) * 0.35, 0, (x1 - x0) * 0.35, 0),
        new PathNode(x1, top, 0, (bottom - top) * 0.7, 0, 0)
    };

    private static FaceVariant Fill(string name, PathNode[] nodes, string fill, string? stroke = Ink, double width = 3) => new(name, nodes, true, fill, stroke, stroke == null ? 0 : width);

    private static FaceVariant Dot(string name, double cx, double cy, double rx, double ry, string fill) => new(name, Ellipse(cx, cy, rx, ry), true, fill, null, 0);
    private static FaceVariant Stroke(string name, PathNode[] nodes, double width) => new(name, nodes, false, null, Ink, width);

    public static IReadOnlyList<FaceSet> Sets { get; } = DetailedFaces.Sets.Concat(FaceBuilds.Sets).Concat(BasicSets()).Concat(HairAndBody.Sets).ToArray();

    private static FaceSet[] BasicSets() => new[]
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
        }),

        // ---- Human ----
        new FaceSet("Eye", true, 44, 30, 0.2, 0.42, 0.17, new[]
        {
            Fill("Open", Almond(3, 41, 15, 16, 12), "#FFFFFF"),
            Fill("Wide", Almond(3, 41, 15, 17, 14), "#FFFFFF"),
            Fill("Half", Almond(3, 41, 15, 4, 11), "#FFFFFF"),
            Fill("Squint", Almond(3, 41, 15, 5, 5), "#FFFFFF"),
            Stroke("Closed", Curve(4, 12, 40, 12, 10), 3)
        }, "Human"),
        new FaceSet("Pupil", true, 22, 22, 0.2, 0.42, 0.09, new[]
        {
            Dot("Round", 11, 11, 9, 9, Ink),
            Dot("Small", 11, 11, 5, 5, Ink),
            Dot("Blue", 11, 11, 9.5, 9.5, "#5B8DB8"),
            Dot("Green", 11, 11, 9.5, 9.5, "#5E9B6B"),
            Dot("Brown", 11, 11, 9.5, 9.5, "#7A5234")
        }, "Human"),
        new FaceSet("Brow", true, 48, 22, 0.2, 0.27, 0.19, new[]
        {
            Stroke("Neutral", Curve(4, 12, 44, 12, -6), 5),
            Stroke("Raised", Curve(4, 17, 44, 11, -7), 5),
            Stroke("Angry", Line(4, 6, 44, 18), 6),
            Stroke("Sad", Line(4, 18, 44, 6), 6),
            Stroke("Flat", Line(4, 12, 44, 12), 5)
        }, "Human"),
        new FaceSet("Nose", false, 30, 28, 0, 0.56, 0.09, new[]
        {
            Stroke("Soft", new[] { new PathNode(15, 3), new PathNode(12, 18), new PathNode(18, 23) }, 3),
            Stroke("Nostrils", Curve(5, 14, 25, 14, 8), 3),
            Dot("Round", 15, 14, 10, 8, "#E6A58F")
        }, "Human"),
        new FaceSet("Mouth", false, 64, 40, 0, 0.72, 0.27, new[]
        {
            Stroke("Neutral", Curve(8, 18, 56, 18, 3), 4),
            Stroke("Smile", Curve(8, 12, 56, 12, 16), 4),
            Stroke("Frown", Curve(8, 28, 56, 28, -14), 4),
            Fill("Lips", new[]
            {
                new PathNode(4, 18, 0, 0, 8, -8), new PathNode(32, 10, -12, 0, 12, 0), new PathNode(60, 18, -8, -8, -8, 8),
                new PathNode(32, 30, 16, 0, -16, 0), new PathNode(4, 18, 8, 8, 0, 0)
            }, "#C96A6A"),
            Fill("Open", Ellipse(32, 22, 16, 12), "#7A2E3A"),
            Fill("Teeth", DShape(6, 58, 10, 32), "#FFFFFF"),
            Fill("Oh", Ellipse(32, 22, 8, 10), "#7A2E3A")
        }, "Human"),

        // ---- Anime ----
        new FaceSet("Eye", true, 44, 52, 0.2, 0.43, 0.18, new[]
        {
            Fill("Open", Ellipse(22, 26, 17, 23), "#4A5FA8", Ink, 4),
            Fill("Soft", Ellipse(22, 26, 19, 21), "#7A5CB8", Ink, 4),
            Stroke("Happy", Curve(5, 34, 39, 34, -26), 6),
            Stroke("Closed", Curve(5, 20, 39, 20, 12), 6),
            Fill("Determined", DShape(4, 40, 18, 46), "#4A5FA8", Ink, 4)
        }, "Anime"),
        new FaceSet("Glint", true, 24, 24, 0.2, 0.38, 0.06, new[]
        {
            Dot("Dot", 12, 12, 6, 6, "#FFFFFF"),
            Dot("Big", 12, 12, 9, 9, "#FFFFFF")
        }, "Anime"),
        new FaceSet("Brow", true, 44, 16, 0.2, 0.28, 0.18, new[]
        {
            Stroke("Neutral", Curve(4, 9, 40, 9, -3), 3),
            Stroke("Raised", Curve(4, 12, 40, 7, -5), 3),
            Stroke("Angry", Line(4, 4, 40, 12), 4),
            Stroke("Sad", Line(4, 12, 40, 4), 4)
        }, "Anime"),
        new FaceSet("Nose", false, 16, 12, 0, 0.58, 0.04, new[]
        {
            Dot("Dot", 8, 6, 3, 2.5, "#B5736B"),
            Stroke("Dash", Line(3, 6, 13, 6), 2)
        }, "Anime"),
        new FaceSet("Mouth", false, 48, 36, 0, 0.7, 0.2, new[]
        {
            Stroke("Smile", Curve(8, 12, 40, 12, 12), 4),
            Fill("Open", DShape(6, 42, 8, 28), "#C96A6A", Ink, 3),
            Stroke("Cat", new[]
            {
                new PathNode(4, 10, 0, 0, 2, 6), new PathNode(14, 22, -5, 0, 5, 0), new PathNode(24, 10, -3, 6, 3, 6),
                new PathNode(34, 22, -5, 0, 5, 0), new PathNode(44, 10, -2, 6, 0, 0)
            }, 3),
            Fill("Tiny O", Ellipse(24, 18, 5, 7), "#C96A6A", Ink, 3),
            Stroke("Flat", Line(14, 18, 34, 18), 4),
            Stroke("Smirk", Curve(8, 20, 40, 12, 6), 4)
        }, "Anime"),

        // ---- Cat ----
        new FaceSet("Eye", true, 44, 34, 0.2, 0.42, 0.17, new[]
        {
            Fill("Open", Almond(3, 41, 17, 18, 15), "#E3D24F"),
            Fill("Sleepy", Almond(3, 41, 17, 5, 12), "#E3D24F"),
            Fill("Narrow", Almond(3, 41, 17, 7, 7), "#E3D24F"),
            Stroke("Happy", Curve(4, 22, 40, 22, -14), 4),
            Stroke("Closed", Curve(4, 14, 40, 14, 10), 4)
        }, "Cat"),
        new FaceSet("Whiskers", true, 48, 34, 0.27, 0.64, 0.22, new[]
        {
            Stroke("Straight", new[] { new PathNode(46, 16), new PathNode(2, 6), new PathNode(46, 16), new PathNode(2, 16), new PathNode(46, 16), new PathNode(2, 26) }, 2.5),
            Stroke("Drooping", new[] { new PathNode(46, 14), new PathNode(2, 10), new PathNode(46, 14), new PathNode(2, 20), new PathNode(46, 14), new PathNode(2, 30) }, 2.5),
            Stroke("Perked", new[] { new PathNode(46, 18), new PathNode(2, 24), new PathNode(46, 18), new PathNode(2, 14), new PathNode(46, 18), new PathNode(2, 4) }, 2.5)
        }, "Cat"),

        // ---- Dog ----
        new FaceSet("Eye", true, 36, 36, 0.2, 0.42, 0.14, new[]
        {
            Dot("Round", 18, 18, 13, 14, Ink),
            Fill("Soft", Ellipse(18, 18, 15, 15), "#FFFFFF"),
            Stroke("Happy", Curve(5, 24, 31, 24, -16), 4),
            Stroke("Closed", Curve(5, 14, 31, 14, 10), 4)
        }, "Dog"),
        new FaceSet("Brow", true, 24, 16, 0.2, 0.26, 0.12, new[]
        {
            Dot("Spot", 12, 8, 6, 5, "#C9A27A"),
            Dot("Big spot", 12, 8, 10, 7, "#C9A27A")
        }, "Dog"),
        new FaceSet("Nose", false, 40, 30, 0, 0.55, 0.13, new[]
        {
            Dot("Oval", 20, 14, 17, 11, Ink),
            Fill("Triangle", new[] { new PathNode(5, 6), new PathNode(35, 6), new PathNode(20, 25) }, Ink, Ink, 5)
        }, "Dog"),
        new FaceSet("Mouth", false, 64, 44, 0, 0.72, 0.26, new[]
        {
            Stroke("Cat", new[]
            {
                new PathNode(6, 10, 0, 0, 3, 8), new PathNode(19, 24, -6, 0, 6, 0), new PathNode(32, 10, -3, 8, 3, 8),
                new PathNode(45, 24, -6, 0, 6, 0), new PathNode(58, 10, -3, 8, 0, 0)
            }, 3),
            Fill("Open", DShape(8, 56, 8, 36), "#7A2E3A"),
            Fill("Tongue", DShape(10, 54, 8, 38), "#E58A9B"),
            Stroke("Big smile", Curve(6, 12, 58, 12, 20), 4),
            Stroke("Flat", Line(10, 20, 54, 20), 4)
        }, "Animal"),

        // ---- Others ----
        new FaceSet("Nose", false, 36, 26, 0, 0.56, 0.12, new[]
        {
            Fill("Snout", Ellipse(18, 13, 15, 10), "#F4A6B5", "#D77A8E", 2)
        }, "Pig"),
        new FaceSet("Pupil", true, 22, 22, 0.2, 0.42, 0.09, new[]
        {
            Dot("Round", 11, 11, 9, 9, Ink),
            Dot("Slit", 11, 11, 2.8, 10, Ink),
            Dot("Horizontal", 11, 11, 10, 3.2, Ink),
            Dot("Big", 11, 11, 10.5, 10.5, Ink)
        }, "Animal")
    };

    /// <summary>Animal styles that share the Animal mouths and pupils when they have none of their own.</summary>
    private static readonly string[] AnimalStyles = { "Cat", "Dog", "Pig", "Detailed Cat" };

    private static FaceSet? InStyle(string name, string style) =>
        Sets.FirstOrDefault(set => set.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && set.Style.Equals(style, StringComparison.OrdinalIgnoreCase))
        ?? (AnimalStyles.Contains(style, StringComparer.OrdinalIgnoreCase) ? InStyle(name, "Animal") : null)
        ?? (style.Equals("Shared", StringComparison.OrdinalIgnoreCase) ? null : InStyle(name, "Shared"));

    /// <summary>The set for a feature in a style, or (when <paramref name="style"/> is null or has no such feature) the first of that feature.</summary>
    public static FaceSet? Find(string name, string? style = null) =>
        (style == null ? null : InStyle(name, style)) ?? Sets.FirstOrDefault(set => set.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The set for a feature in a style as drawn and placed in a view (see <see cref="FaceViews"/>).</summary>
    public static FaceSet? Find(string name, string? style, string view) => Find(name, style) is { } set ? FaceViews.Apply(set, view) : null;

    /// <summary>True when the style has this feature (its own, or the shared animal one).</summary>
    public static bool Has(string name, string style) => InStyle(name, style) != null;

    /// <summary>The styles, in the order they are first defined.</summary>
    public static IReadOnlyList<string> Styles => Sets.Select(set => set.Style).Where(style => style is not ("Animal" or "Shared")).Distinct().ToList();

    /// <summary>The features (Eye, Brow, ...), in the order they are first defined.</summary>
    public static IReadOnlyList<string> Features => Sets.Select(set => set.Name).Distinct().ToList();

    /// <summary>The name for both sides of a feature ("Eyes"); names that already end in s stay as they are.</summary>
    public static string Plural(string feature) => feature.EndsWith('s') || feature is "Nose" or "Mouth" or "Hair" or "Fringe" or "Neck" ? feature : feature + "s";

    /// <summary>The nodes flipped left to right inside a box of <paramref name="width"/>, for the other side of a pair.</summary>
    public static PathNode[] Mirror(PathNode[] nodes, double width) =>
        nodes.Select(n => n with { X = width - n.X, InX = -n.InX, OutX = -n.OutX }).ToArray();

    /// <summary>Where a feature sits by default on a part: the click point for it (the left side of a pair), the centre line and the feature's width on the page.</summary>
    public static (double X, double Y, double CentreLine, double Width) DefaultSpot(FaceSet set, double partX, double partY, double partWidth, double partHeight)
    {
        var line = partX + partWidth / 2;
        line += partWidth * set.Shift;
        return (set.Pair ? line - partWidth * set.FromCentreX : line, partY + partHeight * set.AtY, line, partWidth * set.RelativeWidth);
    }

    /// <summary>The shapes for a feature placed at its default spot on a part. See <see cref="PlaceAt"/>.</summary>
    public static CanvasObject[] Place(FaceSet set, double partX, double partY, double partWidth, double partHeight, Guid? parent, string? group)
    {
        var spot = DefaultSpot(set, partX, partY, partWidth, partHeight);
        return PlaceAt(set, spot.Width, spot.X, spot.Y, spot.CentreLine, parent, group);
    }

    /// <summary>
    /// The shapes for a feature centred on (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> wide on the page, linked to <paramref name="parent"/>.
    /// One shape per drawing, all in one box; the first drawing shows and the rest start hidden. Names are unique per drawing ("Mouth Grin") so saved clips can
    /// address them. A pair is placed at the point and mirrored across <paramref name="centreLine"/>; each side is its own swap set ("Eye L", "Eye R"),
    /// and both hang from a hidden anchor named after the feature ("Eyes") so the pair moves, turns and animates as one.
    /// </summary>
    public static CanvasObject[] PlaceAt(FaceSet set, double width, double x, double y, double centreLine, Guid? parent, string? group, int first = 0)
    {
        // Saved projects need every object at least 10 x 10, so a drawing is never scaled below that.
        var scale = Math.Max(Math.Max(0.05, width / set.Width), 10.0 / Math.Min(set.Width, set.Height));
        var boxWidth = set.Width * scale;
        var boxHeight = set.Height * scale;
        var result = new List<CanvasObject>();
        Guid? holder = parent;
        var sides = new[] { (Label: "", X: x, Mirrored: false, Factor: 1.0) };
        if (set.Pair)
        {
            var left = x <= centreLine;
            var other = 2 * centreLine - x;
            // The far side of a turned head is narrower (never below the 10-wide minimum a saved shape needs).
            double Narrow(double factor) => Math.Max(factor, 10.0 / (set.Width * scale));
            sides = new[]
            {
                (Label: " L", X: left ? x : other, Mirrored: false, Factor: set.FarIsLeft ? Narrow(set.FarScale) : 1.0),
                (Label: " R", X: left ? other : x, Mirrored: true, Factor: set.FarIsLeft ? 1.0 : Narrow(set.FarScale))
            };
            var span = Math.Abs(other - x);
            // Saved projects need every object to be at least 10 x 10, so the thin anchor line sits in a 10-high box.
            var anchorWidth = Math.Max(10, span + 4);
            var anchor = new CanvasObject(Guid.NewGuid(), ObjectKinds.Shape, centreLine - anchorWidth / 2, y - 5, anchorWidth, 10, Name: Plural(set.Name), Group: group, Parent: parent,
                Nodes: new[] { new PathNode(anchorWidth / 2 - span / 2, 5), new PathNode(anchorWidth / 2 + span / 2, 5) }, FillColor: null, StrokeColor: Ink, StrokeWidth: 1, SourceWidth: anchorWidth, SourceHeight: 10, Hidden: true);
            result.Add(anchor);
            holder = anchor.Id;
        }
        foreach (var (label, centreX, mirrored, factor) in sides)
        {
            var sideWidth = boxWidth * factor;
            PathNode Fit(PathNode n) => new(n.X * scale * factor, n.Y * scale, n.InX * scale * factor, n.InY * scale, n.OutX * scale * factor, n.OutY * scale);
            var swapName = set.Name + label;
            for (var i = 0; i < set.Variants.Length; i++)
            {
                // Hair, ears and necks are not cut between while animating, so only the drawing picked is placed.
                if (!set.Swappable && i != first) continue;
                var variant = set.Variants[i];
                var nodes = mirrored ? Mirror(variant.Nodes, set.Width) : variant.Nodes;
                result.Add(new CanvasObject(Guid.NewGuid(), ObjectKinds.Shape, centreX - sideWidth / 2, y - boxHeight / 2, sideWidth, boxHeight,
                    Name: $"{swapName} {(set.Style == "Cartoon" ? "" : set.Style + " ")}{variant.Name}", Group: group, Parent: holder, Opacity: i == first ? 1 : 0, SwapSet: swapName,
                    Nodes: nodes.Select(Fit).ToArray(),
                    PathClosed: variant.Closed, FillColor: variant.Fill, StrokeColor: variant.Stroke, StrokeWidth: variant.Stroke == null ? 0 : variant.StrokeWidth * scale,
                    SourceWidth: sideWidth, SourceHeight: boxHeight,
                    Layers: variant.Layers?.Select(layer => layer with
                    {
                        Nodes = (mirrored ? Mirror(layer.Nodes, set.Width) : layer.Nodes)
                            // Irises, pupils and highlights (filled layers) slide toward where a turned head is looking; lids and lashes stay put.
                            .Select(n => set.Look != 0 && layer.Fill != null && layer.Stroke == null ? n with { X = n.X + set.Look * set.Width } : n).Select(Fit).ToArray(),
                        StrokeWidth = layer.StrokeWidth * scale
                    }).ToArray()));
            }
        }
        return result.ToArray();
    }
}
