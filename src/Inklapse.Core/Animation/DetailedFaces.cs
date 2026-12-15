using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// The detailed face drawings: each is one shape with several painted layers (the white of an eye, its iris in two tones, a pupil, highlights, lashes),
/// drawn in a box and scaled to the head. Everything here was drawn for Inklapse.
/// </summary>
internal static class DetailedFaces
{
    private const string Lash = "#1B1E33";
    private const string BrowDark = "#4B3A3A";

    private static PathNode[] Ell(double cx, double cy, double rx, double ry) => FaceParts.Ellipse(cx, cy, rx, ry);
    private static ShapeLayer Fill(PathNode[] nodes, string colour, double opacity = 1) => new(nodes, true, colour, null, 0, opacity);
    private static ShapeLayer Stroke(PathNode[] nodes, string colour, double width, double opacity = 1) => new(nodes, false, null, colour, width, opacity);
    private static ShapeLayer Ring(PathNode[] nodes, string colour, double width, double opacity = 1) => new(nodes, true, null, colour, width, opacity);
    private static PathNode[] Seg(double x0, double y0, double x1, double y1) => new[] { new PathNode(x0, y0), new PathNode(x1, y1) };

    /// <summary>The upper edge of an almond from x0 to x1 about ym: an open path, to draw as the lid line.</summary>
    private static PathNode[] LidTop(double x0, double x1, double ym, double up)
    {
        var reach = (x1 - x0) * 0.28;
        return new[] { new PathNode(x0, ym, 0, 0, reach, -up), new PathNode(x1, ym, -reach, -up, 0, 0) };
    }

    private static PathNode[] LidBottom(double x0, double x1, double ym, double down)
    {
        var reach = (x1 - x0) * 0.28;
        return new[] { new PathNode(x0, ym, 0, 0, reach, down), new PathNode(x1, ym, -reach, down, 0, 0) };
    }

    /// <summary>A four-point sparkle star.</summary>
    private static PathNode[] Star(double cx, double cy, double s)
    {
        var k = s * 0.22;
        return new[]
        {
            new PathNode(cx, cy - s), new PathNode(cx + k, cy - k), new PathNode(cx + s, cy), new PathNode(cx + k, cy + k),
            new PathNode(cx, cy + s), new PathNode(cx - k, cy + k), new PathNode(cx - s, cy), new PathNode(cx - k, cy - k)
        };
    }

    /// <summary>A tapered brow: pointed at both ends, arched by <paramref name="arch"/> and <paramref name="thick"/> deep in the middle.</summary>
    private static PathNode[] Brow(double x0, double y0, double x1, double y1, double arch, double thick)
    {
        var dx = (x1 - x0) / 2;
        var xm = (x0 + x1) / 2;
        var ym = (y0 + y1) / 2;
        return new[]
        {
            new PathNode(x0, y0, dx * 0.35, thick * 0.2, dx * 0.35, -arch * 0.9),
            new PathNode(xm, ym - arch - thick / 2, -dx * 0.5, 0, dx * 0.5, 0),
            new PathNode(x1, y1, -dx * 0.35, -arch * 0.9, -dx * 0.35, thick * 0.2),
            new PathNode(xm, ym - arch * 0.6 + thick / 2, dx * 0.5, 0, -dx * 0.5, 0)
        };
    }

    // ---- Anime eyes: a 60 x 64 box ----

    private static FaceVariant AnimeEye(string name, string deep, string mid, string glow, bool sparkle = false)
    {
        var layers = new List<ShapeLayer>
        {
            Fill(Ell(30, 36, 17, 22), deep),
            Fill(Ell(30, 44, 13.5, 13), mid),
            Fill(Ell(30, 50, 8, 5.5), glow, 0.75),
            Fill(Ell(30, 34, 7, 10), "#10142B"),
            Fill(Ell(23.5, 25, 5.2, 6.2), "#FFFFFF")
        };
        if (sparkle)
        {
            layers.Add(Fill(Star(37, 45, 5.5), "#FFFFFF"));
            layers.Add(Fill(Star(22, 42, 3), "#FFFFFF", 0.9));
        }
        else layers.Add(Fill(Ell(37, 46, 2.4, 2.4), "#FFFFFF", 0.9));
        layers.Add(Stroke(FaceParts.Curve(11, 50, 49, 50, 9), "#6A6F94", 1.4, 0.55));
        layers.Add(Stroke(new[] { new PathNode(7, 29, 0, 0, 1, -13), new PathNode(30, 6.5, -13, 0, 13, 0), new PathNode(53, 31, 0, -14, 0, 0) }, Lash, 5.5));
        layers.Add(Stroke(Seg(8, 27.5, 2.5, 22), Lash, 4));
        return new FaceVariant(name, Ell(30, 34, 22, 27), true, "#FFFFFF", null, 0, layers.ToArray());
    }

    private static FaceVariant AnimeSurprised() => new("Surprised", Ell(30, 34, 24, 29), true, "#FFFFFF", "#C9CCE0", 1.4, new[]
    {
        Fill(Ell(30, 34, 12.5, 14), "#2B4A8F"),
        Fill(Ell(30, 39, 9.5, 8.5), "#4F86D6"),
        Fill(Ell(30, 34, 5, 6.5), "#10142B"),
        Fill(Ell(26, 28, 4, 4.6), "#FFFFFF"),
        Fill(Ell(35, 40, 1.8, 1.8), "#FFFFFF", 0.9),
        Stroke(new[] { new PathNode(5, 30, 0, 0, 1, -17), new PathNode(30, 4.5, -15, 0, 15, 0), new PathNode(55, 32, 0, -18, 0, 0) }, Lash, 5),
        Stroke(Seg(6, 28, 1, 23), Lash, 3.5)
    });

    private static FaceVariant AnimeHalf() => new("Sleepy", FaceParts.DShape(8, 52, 22, 60), true, "#FFFFFF", null, 0, new[]
    {
        Fill(FaceParts.DShape(14, 46, 24, 58), "#2B4A8F"),
        Fill(Ell(30, 47, 10, 8), "#4F86D6"),
        Fill(Ell(30, 40, 6, 8), "#10142B"),
        Fill(Ell(24, 33, 4, 3.4), "#FFFFFF"),
        Stroke(Seg(4, 22, 56, 22), Lash, 6.5),
        Stroke(Seg(6, 21, 2, 17), Lash, 4)
    });

    private static FaceVariant AnimeHappy() => new("Happy", FaceParts.Curve(6, 42, 54, 42, -32), false, null, Lash, 6.5, new[]
    {
        Stroke(Seg(7, 41, 2, 36), Lash, 4)
    });

    private static FaceVariant AnimeClosed() => new("Closed", FaceParts.Curve(6, 24, 54, 24, 13), false, null, Lash, 6, new[]
    {
        Stroke(Seg(9, 28, 4, 34), Lash, 3.5),
        Stroke(Seg(17, 31, 13, 37), Lash, 3)
    });

    private static FaceVariant AnimeAngry() => new("Determined", new[]
    {
        new PathNode(6, 18, 0, 16, 0, 0), new PathNode(54, 34, 0, 0, 0, 16), new PathNode(30, 60, 14, 0, -14, 0)
    }, true, "#FFFFFF", null, 0, new[]
    {
        Fill(Ell(30, 42, 13, 15), "#2B4A8F"),
        Fill(Ell(30, 48, 10, 8.5), "#4F86D6"),
        Fill(Ell(30, 40, 6, 8), "#10142B"),
        Fill(Ell(25, 35, 4, 4.5), "#FFFFFF"),
        Stroke(Seg(6, 18, 54, 34), Lash, 6),
        Stroke(Seg(7, 17, 1.5, 12), Lash, 4)
    });

    // ---- Human eyes: a 64 x 40 box ----

    private static FaceVariant HumanEye(string name, string deep, string mid, double up = 15, double down = 11, double iris = 9)
    {
        var layers = new List<ShapeLayer>
        {
            Fill(Ell(32, 20, iris, iris), deep),
            Fill(Ell(32, 22, iris * 0.72, iris * 0.66), mid),
            Fill(Ell(32, 20.5, iris * 0.38, iris * 0.38), "#101018"),
            Fill(Ell(28.5, 16.5, 2.2, 2.2), "#FFFFFF"),
            Fill(Ell(36, 24, 1.1, 1.1), "#FFFFFF", 0.8),
            Fill(Ell(58.5, 21, 2.2, 2.6), "#E8A9A0", 0.8),
            Stroke(LidBottom(3, 61, 21, down), "#7B5E57", 1.4, 0.7),
            Stroke(FaceParts.Curve(10, 8, 54, 8, -4), "#8A6A60", 1.4, 0.6),
            Stroke(LidTop(3, 61, 21, up), "#2E2326", 4),
            Stroke(Seg(4, 20, 0.5, 17), "#2E2326", 2.8)
        };
        return new FaceVariant(name, FaceParts.Almond(3, 61, 21, up, down), true, "#FBF7F4", null, 0, layers.ToArray());
    }

    private static FaceVariant HumanHalf() => new("Half", FaceParts.Almond(3, 61, 21, 5, 11), true, "#FBF7F4", null, 0, new[]
    {
        Fill(FaceParts.DShape(23.5, 40.5, 18, 28), "#2F5B86"),
        Fill(Ell(32, 25, 5, 3.4), "#6FA8D6"),
        Fill(Ell(32, 23, 3, 3.2), "#101018"),
        Fill(Ell(28.5, 21.5, 1.8, 1.6), "#FFFFFF"),
        Stroke(LidBottom(3, 61, 21, 11), "#7B5E57", 1.4, 0.7),
        Stroke(LidTop(3, 61, 21, 5), "#2E2326", 4.5),
        Stroke(Seg(4, 20, 0.5, 17), "#2E2326", 2.8)
    });

    private static FaceVariant HumanClosed() => new("Closed", FaceParts.Curve(4, 18, 60, 18, 11), false, null, "#2E2326", 3.6, new[]
    {
        Stroke(Seg(6, 21, 2, 25), "#2E2326", 2.4),
        Stroke(Seg(14, 25, 11, 30), "#2E2326", 2.2),
        Stroke(FaceParts.Curve(10, 8, 54, 8, -3), "#8A6A60", 1.4, 0.6)
    });

    // ---- Cat eyes: a 64 x 40 box ----

    private static FaceVariant CatEye(string name, string baseColour, string mid, string glow, double up = 17, double down = 14, double slit = 4.2, bool round = false)
    {
        var innerUp = up * 0.7;
        var innerDown = down * 0.7;
        var layers = new List<ShapeLayer>
        {
            Fill(FaceParts.Almond(8, 56, 20, innerUp, innerDown), mid),
            Fill(FaceParts.Almond(16, 48, 22, innerUp * 0.5, innerDown * 0.4), glow, 0.6),
            round ? Fill(Ell(32, 20, 8, 9.5), "#12130E") : Fill(Ell(32, 20, slit, Math.Min(10.3, (up + down) * 0.33)), "#12130E"),
            Fill(Ell(26, 14.5, 3.2, 2.6), "#FFFFFF"),
            Fill(Ell(38, 26, 1.5, 1.5), "#FFFFFF", 0.85),
            Stroke(LidTop(3, 61, 20, up), "#1E1A14", 4),
            Stroke(Seg(4.5, 19, 1.5, 15.5), "#1E1A14", 3)
        };
        return new FaceVariant(name, FaceParts.Almond(3, 61, 20, up, down), true, baseColour, null, 0, layers.ToArray());
    }

    // ---- Brows ----

    private static FaceVariant Brows(string name, double x0, double y0, double x1, double y1, double arch, double thick, string colour) =>
        new(name, Brow(x0, y0, x1, y1, arch, thick), true, colour, null, 0);

    // ---- Mouths ----

    private static PathNode[] Lips(double lift) => new[]
    {
        new PathNode(3, 20 - lift, 8, 8, 8, -7), new PathNode(22, 11, -7, 2, 5, 0), new PathNode(35, 14.5, -5, -1, 5, -1),
        new PathNode(48, 11, -5, 0, 7, 2), new PathNode(67, 20 - lift, -8, -7, -8, 9), new PathNode(35, 31 - lift * 0.3, 17, 0, -17, 0)
    };

    // ---- Manga-style mouths: angular wedges, dark interiors with tongue and teeth, corner ticks and a lower-lip curve ----
    private const string MouthLine = "#7A3340";
    private const string MouthDark = "#5A1F2D";
    private const string Tongue = "#F08A9B";

    private static PathNode[] Poly(params (double X, double Y)[] points) => points.Select(p => new PathNode(p.X, p.Y)).ToArray();

    private static ShapeLayer Tick(double x, double y, double dx, double dy) => Stroke(Seg(x, y, x + dx, y + dy), MouthLine, 1.8);

    private static ShapeLayer Chin(double cx, double y) => Stroke(FaceParts.Curve(cx - 7, y, cx + 7, y, 1.6), MouthLine, 1.6, 0.85);

    private static FaceVariant Closed(string name, PathNode[] nodes, string fill, params ShapeLayer[] layers) => new(name, nodes, true, fill, MouthLine, 2.1, layers);

    private static FaceVariant[] AnimeMouthsManga() => new[]
    {
        Closed("Wedge", new[] { new PathNode(9, 11, 0, 0, 0, 6), new PathNode(28, 23, -12, 0, 12, 0), new PathNode(47, 11, 0, 6, 0, 0) }, MouthDark,
            Fill(Ell(28, 19.5, 7, 2.4), Tongue), Tick(9, 11, -3, -3), Tick(47, 11, 3, -3), Chin(28, 29)),
        new FaceVariant("Flat tick", FaceParts.Line(11, 14, 45, 14), false, null, MouthLine, 2.6, new[] { Tick(11, 14, -3, -3), Tick(45, 14, 3, -3), Chin(28, 22) }),
        Closed("Side wedge", Poly((9, 13), (47, 7), (33, 22)), MouthDark, Fill(Ell(35, 16.5, 4.5, 2), Tongue), Tick(47, 7, 3, -3), Chin(30, 29)),
        Closed("Round open", Ell(28, 16, 8, 8.5), MouthDark, Fill(Ell(28, 21, 5, 3.2), Tongue), Chin(28, 29)),
        Closed("Big open", FaceParts.DShape(7, 49, 7, 30), MouthDark,
            Fill(Poly((10, 8), (46, 8), (43, 13), (13, 13)), "#FFFFFF"), Fill(Ell(28, 25, 10, 4), Tongue), Tick(7, 7, -3, -3), Tick(49, 7, 3, -3), Chin(28, 33)),
        Closed("Grimace", Poly((9, 9), (47, 9), (47, 23), (9, 23)), "#FFFFFF",
            Stroke(Seg(9, 16, 47, 16), MouthLine, 1.3), Stroke(Seg(18, 9, 18, 23), MouthLine, 1.1), Stroke(Seg(28, 9, 28, 23), MouthLine, 1.1), Stroke(Seg(38, 9, 38, 23), MouthLine, 1.1),
            Fill(Poly((9, 9), (14, 16), (9, 23)), MouthDark), Fill(Poly((47, 9), (42, 16), (47, 23)), MouthDark), Chin(28, 30)),
        Closed("Lens", FaceParts.Almond(9, 47, 15, 2.5, 6), MouthDark, Tick(9, 15, -3, -3), Tick(47, 15, 3, -3), Chin(28, 27)),
        new FaceVariant("Cupid", new[]
        {
            new PathNode(13, 15, 0, 0, 4, -3), new PathNode(22, 11, -4, 0, 3, 0), new PathNode(28, 13, -2, -1, 2, -1), new PathNode(34, 11, -3, 0, 4, 0), new PathNode(43, 15, -4, -3, 0, 0)
        }, false, null, MouthLine, 2.4, new[] { Stroke(FaceParts.Curve(16, 16, 40, 16, 5), MouthLine, 2), Chin(28, 28) }),
        Closed("Slit", Poly((22, 12), (38, 12), (38, 18), (22, 18)), MouthDark, Chin(30, 26)),
        Closed("Trapezoid", Poly((10, 10), (46, 10), (41, 23), (15, 23)), MouthDark,
            Fill(Poly((11, 10.5), (45, 10.5), (43, 15), (13, 15)), "#FFFFFF"), Fill(Ell(28, 21, 7, 2.2), Tongue), Tick(10, 10, -3, -3), Tick(46, 10, 3, -3), Chin(28, 30)),
        Closed("Smirk wedge", Poly((25, 15), (47, 9), (37, 21)), MouthDark, Tick(47, 9, 3, -3), Chin(34, 28)),
        Closed("Bite", Poly((8, 15), (45, 8), (49, 13), (13, 23)), "#FFFFFF", Stroke(Seg(14, 15.5, 46, 10.5), MouthLine, 1.2), Chin(30, 30)),
        new FaceVariant("Arch", new[] { new PathNode(10, 24, 0, 0, 0, -13), new PathNode(28, 10, -12, 0, 12, 0), new PathNode(46, 24, 0, -13, 0, 0) }, false, null, MouthLine, 4.4),
        Closed("Triangle", Poly((28, 10), (22, 21), (34, 21)), MouthDark),
        new FaceVariant("Dot", Ell(28, 16, 3.2, 3.2), true, MouthDark, MouthLine, 1.5),
        Closed("Sawtooth", Poly((8, 9), (13, 13), (18, 9), (23, 13), (28, 9), (33, 13), (38, 9), (43, 13), (48, 9), (46, 22), (40, 19), (34, 23), (28, 19), (22, 23), (16, 19), (10, 22)), "#FFFFFF"),
        Closed("Square shout", Poly((10, 6), (46, 6), (46, 27), (10, 27)), MouthDark,
            Fill(Poly((11, 7), (45, 7), (45, 12), (11, 12)), "#FFFFFF"), Fill(Ell(28, 24, 10, 3.5), Tongue), Chin(28, 32)),
        Closed("Big wedge", Poly((5, 10), (51, 6), (30, 29)), MouthDark, Fill(Ell(30, 21, 8, 4), Tongue), Tick(51, 6, 3, -3))
    };

    // ---- Manga-style eyes: sharp and droopy outlines, simple dot eyes, more colours, hearts, stars and swirls ----

    private static FaceVariant TiltedEye(string name, double outerY, double innerY, double lidTop, string deep, string mid, string glow)
    {
        var top = new[]
        {
            new PathNode(5, outerY, 0, 0, 7, -(outerY - lidTop) * 0.7), new PathNode(31, lidTop, -13, 0, 13, 0), new PathNode(56, innerY, 0, -(innerY - lidTop) * 0.5, 0, 0)
        };
        var outline = new[]
        {
            new PathNode(5, outerY, 0, 9, 7, -(outerY - lidTop) * 0.7), new PathNode(31, lidTop, -13, 0, 13, 0), new PathNode(56, innerY, 0, -(innerY - lidTop) * 0.5, 0, 6), new PathNode(31, 54, 16, 0, -16, 0)
        };
        return new FaceVariant(name, outline, true, "#FFFFFF", null, 0, new[]
        {
            Fill(Ell(32, 35, 12, 15), deep),
            Fill(Ell(32, 42, 9.5, 9), mid),
            Fill(Ell(32, 47, 6, 3.6), glow, 0.7),
            Fill(Ell(32, 34, 5.5, 9.5), "#10142B"),
            Fill(Ell(27, 28, 3.8, 4.4), "#FFFFFF"),
            Fill(Ell(37, 42, 1.8, 1.8), "#FFFFFF", 0.9),
            Stroke(top, Lash, 5.5),
            Stroke(Seg(6, outerY - 1, 1.5, outerY - 7), Lash, 3.6)
        });
    }

    // ---- Ink-style eyes (after manga reference sheets): wide and narrow almonds, heavy upper lids, creases, wings and lower lashes ----

    private static FaceVariant InkEye(string name, double outerY, double innerY, double top, double bottom, double rx, double ry,
        bool crease = false, bool wing = false, bool heavy = false, int lowerLashes = 0, string deep = "#2B4A8F", string mid = "#4F86D6", string glow = "#A5CFFF")
    {
        var cy = (top + bottom) / 2 + 1;
        var outline = new[]
        {
            new PathNode(5, outerY, 0, 6, 7, -(outerY - top) * 0.7), new PathNode(31, top, -13, 0, 13, 0),
            new PathNode(56, innerY, 0, -(innerY - top) * 0.5, 0, 5), new PathNode(31, bottom, 15, 0, -15, 0)
        };
        var lid = new[]
        {
            new PathNode(5, outerY, 0, 0, 7, -(outerY - top) * 0.7), new PathNode(31, top, -13, 0, 13, 0), new PathNode(56, innerY, 0, -(innerY - top) * 0.5, 0, 0)
        };
        var layers = new List<ShapeLayer>
        {
            Fill(Ell(31, cy, rx, ry), deep),
            Fill(Ell(31, cy + ry * 0.22, rx * 0.8, ry * 0.7), mid),
            Fill(Ell(31, cy + ry * 0.58, rx * 0.5, ry * 0.25), glow, 0.7),
            Fill(Ell(31, cy - ry * 0.05, rx * 0.46, ry * 0.58), "#10142B"),
            Fill(Ell(31 - rx * 0.36, cy - ry * 0.38, Math.Max(1.5, rx * 0.3), Math.Max(1.5, ry * 0.28)), "#FFFFFF"),
            Fill(Ell(31 + rx * 0.4, cy + ry * 0.38, 1.6, 1.6), "#FFFFFF", 0.9),
            Stroke(new[] { new PathNode(8, outerY + 4, 0, 0, 8, (bottom - outerY) * 0.8), new PathNode(53, innerY + 4, -8, (bottom - innerY) * 0.8, 0, 0) }, "#6A6F94", 1.4, 0.6),
            Stroke(lid, Lash, heavy ? 7 : 5.5)
        };
        if (wing) layers.Add(Stroke(Seg(6, outerY - 1, 1.5, outerY - 7), Lash, 3.6));
        if (crease) layers.Add(Stroke(FaceParts.Curve(9, top - 3, 52, top - 1, -4), Lash, 1.6, 0.85));
        for (var i = 0; i < lowerLashes; i++)
        {
            var x = 36 + i * 6;
            layers.Add(Stroke(Seg(x, bottom - 1.5, x + 1.5, bottom + 3.5), Lash, 1.5, 0.9));
        }
        return new FaceVariant(name, outline, true, "#FFFFFF", null, 0, layers.ToArray());
    }

    private static FaceVariant[] InkEyes() => new[]
    {
        InkEye("Calm", 32, 34, 14, 52, 12, 16),
        InkEye("Narrow", 34, 36, 24, 46, 10, 10, heavy: true),
        InkEye("Wide", 34, 34, 8, 56, 16, 20, crease: true),
        InkEye("Winged", 26, 40, 14, 50, 11, 15, wing: true),
        InkEye("Lashy", 32, 34, 14, 52, 12, 16, wing: true, lowerLashes: 3),
        InkEye("Tall", 34, 34, 7, 58, 13, 22, crease: true, wing: true),
        InkEye("Slit", 34, 34, 28, 40, 9, 6, heavy: true),
        InkEye("Intense", 40, 28, 18, 48, 11, 13, heavy: true, wing: true),
        InkEye("Doe", 36, 38, 12, 54, 15, 18, lowerLashes: 2),
        InkEye("Heavy lid", 34, 36, 20, 50, 12, 12, heavy: true, crease: true)
    };

    private static FaceVariant[] AnimeEyesManga() => new[]
    {
        TiltedEye("Sharp", 24, 42, 12, "#2B4A8F", "#4F86D6", "#A5CFFF"),
        TiltedEye("Droopy", 40, 32, 14, "#2B4A8F", "#4F86D6", "#A5CFFF"),
        new FaceVariant("Dot", Ell(30, 34, 7.5, 10.5), true, "#10142B", null, 0, new[] { Fill(Ell(27, 30, 2.8, 3.3), "#FFFFFF") }),
        new FaceVariant("Heart", Ell(30, 34, 22, 27), true, "#FFFFFF", null, 0, new[]
        {
            Fill(Ell(21.5, 30, 9, 9), "#E5456B"), Fill(Ell(38.5, 30, 9, 9), "#E5456B"),
            Fill(new[] { new PathNode(13, 34), new PathNode(47, 34), new PathNode(30, 53) }, "#E5456B"),
            Fill(Ell(20, 27, 3, 2.4), "#FFFFFF", 0.8),
            Stroke(new[] { new PathNode(7, 29, 0, 0, 1, -13), new PathNode(30, 6.5, -13, 0, 13, 0), new PathNode(53, 31, 0, -14, 0, 0) }, Lash, 5.5)
        }),
        new FaceVariant("Star", Ell(30, 34, 22, 27), true, "#FFFFFF", null, 0, new[]
        {
            Fill(Ell(30, 36, 15, 18), "#F7C948"), Fill(Star(30, 36, 14), "#FFF3B0"), Fill(Ell(25, 28, 3.6, 4), "#FFFFFF", 0.9),
            Stroke(new[] { new PathNode(7, 29, 0, 0, 1, -13), new PathNode(30, 6.5, -13, 0, 13, 0), new PathNode(53, 31, 0, -14, 0, 0) }, Lash, 5.5)
        }),
        new FaceVariant("Dizzy", Ell(30, 34, 22, 27), true, "#FFFFFF", Lash, 2.5, new[]
        {
            Ring(Ell(30, 34, 16, 19), Lash, 2.6), Ring(Ell(30, 34, 10.5, 12.5), Lash, 2.6), Ring(Ell(30, 34, 5, 6), Lash, 2.6), Fill(Ell(30, 34, 1.6, 1.8), Lash)
        }),
        AnimeEye("Tearful", "#2B4A8F", "#4F86D6", "#A5CFFF", sparkle: true) with
        {
            Layers = AnimeEye("Tearful", "#2B4A8F", "#4F86D6", "#A5CFFF", sparkle: true).Layers!.Concat(new[]
            {
                Fill(Ell(30, 54, 18, 5), "#BFE6FF", 0.65),
                Fill(new[] { new PathNode(40, 56), new PathNode(36.5, 62, 0, 0, 0, 0), new PathNode(43.5, 62, 0, 0, 0, 0) }, "#BFE6FF", 0.9)
            }).ToArray()
        }
    };

    private const string NoseLine = "#B07468";

    private static FaceVariant NoseLineVariant(string name, params PathNode[] nodes) => new(name, nodes, false, null, NoseLine, 1.5);

    /// <summary>Noses for a head turned three-quarters to the left: a long bridge curving into a hook, with a short mark for the far nostril.</summary>
    internal static readonly FaceVariant[] ThreeQuarterNoses =
    {
        NoseLineVariant("Hook J", new PathNode(6, 1.5, 0, 0, 1, 3), new PathNode(9, 8, 0, -3, -1, 1), new PathNode(6, 9.5, 2, 0, 0, 0)),
        new FaceVariant("Wing J", new[] { new PathNode(7, 1.5, 0, 0, 1, 3), new PathNode(10, 7.5, 0, -3, -1, 1), new PathNode(7.5, 9, 2, 0, 0, 0) }, false, null, NoseLine, 1.5,
            new[] { Stroke(FaceParts.Curve(1.5, 9, 5.5, 9, 1.2), NoseLine, 1.3) }),
        new FaceVariant("Shadow", new[] { new PathNode(10, 2, 0, 0, -1.5, 4), new PathNode(5, 9.5, 0, -3, 3, 0), new PathNode(9, 8, -1, 1, 0, -3.5) }, true, "#8A5A4C", null, 0),
        NoseLineVariant("Curve", new PathNode(8, 2, 0, 0, 2, 2.5), new PathNode(8, 9.5, 0, -2.5, 0, 0)),
        NoseLineVariant("Tick", new PathNode(9, 4, 0, 0, 0, 0), new PathNode(7.5, 9, 0, 0, 0, 0))
    };

    /// <summary>Noses for a head in side view facing left: the bridge runs down to the tip, which points out past the face.</summary>
    internal static readonly FaceVariant[] SideNoses =
    {
        NoseLineVariant("Point", new PathNode(9, 1, 0, 0, -2, 3), new PathNode(2.5, 8, 1.5, -3, 0, 1.5), new PathNode(8, 10.5, -2, 0, 0, 0)),
        NoseLineVariant("Soft", new PathNode(8, 1, 0, 0, -1, 3), new PathNode(3.5, 7.5, 0.5, -2, 0, 1), new PathNode(7, 9.5, -2, 0, 0, 0)),
        new FaceVariant("Button", Ell(5, 7, 2.6, 2.4), true, "#F0C3B2", NoseLine, 1.2),
        NoseLineVariant("Long", new PathNode(10, 0.8, 0, 0, -2, 4), new PathNode(1.8, 9, 1.8, -3.5, 0, 1.2), new PathNode(8, 11, -2.5, 0, 0, 0))
    };

    private const string SideMouthLine = "#8A3F4A";

    /// <summary>Mouths for a head in side view facing left: short lines and small wedges at the front edge of the face.</summary>
    internal static readonly FaceVariant[] SideMouths =
    {
        new FaceVariant("Smile", FaceParts.Curve(18, 17, 38, 14, 5), false, null, SideMouthLine, 3, new[] { Stroke(Seg(18, 17, 16, 14), SideMouthLine, 2.4) }),
        new FaceVariant("Closed", FaceParts.Curve(18, 16, 38, 16, 1.2), false, null, SideMouthLine, 3),
        new FaceVariant("Open", new[] { new PathNode(19, 10), new PathNode(38, 12.5), new PathNode(27, 25) }, true, "#B8394F", "#6E2234", 2.2, new[] { Fill(Ell(30, 18, 4, 2.4), "#F08A9B") }),
        new FaceVariant("Small open", Ell(24, 16, 5, 6), true, "#B8394F", "#6E2234", 2),
        new FaceVariant("Smirk", new[] { new PathNode(19, 12, 0, 0, 3, 3), new PathNode(36, 16, -6, -1, 0, 0) }, false, null, SideMouthLine, 3),
        new FaceVariant("Frown", FaceParts.Curve(18, 19, 38, 16, -4), false, null, SideMouthLine, 3),
        new FaceVariant("Shout", new[] { new PathNode(18, 7), new PathNode(40, 11), new PathNode(26, 29) }, true, "#B8394F", "#6E2234", 2.2, new[] { Fill(Ell(28, 21, 5, 3), "#F08A9B") })
    };

    private static FaceVariant LipsMouth(string name, double lift)
    {
        var upper = new[]
        {
            new PathNode(3, 20 - lift, 12, 1.5, 8, -7), new PathNode(22, 11, -7, 2, 5, 0), new PathNode(35, 14.5, -5, -1, 5, -1),
            new PathNode(48, 11, -5, 0, 7, 2), new PathNode(67, 20 - lift, -8, -7, -12, 1.5), new PathNode(35, 21.5, 12, 0, -12, 0)
        };
        var seam = new[] { new PathNode(3, 20 - lift, 0, 0, 12, 1.5), new PathNode(35, 21.5, -12, 0, 12, 0), new PathNode(67, 20 - lift, -12, 1.5, 0, 0) };
        return new FaceVariant(name, Lips(lift), true, "#D2737E", null, 0, new[]
        {
            Fill(upper, "#B25863"),
            Fill(Ell(35, 26, 9, 2.2), "#FFFFFF", 0.22),
            Stroke(seam, "#7A3340", 1.8)
        });
    }

    private static readonly PathNode[] OpenMouth =
    {
        new PathNode(5, 15, 0, 16, 14, 2), new PathNode(35, 17, -14, 0, 14, 0), new PathNode(65, 15, -14, 2, 0, 16), new PathNode(35, 35, 22, 0, -22, 0)
    };

    public static IReadOnlyList<FaceSet> Sets { get; } = new[]
    {
        // ---- Detailed Anime ----
        new FaceSet("Eye", true, 60, 64, 0.25, 0.53, 0.28, new[]
        {
            AnimeEye("Open", "#2B4A8F", "#4F86D6", "#A5CFFF"),
            AnimeEye("Sparkle", "#2B4A8F", "#4F86D6", "#A5CFFF", sparkle: true),
            AnimeSurprised(), AnimeHalf(), AnimeHappy(), AnimeClosed(), AnimeAngry()
        }.Concat(AnimeEyesManga()).Concat(InkEyes()).ToArray(), "Detailed Anime"),
        new FaceSet("Brow", true, 50, 20, 0.25, 0.39, 0.23, new[]
        {
            Brows("Neutral", 3, 11, 47, 11, 4, 4.5, BrowDark),
            Brows("Raised", 3, 13, 47, 9, 5, 4.5, BrowDark),
            Brows("Angry", 3, 7, 47, 15, 1.5, 5, BrowDark),
            Brows("Worried", 3, 14, 47, 7, 2.5, 4.5, BrowDark),
            Brows("Flat", 3, 11, 47, 11, 0.5, 4, BrowDark),
            Brows("Sad", 3, 7, 47, 16, 1.5, 4.5, BrowDark),
            Brows("Soft arch", 3, 13, 47, 13, 6, 3.2, BrowDark),
            Brows("Thin", 3, 12, 47, 10, 3, 2.2, BrowDark),
            Brows("Thick", 3, 12, 47, 11, 3, 6.5, BrowDark),
            Brows("Fierce", 3, 4, 47, 16, 0.5, 6.5, BrowDark),
            Brows("Sharp raised", 3, 14, 47, 6, 1, 3.2, BrowDark)
        }, "Detailed Anime"),
        new FaceSet("Nose", false, 16, 12, 0, 0.71, 0.075, new[]
        {
            new FaceVariant("Hook", new[] { new PathNode(8.5, 2, 0, 0, 0, 3), new PathNode(7, 8, 0, -2, 0, 1.5), new PathNode(11, 9.5, -2, 0, 0, 0) }, false, null, "#C98B80", 1.5),
            new FaceVariant("Pointed", new[] { new PathNode(8, 2), new PathNode(4.5, 9.5), new PathNode(11.5, 9.5) }, true, "#EBC1B3", "#C98B80", 1.2),
            new FaceVariant("Round", Ell(8, 6.5, 3.4, 3), true, "#EBC1B3", "#C98B80", 1.1, new[] { Fill(Ell(7, 5.5, 1.2, 0.9), "#FFFFFF", 0.7) }),
            new FaceVariant("Rosy", Ell(8, 6.5, 3.8, 3.2), true, "#E58A8A", null, 0, new[] { Fill(Ell(7, 5.5, 1.3, 1), "#FFFFFF", 0.6) }),
            new FaceVariant("Piggy", Ell(5.5, 6.5, 2.2, 2.6), true, "#C98B80", null, 0, new[] { Fill(Ell(10.5, 6.5, 2.2, 2.6), "#C98B80") }),
            new FaceVariant("Dot", Ell(8, 6, 3, 2.2), true, "#C98B80", null, 0),
            new FaceVariant("Tick", FaceParts.Curve(3, 5, 13, 5, 3), false, null, "#C98B80", 1.6),
            new FaceVariant("Wedge", new[] { new PathNode(8, 1.5), new PathNode(4.5, 9), new PathNode(8, 9) }, false, null, "#C98B80", 1.4),
            new FaceVariant("Nostrils", Ell(5.5, 7, 1.4, 1), true, "#C98B80", null, 0, new[] { Fill(Ell(10.5, 7, 1.4, 1), "#C98B80") }),
            new FaceVariant("Shadow", new[] { new PathNode(5, 3, 0, 0, 0, 3), new PathNode(8, 9, -2, 0, 3, 0), new PathNode(12, 8, -2, 1, 0, 0) }, false, null, "#D9A397", 1.5),
            new FaceVariant("Bridge line", Seg(8, 1.5, 8, 9), false, null, "#B07468", 1.4),
            new FaceVariant("Nostril smiles", FaceParts.Curve(1.5, 7, 6, 7, 2.5), false, null, "#B07468", 1.4, new[] { Stroke(FaceParts.Curve(10, 7, 14.5, 7, 2.5), "#B07468", 1.4), Stroke(Seg(8, 1.5, 8, 6), "#B07468", 1.2) }),
            new FaceVariant("J hook", new[] { new PathNode(10, 1.5, 0, 0, 0, 4), new PathNode(8.5, 8, 0, -1, 0, 1.3), new PathNode(4.5, 9.5, 2, 0, 0, 0) }, false, null, "#B07468", 1.5),
            new FaceVariant("Crescent", new[] { new PathNode(10, 2, 0, 0, -1.5, 4), new PathNode(6, 9.5, 0, -3, 3, 0), new PathNode(9, 8, -1, 1, 0, -3.5) }, true, "#8A5A4C", null, 0),
            new FaceVariant("Dash and J", new[] { new PathNode(11, 1.5, 0, 0, 0, 3), new PathNode(9.5, 7.5, 0, -1, 0, 1.2), new PathNode(6.5, 8.5, 1.5, 0, 0, 0) }, false, null, "#B07468", 1.5, new[] { Stroke(Seg(1.5, 9, 4.5, 9), "#B07468", 1.4) }),
            new FaceVariant("Soft bridge", new[] { new PathNode(6, 1.5, 0, 0, 3, 3), new PathNode(8, 10, 0, -3, 0, 0) }, false, null, "#B07468", 1.4),
            new FaceVariant("Dark tick", Ell(9, 6, 1, 3.4), true, "#8A5A4C", null, 0)
        }, "Detailed Anime"),
        new FaceSet("Mouth", false, 56, 36, 0, 0.83, 0.27, new[]
        {
            new FaceVariant("Smile", FaceParts.Curve(10, 12, 46, 12, 12), false, null, "#8A3F4A", 3.2, new[] { Stroke(Seg(10, 12, 7, 9), "#8A3F4A", 2.5), Stroke(Seg(46, 12, 49, 9), "#8A3F4A", 2.5) }),
            new FaceVariant("Open", FaceParts.DShape(8, 48, 8, 30), true, "#B8394F", "#6E2234", 2.2, new[]
            {
                Fill(Ell(28, 24.5, 8.5, 4), "#F08A9B"),
                Fill(new[] { new PathNode(11, 9), new PathNode(45, 9), new PathNode(42, 14), new PathNode(14, 14) }, "#FFFFFF")
            }),
            new FaceVariant("Grin", FaceParts.DShape(6, 50, 8, 28), true, "#B8394F", "#6E2234", 2.2, new[]
            {
                Fill(Ell(28, 23.5, 9, 3.5), "#F08A9B"),
                Fill(new[] { new PathNode(9, 9), new PathNode(47, 9), new PathNode(44, 16), new PathNode(12, 16) }, "#FFFFFF")
            }),
            new FaceVariant("Cat", new[]
            {
                new PathNode(6, 10, 0, 0, 2, 7), new PathNode(17, 24, -6, 0, 6, 0), new PathNode(28, 10, -3, 7, 3, 7),
                new PathNode(39, 24, -6, 0, 6, 0), new PathNode(50, 10, -2, 7, 0, 0)
            }, false, null, "#8A3F4A", 3, new[] { Stroke(Seg(28, 2, 28, 10), "#8A3F4A", 2.5) }),
            new FaceVariant("Surprised", Ell(28, 20, 6.5, 9.5), true, "#B8394F", "#6E2234", 2.2, new[] { Fill(Ell(28, 26, 4.5, 3), "#F08A9B") }),
            new FaceVariant("Pout", Ell(28, 18, 8, 4.5), true, "#E0707F", "#8A3F4A", 2, new[] { Stroke(Seg(22, 18, 34, 18), "#8A3F4A", 1.6) }),
            new FaceVariant("Flat", FaceParts.Curve(14, 18, 42, 18, 1), false, null, "#8A3F4A", 3)
            ,
            new FaceVariant("Frown", FaceParts.Curve(10, 20, 46, 20, -9), false, null, "#8A3F4A", 3.2),
            new FaceVariant("Smirk", new[] { new PathNode(10, 16, 0, 0, 10, 2), new PathNode(34, 17, -10, -1, 8, 0), new PathNode(48, 9, -6, 3, 0, 0) }, false, null, "#8A3F4A", 3.2),
            new FaceVariant("Small open", FaceParts.DShape(17, 39, 10, 23), true, "#B8394F", "#6E2234", 2, new[] { Fill(Ell(28, 20, 5.5, 2.6), "#F08A9B") }),
            new FaceVariant("Tongue", FaceParts.Curve(10, 12, 46, 12, 12), false, null, "#8A3F4A", 3.2, new[]
            {
                Fill(new[] { new PathNode(23, 17, 0, 0, 0, 0), new PathNode(33, 17, 0, 0, 0, 0), new PathNode(33, 22, 0, 0, -1, 4), new PathNode(28, 27, 3, 0, -3, 0), new PathNode(23, 22, 1, 4, 0, 0) }, "#F08A9B"),
                Stroke(Seg(28, 17, 28, 24), "#C9566B", 1.3)
            }),
            new FaceVariant("Fang", FaceParts.DShape(8, 48, 8, 28), true, "#B8394F", "#6E2234", 2.2, new[]
            {
                Fill(Ell(28, 23.5, 9, 3.5), "#F08A9B"),
                Fill(new[] { new PathNode(12, 9), new PathNode(19, 9), new PathNode(15.5, 18) }, "#FFFFFF"),
                Fill(new[] { new PathNode(37, 9), new PathNode(44, 9), new PathNode(40.5, 18) }, "#FFFFFF")
            }),
            new FaceVariant("Wavy", new[]
            {
                new PathNode(8, 12, 0, 0, 4, 0), new PathNode(18, 18, -4, 0, 4, 0), new PathNode(28, 12, -4, 0, 4, 0), new PathNode(38, 18, -4, 0, 4, 0), new PathNode(48, 12, -4, 0, 0, 0)
            }, false, null, "#8A3F4A", 3),
            new FaceVariant("Shout", FaceParts.DShape(6, 50, 4, 34), true, "#B8394F", "#6E2234", 2.4, new[]
            {
                Fill(Ell(28, 29, 11, 5), "#F08A9B"),
                Fill(new[] { new PathNode(9, 5), new PathNode(47, 5), new PathNode(44, 12), new PathNode(12, 12) }, "#FFFFFF")
            })
        }.Concat(AnimeMouthsManga()).ToArray(), "Detailed Anime"),

        // ---- Detailed Human ----
        new FaceSet("Eye", true, 64, 40, 0.22, 0.49, 0.25, new[]
        {
            HumanEye("Blue", "#2F5B86", "#6FA8D6"),
            HumanEye("Green", "#2F6B4B", "#6DB48A"),
            HumanEye("Brown", "#4A2E1B", "#8C5A34"),
            HumanEye("Hazel", "#5B4A1E", "#B59A4B"),
            HumanEye("Wide", "#2F5B86", "#6FA8D6", 18, 14, 7.6),
            HumanHalf(), HumanClosed()
        }, "Detailed Human"),
        new FaceSet("Brow", true, 56, 20, 0.22, 0.39, 0.26, new[]
        {
            Brows("Neutral", 3, 12, 53, 12, 5, 5.5, "#3B2A24"),
            Brows("Raised", 3, 14, 53, 9, 6, 5.5, "#3B2A24"),
            Brows("Angry", 3, 7, 53, 16, 1.5, 6, "#3B2A24"),
            Brows("Worried", 3, 15, 53, 8, 3, 5.5, "#3B2A24"),
            Brows("Flat", 3, 12, 53, 12, 0.5, 5, "#3B2A24")
        }, "Detailed Human"),
        new FaceSet("Nose", false, 36, 34, 0, 0.68, 0.16, new[]
        {
            new FaceVariant("Soft", new[] { new PathNode(16, 3, 0, 0, 0, 6), new PathNode(12, 21, 0, -6, 0, 0) }, false, null, "#C48B7C", 2.2, new[]
            {
                Fill(Ell(12.5, 25, 3.4, 2.2), "#8A4F46", 0.75),
                Fill(Ell(23.5, 25, 3.4, 2.2), "#8A4F46", 0.75),
                Stroke(FaceParts.Curve(11, 28, 25, 28, 3), "#C48B7C", 1.6, 0.8)
            }),
            new FaceVariant("Button", Ell(18, 22, 10, 8), true, "#EDB7A3", null, 0, new[]
            {
                Fill(Ell(14.5, 25, 2.4, 1.6), "#8A4F46", 0.7), Fill(Ell(21.5, 25, 2.4, 1.6), "#8A4F46", 0.7), Fill(Ell(15, 19, 3, 2), "#FFFFFF", 0.35)
            }),
            new FaceVariant("Line", new[] { new PathNode(17, 4, 0, 0, 0, 7), new PathNode(13, 22), new PathNode(20, 26, -3, 0, 3, 0) }, false, null, "#B77F72", 2.4),
            new FaceVariant("Narrow", new[] { new PathNode(17, 3, 0, 0, 0, 7), new PathNode(15, 22, 0, -7, 0, 0) }, false, null, "#C48B7C", 2, new[]
            {
                Fill(Ell(13.5, 26, 2.4, 1.6), "#8A4F46", 0.75), Fill(Ell(21.5, 26, 2.4, 1.6), "#8A4F46", 0.75), Stroke(FaceParts.Curve(12, 29, 23, 29, 2), "#C48B7C", 1.6, 0.8)
            }),
            new FaceVariant("Upturned", new[] { new PathNode(17, 8, 0, 0, 0, 5), new PathNode(15, 21, 0, -5, 0, 0) }, false, null, "#C48B7C", 2, new[]
            {
                Fill(Ell(12, 24, 3.2, 2.2), "#8A4F46", 0.7), Fill(Ell(23, 24, 3.2, 2.2), "#8A4F46", 0.7), Stroke(FaceParts.Curve(8, 22, 27, 22, -3), "#C48B7C", 1.8, 0.9)
            }),
            new FaceVariant("Broad", Ell(18, 23, 13, 8), true, "#EDB7A3", null, 0, new[]
            {
                Fill(Ell(12.5, 25.5, 3, 1.8), "#8A4F46", 0.7), Fill(Ell(23.5, 25.5, 3, 1.8), "#8A4F46", 0.7), Fill(Ell(14, 19.5, 4, 2.2), "#FFFFFF", 0.3)
            })
        }, "Detailed Human"),
        new FaceSet("Mouth", false, 70, 40, 0, 0.81, 0.3, new[]
        {
            LipsMouth("Neutral", 0), LipsMouth("Smile", 5), LipsMouth("Frown", -4),
            new FaceVariant("Teeth", OpenMouth, true, "#4E1824", "#8E3B48", 2, new[]
            {
                Fill(new[] { new PathNode(9, 16), new PathNode(61, 16), new PathNode(58, 24), new PathNode(12, 24) }, "#FFFFFF"),
                Fill(Ell(35, 30.5, 12, 3.6), "#E5808F"),
                Stroke(new[] { new PathNode(5, 15, 0, 0, 14, 2), new PathNode(35, 17, -14, 0, 14, 0), new PathNode(65, 15, -14, 2, 0, 0) }, "#C96A74", 4.2)
            }),
            new FaceVariant("Oh", Ell(35, 21, 8, 10.5), true, "#4E1824", null, 0, new[] { Fill(Ell(35, 26, 5, 3), "#E5808F"), Ring(Ell(35, 21, 9.2, 11.7), "#C96A74", 3.2) })
        }, "Detailed Human"),

        // ---- Detailed Cat ----
        new FaceSet("Eye", true, 64, 40, 0.22, 0.49, 0.25, new[]
        {
            CatEye("Green", "#6E9A2B", "#B5D94B", "#EEF7A0"),
            CatEye("Amber", "#B8741A", "#F0B43C", "#FFE08A"),
            CatEye("Blue", "#3A7CA5", "#79BCE6", "#CDEBFF"),
            CatEye("Round", "#6E9A2B", "#B5D94B", "#EEF7A0", round: true),
            CatEye("Narrow", "#6E9A2B", "#B5D94B", "#EEF7A0", 9, 8, 2.4),
            new FaceVariant("Happy", FaceParts.Curve(5, 26, 59, 26, -18), false, null, "#1E1A14", 5, new[] { Stroke(Seg(6, 25, 1, 20), "#1E1A14", 3) }),
            new FaceVariant("Closed", FaceParts.Curve(5, 16, 59, 16, 10), false, null, "#1E1A14", 4.5, new[] { Stroke(Seg(8, 19, 3, 24), "#1E1A14", 2.6) })
        }, "Detailed Cat"),
        new FaceSet("Nose", false, 40, 32, 0, 0.66, 0.12, new[]
        {
            CatNose("Pink", "#E58A97"), CatNose("Peach", "#F2B49B"), CatNose("Dark", "#4A3A3F")
        }, "Detailed Cat")
    };

    private static FaceVariant CatNose(string name, string colour) => new(name, new[]
    {
        new PathNode(4, 10, 0, 3, 2, -7), new PathNode(36, 10, -2, -7, 0, 3), new PathNode(20, 26, 8, -6, -8, -6)
    }, true, colour, null, 0, new[]
    {
        Fill(Ell(13, 9, 4.5, 2), "#FFFFFF", 0.4),
        Stroke(Seg(20, 26, 20, 31), "#8A4B55", 1.8)
    });
}
