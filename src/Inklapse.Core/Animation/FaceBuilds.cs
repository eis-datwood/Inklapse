using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// Female and male builds of the Detailed Anime face parts: the same drawings and names (so expressions, blinking and talking work the same), proportioned
/// differently. Female has bigger eyes, thinner brows, a smaller nose and a fuller mouth; male has smaller, flatter eyes, heavier brows, a bigger nose and a wider, thinner mouth.
/// </summary>
internal static class FaceBuilds
{
    private const string Source = "Detailed Anime";

    private static PathNode[] ScaleY(PathNode[] nodes, double factor) => nodes.Select(n => n with { Y = n.Y * factor, InY = n.InY * factor, OutY = n.OutY * factor }).ToArray();

    /// <summary>The set made taller or shorter (factor on its height) and wider or narrower on the page (factor on its relative width).</summary>
    private static FaceSet Proportioned(FaceSet set, string style, double height, double width) => set with
    {
        Style = style,
        Height = set.Height * height,
        RelativeWidth = set.RelativeWidth * width,
        Variants = height == 1 ? set.Variants : set.Variants.Select(v => v with
        {
            Nodes = ScaleY(v.Nodes, height),
            Layers = v.Layers?.Select(layer => layer with { Nodes = ScaleY(layer.Nodes, height) }).ToArray()
        }).ToArray()
    };

    private static IEnumerable<FaceSet> Build(string style, IReadOnlyDictionary<string, (double Height, double Width)> proportions) =>
        DetailedFaces.Sets.Where(set => set.Style == Source && proportions.ContainsKey(set.Name))
            .Select(set => Proportioned(set, style, proportions[set.Name].Height, proportions[set.Name].Width));

    public static IReadOnlyList<FaceSet> Sets { get; } = Build("Detailed Anime Female", new Dictionary<string, (double, double)>
    {
        ["Eye"] = (1.04, 1.12), ["Brow"] = (0.8, 1.0), ["Nose"] = (0.9, 0.85), ["Mouth"] = (1.12, 0.95)
    }).Concat(Build("Detailed Anime Male", new Dictionary<string, (double, double)>
    {
        ["Eye"] = (0.88, 0.85), ["Brow"] = (1.25, 1.06), ["Nose"] = (1.1, 1.35), ["Mouth"] = (0.85, 1.05)
    })).ToArray();
}
