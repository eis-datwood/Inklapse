using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>Recoloring a face in one go: hair (and fringe, animal ears), skin (head, ears, neck) and eyes (the iris of every eye drawing).</summary>
public sealed partial class DrawingCanvas
{
    public enum FaceColorPart { Hair, Skin, Eyes }

    private static readonly string[] HairFeatures = { "Hair", "Fringe", "Animal ear" };
    private static readonly string[] SkinFeatures = { "Ear", "Neck" };

    private static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount), (byte)Math.Round(from.G + (to.G - from.G) * amount), (byte)Math.Round(from.B + (to.B - from.B) * amount));

    private static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static double Luma(Color color) => 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;

    /// <summary>
    /// Gives an eye drawing's iris the color <paramref name="baseColor"/>. The iris is the filled layers that are neither white (highlights) nor nearly black (the pupil):
    /// the darkest takes a deep shade, the lightest a pale glow, and the one between the color itself, keeping each layer's own opacity.
    /// </summary>
    private static ShapeLayer[]? RecoloredIris(ShapeLayer[]? layers, Color baseColor)
    {
        if (layers == null) return null;
        var iris = layers.Select((layer, index) => (layer, index)).Where(pair => pair.layer.Fill != null && Color.TryParse(pair.layer.Fill, out var c) && Luma(c) is > 45 and < 245 && pair.layer.Stroke == null)
            .OrderBy(pair => Luma(Color.Parse(pair.layer.Fill!))).ToList();
        if (iris.Count == 0) return layers;
        var result = layers.ToArray();
        for (var i = 0; i < iris.Count; i++)
        {
            var position = iris.Count == 1 ? 0.5 : i / (double)(iris.Count - 1);
            var shade = position < 0.5 ? Mix(Colors.Black, baseColor, 0.6 + position * 0.8) : Mix(baseColor, Colors.White, (position - 0.5) * 0.9);
            result[iris[i].index] = iris[i].layer with { Fill = Hex(shade) };
        }
        return result;
    }

    /// <summary>The color a face part shows now: its fill, or for an eye the main iris color.</summary>
    public static string CurrentColorOf(CanvasObject item)
    {
        var irises = (item.Layers ?? Array.Empty<ShapeLayer>()).Where(layer => layer.Fill != null && layer.Stroke == null && Color.TryParse(layer.Fill, out var c) && Luma(c) is > 45 and < 245)
            .OrderBy(layer => Luma(Color.Parse(layer.Fill!))).ToList();
        return irises.Count > 0 ? irises[irises.Count / 2].Fill! : item.FillColor ?? "#FFFFFF";
    }

    /// <summary>Which color a face part takes (eyes, hair or skin), or null when it is not a face part with one.</summary>
    public FaceColorPart? ColorPartOf(CanvasObject item)
    {
        if (item.SwapSet == null || FeatureOf(item.SwapSet) is not { } feature) return null;
        if (feature == "Eye") return FaceColorPart.Eyes;
        if (HairFeatures.Contains(feature)) return FaceColorPart.Hair;
        return SkinFeatures.Contains(feature) ? FaceColorPart.Skin : null;
    }

    private static bool ColorsFeature(FaceColorPart part, string feature) => part switch
    {
        FaceColorPart.Hair => HairFeatures.Contains(feature),
        FaceColorPart.Skin => SkinFeatures.Contains(feature),
        _ => feature == "Eye"
    };

    /// <summary>
    /// The sets a color change applies to. A selected part (an eye pair, a hair) colors just itself and its pair, so a second pair of eyes keeps its own color.
    /// When the selection holds no part of the kind being colored (say an eye is selected and Hair is clicked), the whole head of the selection is used.
    /// </summary>
    private List<FaceSetInfo> ColorSets(FaceColorPart part)
    {
        var scoped = ScopedFaceSets();
        // Picking one eye (or one hair...) colors just that one, so eyes can differ. The Eyes group or the head colors them all.
        var picked = SelectedObjectList.Where(item => item.SwapSet != null).Select(item => item.SwapSet!).ToHashSet();
        if (picked.Count > 0 && SelectedObjectList.All(item => item.SwapSet != null))
        {
            var own = scoped.Where(set => picked.Contains(set.Name) && ColorsFeature(part, set.Feature)).ToList();
            if (own.Count > 0) return own;
        }
        if (SelectedObjectList.Count == 0 || scoped.Any(set => ColorsFeature(part, set.Feature))) return scoped;
        var heads = SelectedObjectList.Select(item => item.SwapSet != null ? HeadOf(item) : item.Id).Where(id => id != null).ToHashSet();
        var sets = RiggableObjects.Where(item => item.SwapSet != null && HeadOf(item) is { } head && heads.Contains(head))
            .GroupBy(item => item.SwapSet!).Select(group => (Feature: FeatureOf(group.Key), Name: group.Key, Members: group.ToList()))
            .Where(set => set.Feature != null && set.Members.Count > 1);
        return sets.Select(set => new FaceSetInfo(set.Feature!, set.Name, set.Members, DrawingLabels(set.Members))).ToList();
    }

    /// <summary>Recolors hair, skin or eyes on the faces in scope (the selected face, or every face when nothing is selected).</summary>
    public string SetFaceColor(FaceColorPart part, string hex)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        if (!Color.TryParse(hex, out var color)) return "That is not a color.";
        var scoped = ColorSets(part);
        var changed = new Dictionary<Guid, CanvasObject>();

        void Fill(CanvasObject item) => changed[item.Id] = item with { FillColor = Hex(color) };

        switch (part)
        {
            case FaceColorPart.Hair:
                foreach (var item in scoped.Where(set => HairFeatures.Contains(set.Feature)).SelectMany(set => set.Members)) Fill(item);
                break;
            case FaceColorPart.Skin:
                foreach (var item in scoped.Where(set => SkinFeatures.Contains(set.Feature)).SelectMany(set => set.Members)) Fill(item);
                // The heads the faces hang from.
                var heads = scoped.SelectMany(set => set.Members).Select(HeadOf).Where(id => id != null).ToHashSet();
                foreach (var head in currentObjects.Where(item => heads.Contains(item.Id) && item.SwapSet == null && item.FillColor != null)) Fill(head);
                break;
            case FaceColorPart.Eyes:
                foreach (var item in scoped.Where(set => set.Feature == "Eye").SelectMany(set => set.Members))
                    if (item.Layers is { Length: > 0 }) changed[item.Id] = item with { Layers = RecoloredIris(item.Layers, color) };
                break;
        }
        if (changed.Count == 0) return part switch
        {
            FaceColorPart.Hair => "There is no hair to color. Add some from Face parts.",
            FaceColorPart.Eyes => "There are no eyes to color. Add some from Face parts.",
            _ => "There is no head, ears or neck to color yet."
        };
        FinishStroke();
        foreach (var item in changed.Values) ReplaceObject(item, keyEdits: false);
        history.Record($"Color {part.ToString().ToLowerInvariant()}", Capture());
        Changed();
        var where = SelectedObjectList.Count == 0 ? "on every face" : "on the selected part";
        return $"Changed the {part.ToString().ToLowerInvariant()} color {where}.";
    }
}
