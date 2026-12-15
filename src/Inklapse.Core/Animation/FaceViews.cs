using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// Views of a head: front, three-quarter and side, each facing left or right. A view reshapes every face part for the turned head: parts move toward the side the head
/// faces, the far eye and brow get narrower, the nose and the side-view drawings change, and a side view shows one eye. Right-facing views mirror the left-facing ones.
/// </summary>
public static class FaceViews
{
    public const string Front = "Front";

    public static IReadOnlyList<string> All { get; } = new[] { Front, "3/4 Left", "3/4 Right", "Side Left", "Side Right" };

    public static bool IsSide(string view) => view.StartsWith("Side", StringComparison.Ordinal);
    public static bool IsThreeQuarter(string view) => view.StartsWith("3/4", StringComparison.Ordinal);
    public static bool FacesRight(string view) => view.EndsWith("Right", StringComparison.Ordinal);

    private static PathNode[] ScaleX(PathNode[] nodes, double factor) => nodes.Select(n => n with { X = n.X * factor, InX = n.InX * factor, OutX = n.OutX * factor }).ToArray();

    private static FaceVariant Squash(FaceVariant variant, double factor) =>
        variant with { Nodes = ScaleX(variant.Nodes, factor), Layers = variant.Layers?.Select(layer => layer with { Nodes = ScaleX(layer.Nodes, factor) }).ToArray() };

    private static FaceSet Squashed(FaceSet set, double factor) =>
        factor >= 0.999 ? set : set with { Width = set.Width * factor, RelativeWidth = set.RelativeWidth * factor, Variants = set.Variants.Select(v => Squash(v, factor)).ToArray() };

    private static FaceVariant Mirrored(FaceVariant variant, double width) =>
        variant with { Nodes = FaceParts.Mirror(variant.Nodes, width), Layers = variant.Layers?.Select(layer => layer with { Nodes = FaceParts.Mirror(layer.Nodes, width) }).ToArray() };

    /// <summary>The set as it is drawn and placed in a view. Front (or an unknown view) returns it unchanged.</summary>
    public static FaceSet Apply(FaceSet set, string view)
    {
        if (view == Front || !All.Contains(view)) return set;
        var result = IsSide(view) ? SideLeft(set) : ThreeQuarterLeft(set);
        result = result with { View = view };
        if (!FacesRight(view)) return result;
        // Facing right: the mirror image. Pairs mirror their own sides when placed, so only single drawings are flipped here.
        return result with
        {
            Shift = -result.Shift,
            Look = -result.Look,
            FarIsLeft = !result.FarIsLeft,
            Variants = result.Pair ? result.Variants : result.Variants.Select(v => Mirrored(v, result.Width)).ToArray()
        };
    }

    /// <summary>A nose set in a turned view uses the turned nose drawings, kept the same size on the head as the front ones.</summary>
    private static FaceSet WithNoses(FaceSet set, FaceVariant[] noses) =>
        set with { Width = 16, Height = 12, RelativeWidth = set.RelativeWidth * 16 / set.Width, Variants = noses };

    /// <summary>A mouth set in side view uses the side mouths, drawn narrow and kept the same height on the head as the front ones.</summary>
    private static FaceSet WithMouths(FaceSet set, FaceVariant[] mouths) =>
        set with { Width = 56, Height = 36, RelativeWidth = set.RelativeWidth * 56 / set.Width * 0.55, Variants = mouths };

    /// <summary>Widens the near (left) half and narrows the far (right) half of every drawing, for hair on a head turned three-quarters.</summary>
    private static FaceSet Skewed(FaceSet set, double near, double far)
    {
        var middle = set.Width / 2;
        PathNode[] Warp(PathNode[] nodes) => nodes.Select(n => { var f = n.X > middle ? far : near; return n with { X = middle + (n.X - middle) * f, InX = n.InX * f, OutX = n.OutX * f }; }).ToArray();
        return set with { Variants = set.Variants.Select(v => v with { Nodes = Warp(v.Nodes), Layers = v.Layers?.Select(l => l with { Nodes = Warp(l.Nodes) }).ToArray() }).ToArray() };
    }

    /// <summary>The side-view hair drawings (same names as the front ones) in place of the front drawings.</summary>
    private static FaceSet WithSideHair(FaceSet set) =>
        HairAndBody.SideSets.FirstOrDefault(side => side.Name == set.Name) is { } side
            ? set with { Width = side.Width, Height = side.Height, RelativeWidth = side.RelativeWidth, Variants = side.Variants, Behind = side.Behind }
            : set;

    private static FaceSet ThreeQuarterLeft(FaceSet set)
    {
        switch (set.Name)
        {
            case "Eye": case "Brow": return set with { Shift = -0.12, FarScale = 0.72, FromCentreX = set.FromCentreX * 0.9, Look = set.Name == "Eye" ? -0.06 : 0 };
            case "Nose": return WithNoses(set, DetailedFaces.ThreeQuarterNoses) with { Shift = -0.19 };
            case "Mouth": return Squashed(set, 0.88) with { Shift = -0.14 };
            case "Ear": case "Animal ear": return set with { Shift = -0.045, FarScale = 0.45, FromCentreX = set.FromCentreX * 0.92 };
            case "Hair": return Skewed(set, 1.02, 0.88) with { Shift = -0.05 };
            case "Fringe": return Skewed(set, 1.0, 0.86) with { Shift = -0.08 };
            case "Neck": return Squashed(set, 0.95) with { Shift = -0.05 };
            default: return set.Pair ? set with { Shift = -0.08, FarScale = 0.8, FromCentreX = set.FromCentreX * 0.9 } : Squashed(set, 0.9) with { Shift = -0.1 };
        }
    }

    private static FaceSet SideLeft(FaceSet set)
    {
        // A pair becomes one part, drawn as the near side (mirrored so its outer corner points to the back of the head).
        var single = set.Pair ? set with { Pair = false, FromCentreX = 0, Variants = set.Variants.Select(v => Mirrored(v, set.Width)).ToArray() } : set;
        switch (set.Name)
        {
            // The profile outline carries the nose, lips and chin; these parts sit just inside it, at the heights of a profile.
            case "Eye": return Squashed(single, 0.58) with { Shift = -0.27, Look = -0.08, AtY = 0.46 };
            case "Brow": return Squashed(single, 0.75) with { Shift = -0.27, AtY = 0.36 };
            case "Nose": return WithNoses(single, DetailedFaces.SideNoses) with { Shift = -0.4, AtY = 0.6 };
            case "Mouth": return WithMouths(single, DetailedFaces.SideMouths) with { Shift = -0.36, AtY = 0.71 };
            case "Ear": case "Animal ear": return single with { Shift = 0.2, Behind = false };
            case "Hair": return WithSideHair(single) with { Shift = 0.0 };
            case "Fringe": return WithSideHair(single) with { Shift = -0.08 };
            case "Neck": return WithSideHair(single) with { Shift = 0.1 };
            default: return Squashed(single, 0.7) with { Shift = -0.2 };
        }
    }
}
