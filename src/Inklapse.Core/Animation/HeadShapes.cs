using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>A starter head: a closed outline in a 100 × 100 box (stretched by <see cref="Aspect"/> when placed) and a skin colour to fill it with.</summary>
public sealed record HeadShape(string Name, PathNode[] Nodes, double Aspect, string Fill, ShapeLayer[]? Shading = null);

/// <summary>
/// Ready-made heads to hang a face from. Each outline is a few points placed where a face has landmarks (crown, temple, cheekbone, jaw angle, chin)
/// and joined by smooth curves, so dragging one point reshapes the head naturally.
/// </summary>
public static class HeadShapes
{
    private const string Skin = "#F4D2B8";

    public static IReadOnlyList<HeadShape> All { get; } = new[]
    {
        // Female: a softer jaw tapering to a small chin, a high rounded forehead. Male: a wider, squarer jaw and a flatter brow line.
        new HeadShape("Female", Through((50, 0), (80, 4), (95, 22), (98, 44), (93, 64), (80, 84), (64, 97), (50, 100), (36, 97), (20, 84), (7, 64), (2, 44), (5, 22), (20, 4)), 1.22, "#FBDCC6"),
        new HeadShape("Male", Through((50, 0), (82, 3), (96, 20), (99, 48), (98, 72), (89, 90), (70, 99), (50, 100), (30, 99), (11, 90), (2, 72), (1, 48), (4, 20), (18, 3)), 1.3, Skin),
        // Anime heads follow the usual construction: a wide skull circle with the jaw tapering below it. Tapered = a small pointed chin, angular = a squarer jaw,
        // chibi = a big round skull with a very short chin.
        new HeadShape("Anime", Through((50, 0), (78, 5), (95, 22), (100, 42), (96, 60), (86, 76), (72, 90), (60, 98), (50, 100), (40, 98), (28, 90), (14, 76), (4, 60), (0, 42), (5, 22), (22, 5)), 1.12, "#FBDCC6"),
        new HeadShape("Anime angular", Through((50, 0), (80, 5), (96, 24), (100, 44), (98, 66), (90, 84), (76, 96), (62, 100), (38, 100), (24, 96), (10, 84), (2, 66), (0, 44), (4, 24), (20, 5)), 1.2, "#FBDCC6"),
        new HeadShape("Chibi", Through((50, 0), (82, 6), (98, 28), (100, 52), (92, 76), (72, 92), (50, 98), (28, 92), (8, 76), (0, 52), (2, 28), (18, 6)), 0.88, "#FBDCC6"),
        new HeadShape("Adult", Through((50, 0), (79, 4), (94, 24), (96, 48), (90, 70), (76, 88), (60, 98), (50, 100), (40, 98), (24, 88), (10, 70), (4, 48), (6, 24), (21, 4)), 1.32, Skin),
        new HeadShape("Soft", Through((50, 0), (82, 8), (98, 36), (97, 62), (80, 90), (50, 100), (20, 90), (3, 62), (2, 36), (18, 8)), 1.12, Skin),
        new HeadShape("Strong jaw", Through((50, 0), (80, 3), (95, 20), (97, 50), (95, 76), (84, 94), (66, 100), (50, 100), (34, 100), (16, 94), (5, 76), (3, 50), (5, 20), (20, 3)), 1.3, Skin),
        // The common face-shape families, each a short run of editable points.
        new HeadShape("Heart", Through((50, 2), (78, 0), (96, 14), (100, 34), (92, 56), (76, 78), (62, 94), (50, 100), (38, 94), (24, 78), (8, 56), (0, 34), (4, 14), (22, 0)), 1.15, "#FBDCC6"),
        new HeadShape("Diamond", Through((50, 0), (68, 6), (84, 24), (100, 48), (86, 70), (68, 88), (50, 100), (32, 88), (14, 70), (0, 48), (16, 24), (32, 6)), 1.25, Skin),
        new HeadShape("Oblong", Through((50, 0), (78, 4), (92, 18), (96, 45), (94, 72), (82, 92), (62, 100), (38, 100), (18, 92), (6, 72), (4, 45), (8, 18), (22, 4)), 1.5, Skin),
        new HeadShape("Egg", Through((50, 0), (74, 6), (90, 24), (98, 50), (96, 72), (80, 92), (50, 100), (20, 92), (4, 72), (2, 50), (10, 24), (26, 6)), 1.05, "#FBDCC6"),
        new HeadShape("Pear", Through((50, 0), (70, 2), (82, 16), (90, 38), (98, 62), (94, 84), (72, 98), (50, 100), (28, 98), (6, 84), (2, 62), (10, 38), (18, 16), (30, 2)), 1.1, Skin),
        new HeadShape("Round", Through((50, 0), (85, 15), (100, 50), (85, 85), (50, 100), (15, 85), (0, 50), (15, 15)), 1.0, Skin),
        new HeadShape("Oval", Through((50, 0), (85, 15), (100, 50), (85, 85), (50, 100), (15, 85), (0, 50), (15, 15)), 1.28, Skin),
        new HeadShape("Cat", Through(Corner(11, 0), (30, 11), (50, 14), (70, 11), Corner(89, 0), (98, 36), (96, 70), (78, 92), (50, 100), (22, 92), (4, 70), (2, 36)), 0.92, "#E8B96B"),
        new HeadShape("Dog", Through(Corner(4, 10), (22, 2), (50, 0), (78, 2), Corner(96, 10), (100, 46), (92, 76), (70, 96), (50, 100), (30, 96), (8, 76), (0, 46)), 1.0, "#D9B38C")
    };

    // A turned head: the jaw swings toward the side the head faces and the far cheek narrows.
    private static PathNode[] ThreeQuarter(PathNode[] nodes) => nodes.Select(n =>
    {
        var t = n.Y / 100;
        var far = n.X > 50;
        var fx = far ? 0.84 : 0.93;
        var x = 50 + (n.X - 50) * fx - 10 * t * t;
        var skew = -20 * t / 100;
        return new PathNode(x, n.Y, n.InX * fx + n.InY * skew, n.InY, n.OutX * fx + n.OutY * skew, n.OutY);
    }).ToArray();

    // A head turned three-quarters to the left, drawn as a head rather than squeezed from the front one: the near cheek and jaw come forward, the jaw angle turns into
    // a clear corner on that side, and the chin sits toward the way the head faces. squareJaw gives a male jaw a corner at the angle and a broader chin.
    private static PathNode[] QuarterOutline(double chinX, double jawX, double cheekX, bool squareJaw = false)
    {
        Spot jaw = squareJaw ? Corner(jawX, 84) : (jawX, 83);
        var chinLeft = squareJaw ? (chinX - 4, 99) : (chinX - 12, 94);
        var chinRight = squareJaw ? (chinX + 22, 99) : (chinX + 18, 98);
        return Through((46, 0), (72, 4), (91, 18), (98, 40), (96, 62), (85, 80), (68, 93), chinRight, (chinX, 100), chinLeft, jaw, (cheekX, 62), (3, 44), (6, 26), (15, 10), (30, 2));
    }

    // The jaw plane: a line from the ear down to the chin, as drawn on turned heads.
    private static ShapeLayer JawLine(double chinX, double jawX, double cheekX) =>
        new(new[] { new PathNode(cheekX + 14, 54, 0, 0, 1, 9), new PathNode(jawX + 14, 84, -1, -8, 4, 4), new PathNode(chinX + 8, 97, -6, -2, 0, 0) }, false, null, "#27304A", 1.6, 0.45);

    private static readonly IReadOnlyDictionary<string, (double Chin, double Jaw, double Cheek, bool Square)> QuarterHeads = new Dictionary<string, (double, double, double, bool)>
    {
        ["Female"] = (36, 13, 6, false),
        ["Male"] = (32, 8, 3, true),
        ["Anime"] = (32, 14, 6, false),
        ["Adult"] = (34, 11, 5, false),
        ["Chibi"] = (40, 16, 7, false)
    };

    private static PathNode[] Flip(PathNode[] nodes) => nodes.Select(n => n with { X = 100 - n.X, InX = -n.InX, OutX = -n.OutX }).ToArray();

    // Profiles face left: forehead, brow, nose and lip line run down the left edge to the chin; the skull and neck fill the right.
    // A profile facing left, drawn the way a face is built: forehead, brow, the dip at the bridge of the nose, the nose tip, the under-nose corner, upper lip, the
    // mouth line, lower lip, the dip above the chin, the chin and the jaw. The points down the left edge are what make it read as a face turned sideways.
    // nose: how far the tip sticks out (smaller = further); tipY: how high the tip sits; lips: fuller lips stand further out; chin: how far forward (smaller = stronger).
    private static PathNode[] ProfileOutline(double nose, double brow, double chin, double jaw = 95, double tipY = 56, double lips = 0, double sharp = 0) => Through(
        (52, 0), (78, 5), (95, 22), (100, 46), (96, 68), (86, 86), (72, jaw), (46, 98), (chin + 12 + sharp, 97), (chin + 2 + sharp, 90), (chin + 1, 81), (chin - 3 - lips, 75), (chin - 1, 70),
        (chin - 4 - lips, 66), Corner(chin + 2 - lips / 2, tipY + 6), Corner(nose, tipY), (nose + 5, tipY - 9), (brow, 35), (12, 22), (27, 6));

    // The profile varieties: each changes the nose, lips or chin, so the outline itself changes instead of marks being drawn inside it.
    private static IEnumerable<(string Name, PathNode[] Outline, double Aspect, string Fill)> ProfileVarieties()
    {
        yield return ("Upturned", ProfileOutline(4, 9, 12, tipY: 53, lips: 1), 1.15, "#FBDCC6");
        yield return ("Button nose", ProfileOutline(8, 10, 13, tipY: 55), 1.12, "#FBDCC6");
        yield return ("Pointed", ProfileOutline(3, 8, 14, tipY: 57, sharp: 3), 1.2, "#FBDCC6");
        yield return ("Aquiline", ProfileOutline(0, 5, 9, 96, tipY: 58), 1.25, Skin);
        yield return ("Full lips", ProfileOutline(5, 9, 11, lips: 2.5), 1.15, Skin);
        yield return ("Strong chin", ProfileOutline(3, 6, 6, 97), 1.22, Skin);
        yield return ("Receding chin", ProfileOutline(4, 8, 18), 1.18, Skin);
    }

    private static PathNode[] FemaleProfile() => ProfileOutline(5, 9, 12);

    // A male profile: a flatter brow ridge, a longer nose, a squarer jaw and a stronger chin.
    private static PathNode[] MaleProfile() => ProfileOutline(2, 4, 8, 96);

    private static readonly string Shade = "#3B4A7A";

    /// <summary>
    /// A cel-shadow crescent along one side of an outline: the outline's points on that side from <paramref name="fromY"/> to <paramref name="toY"/>, and a curve
    /// pulled in from them by up to <paramref name="depth"/>. It is filled with a translucent blue-grey, so it works over any skin color.
    /// </summary>
    private static ShapeLayer? Crescent(PathNode[] outline, bool right, double fromY, double toY, double depth)
    {
        var run = outline.Where(n => (right ? n.X > 55 : n.X < 45) && n.Y >= fromY && n.Y <= toY).OrderBy(n => n.Y).ToList();
        if (run.Count < 3) return null;
        var spots = new List<Spot>();
        for (var i = 0; i < run.Count; i++) spots.Add(i == 0 || i == run.Count - 1 ? Corner(run[i].X, run[i].Y) : (run[i].X, run[i].Y));
        for (var i = run.Count - 2; i >= 1; i--)
        {
            var amount = depth * Math.Sin(Math.PI * i / (run.Count - 1));
            spots.Add((run[i].X + (right ? -amount : amount), run[i].Y));
        }
        return new ShapeLayer(Through(spots.ToArray()), true, Shade, null, 0, 0.2);
    }

    private static ShapeLayer[]? Shading(PathNode[] outline, bool farOnRight, double depth) =>
        Crescent(outline, farOnRight, 14, 92, depth) is { } layer ? new[] { layer } : null;

    private static PathNode[] Profile() => ProfileOutline(8, 10, 13);

    /// <summary>Heads for a view: the front heads turned three-quarters, or side profiles. Names read "Anime 3/4 Left".</summary>
    public static IReadOnlyList<HeadShape> ForView(string view)
    {
        if (view == FaceViews.Front || !FaceViews.All.Contains(view)) return All;
        var right = FaceViews.FacesRight(view);
        if (FaceViews.IsThreeQuarter(view))
            return All.Select(shape =>
            {
                if (QuarterHeads.TryGetValue(shape.Name, out var drawn))
                {
                    var outline = QuarterOutline(drawn.Chin, drawn.Jaw, drawn.Cheek, drawn.Square);
                    var jawLine = JawLine(drawn.Chin, drawn.Jaw, drawn.Cheek);
                    if (right) { outline = Flip(outline); jawLine = jawLine with { Nodes = Flip(jawLine.Nodes) }; }
                    return new HeadShape($"{shape.Name} {view}", outline, shape.Aspect, shape.Fill, (Shading(outline, !right, 13) ?? Array.Empty<ShapeLayer>()).Append(jawLine).ToArray());
                }
                var turned = right ? Flip(ThreeQuarter(shape.Nodes)) : ThreeQuarter(shape.Nodes);
                return new HeadShape($"{shape.Name} {view}", turned, shape.Aspect, shape.Fill, Shading(turned, !right, 13));
            }).ToArray();
        PathNode[] Facing(PathNode[] outline) => right ? Flip(outline) : outline;
        HeadShape Side(string name, PathNode[] outline, double aspect, string fill) =>
            new($"{name} {view}", Facing(outline), aspect, fill, Shading(Facing(outline), !right, 16));
        return new[]
        {
            Side("Female", FemaleProfile(), 1.15, "#FBDCC6"),
            Side("Male", MaleProfile(), 1.22, Skin),
            Side("Anime", Profile(), 1.1, "#FBDCC6"),
            Side("Adult", Profile(), 1.25, Skin),
            Side("Chibi", Profile(), 0.95, "#FBDCC6")
        }.Concat(ProfileVarieties().Select(variety => Side(variety.Name, variety.Outline, variety.Aspect, variety.Fill))).ToArray();
    }

    /// <summary>
    /// The head shape an outline came from (so a turned copy keeps the same family): the one whose points sit closest to these, with the same number of points
    /// and a similar height-to-width. Null when it was reshaped too much to tell.
    /// </summary>
    public static HeadShape? Recognise(PathNode[] outline, double aspect)
    {
        if (outline.Length < 3) return null;
        var minX = outline.Min(n => n.X); var maxX = outline.Max(n => n.X); var minY = outline.Min(n => n.Y); var maxY = outline.Max(n => n.Y);
        if (maxX - minX < 1 || maxY - minY < 1) return null;
        var best = (Shape: (HeadShape?)null, Distance: double.MaxValue);
        foreach (var shape in FaceViews.All.SelectMany(ForView))
        {
            if (shape.Nodes.Length != outline.Length) continue;
            var sx = shape.Nodes.Min(n => n.X); var sw = shape.Nodes.Max(n => n.X) - sx;
            var sy = shape.Nodes.Min(n => n.Y); var sh = shape.Nodes.Max(n => n.Y) - sy;
            var distance = Math.Abs(shape.Aspect - aspect);
            for (var i = 0; i < outline.Length; i++)
            {
                var dx = (outline[i].X - minX) / (maxX - minX) - (shape.Nodes[i].X - sx) / sw;
                var dy = (outline[i].Y - minY) / (maxY - minY) - (shape.Nodes[i].Y - sy) / sh;
                distance += (dx * dx + dy * dy) / outline.Length * 10;
            }
            if (distance < best.Distance) best = (shape, distance);
        }
        return best.Distance < 0.5 ? best.Shape : null;
    }

    /// <summary>The name of a head shape without its view ("Female 3/4 Left" is "Female").</summary>
    public static string Family(HeadShape shape) =>
        FaceViews.All.Skip(1).FirstOrDefault(view => shape.Name.EndsWith(" " + view, StringComparison.Ordinal)) is { } view ? shape.Name[..^(view.Length + 1)] : shape.Name;

    public static HeadShape Find(string name) =>
        All.FirstOrDefault(shape => shape.Name == name) ?? FaceViews.All.Skip(1).SelectMany(ForView).FirstOrDefault(shape => shape.Name == name) ?? All[0];

    internal readonly record struct Spot(double X, double Y, bool Corner)
    {
        public static implicit operator Spot((double X, double Y) point) => new(point.X, point.Y, false);
    }

    internal static Spot Corner(double x, double y) => new(x, y, true);

    /// <summary>A closed smooth outline through the points (Catmull-Rom as Bézier handles); corner points keep a sharp turn.</summary>
    internal static PathNode[] Through(params Spot[] points)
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
