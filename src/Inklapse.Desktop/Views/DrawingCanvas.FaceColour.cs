using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>Recolouring a face in one go: hair (and fringe, animal ears), skin (head, ears, neck) and eyes (the iris of every eye drawing).</summary>
public sealed partial class DrawingCanvas
{
    public enum FaceColourPart { Hair, Skin, Eyes }

    private static readonly string[] HairFeatures = { "Hair", "Fringe", "Animal ear" };
    private static readonly string[] SkinFeatures = { "Ear", "Neck" };

    private static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount), (byte)Math.Round(from.G + (to.G - from.G) * amount), (byte)Math.Round(from.B + (to.B - from.B) * amount));

    private static string Hex(Color colour) => $"#{colour.R:X2}{colour.G:X2}{colour.B:X2}";

    private static double Luma(Color colour) => 0.299 * colour.R + 0.587 * colour.G + 0.114 * colour.B;

    /// <summary>
    /// Gives an eye drawing's iris the colour <paramref name="baseColour"/>. The iris is the filled layers that are neither white (highlights) nor nearly black (the pupil):
    /// the darkest takes a deep shade, the lightest a pale glow, and the one between the colour itself, keeping each layer's own opacity.
    /// </summary>
    private static ShapeLayer[]? RecolouredIris(ShapeLayer[]? layers, Color baseColour)
    {
        if (layers == null) return null;
        var iris = layers.Select((layer, index) => (layer, index)).Where(pair => pair.layer.Fill != null && Color.TryParse(pair.layer.Fill, out var c) && Luma(c) is > 45 and < 245 && pair.layer.Stroke == null)
            .OrderBy(pair => Luma(Color.Parse(pair.layer.Fill!))).ToList();
        if (iris.Count == 0) return layers;
        var result = layers.ToArray();
        for (var i = 0; i < iris.Count; i++)
        {
            var position = iris.Count == 1 ? 0.5 : i / (double)(iris.Count - 1);
            var shade = position < 0.5 ? Mix(Colors.Black, baseColour, 0.6 + position * 0.8) : Mix(baseColour, Colors.White, (position - 0.5) * 0.9);
            result[iris[i].index] = iris[i].layer with { Fill = Hex(shade) };
        }
        return result;
    }

    /// <summary>Which colour a face part takes (eyes, hair or skin), or null when it is not a face part with one.</summary>
    public FaceColourPart? ColourPartOf(CanvasObject item)
    {
        if (item.SwapSet == null || FeatureOf(item.SwapSet) is not { } feature) return null;
        if (feature == "Eye") return FaceColourPart.Eyes;
        if (HairFeatures.Contains(feature)) return FaceColourPart.Hair;
        return SkinFeatures.Contains(feature) ? FaceColourPart.Skin : null;
    }

    private static bool ColoursFeature(FaceColourPart part, string feature) => part switch
    {
        FaceColourPart.Hair => HairFeatures.Contains(feature),
        FaceColourPart.Skin => SkinFeatures.Contains(feature),
        _ => feature == "Eye"
    };

    /// <summary>
    /// The sets a colour change applies to. A selected part (an eye pair, a hair) colours just itself and its pair, so a second pair of eyes keeps its own colour.
    /// When the selection holds no part of the kind being coloured (say an eye is selected and Hair is clicked), the whole head of the selection is used.
    /// </summary>
    private List<FaceSetInfo> ColourSets(FaceColourPart part)
    {
        var scoped = ScopedFaceSets();
        if (SelectedObjectList.Count == 0 || scoped.Any(set => ColoursFeature(part, set.Feature))) return scoped;
        var heads = SelectedObjectList.Select(item => item.SwapSet != null ? HeadOf(item) : item.Id).Where(id => id != null).ToHashSet();
        var sets = RiggableObjects.Where(item => item.SwapSet != null && HeadOf(item) is { } head && heads.Contains(head))
            .GroupBy(item => item.SwapSet!).Select(group => (Feature: FeatureOf(group.Key), Name: group.Key, Members: group.ToList()))
            .Where(set => set.Feature != null && set.Members.Count > 1);
        return sets.Select(set => new FaceSetInfo(set.Feature!, set.Name, set.Members, DrawingLabels(set.Members))).ToList();
    }

    /// <summary>Recolours hair, skin or eyes on the faces in scope (the selected face, or every face when nothing is selected).</summary>
    public string SetFaceColour(FaceColourPart part, string hex)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        if (!Color.TryParse(hex, out var colour)) return "That is not a colour.";
        var scoped = ColourSets(part);
        var changed = new Dictionary<Guid, CanvasObject>();

        void Fill(CanvasObject item) => changed[item.Id] = item with { FillColor = Hex(colour) };

        switch (part)
        {
            case FaceColourPart.Hair:
                foreach (var item in scoped.Where(set => HairFeatures.Contains(set.Feature)).SelectMany(set => set.Members)) Fill(item);
                break;
            case FaceColourPart.Skin:
                foreach (var item in scoped.Where(set => SkinFeatures.Contains(set.Feature)).SelectMany(set => set.Members)) Fill(item);
                // The heads the faces hang from.
                var heads = scoped.SelectMany(set => set.Members).Select(HeadOf).Where(id => id != null).ToHashSet();
                foreach (var head in currentObjects.Where(item => heads.Contains(item.Id) && item.SwapSet == null && item.FillColor != null)) Fill(head);
                break;
            case FaceColourPart.Eyes:
                foreach (var item in scoped.Where(set => set.Feature == "Eye").SelectMany(set => set.Members))
                    if (item.Layers is { Length: > 0 }) changed[item.Id] = item with { Layers = RecolouredIris(item.Layers, colour) };
                break;
        }
        if (changed.Count == 0) return part switch
        {
            FaceColourPart.Hair => "There is no hair to colour. Add some from Face parts.",
            FaceColourPart.Eyes => "There are no eyes to colour. Add some from Face parts.",
            _ => "There is no head, ears or neck to colour yet."
        };
        FinishStroke();
        foreach (var item in changed.Values) ReplaceObject(item, keyEdits: false);
        history.Record($"Colour {part.ToString().ToLowerInvariant()}", Capture());
        Changed();
        var where = SelectedObjectList.Count == 0 ? "on every face" : "on the selected part";
        return $"Changed the {part.ToString().ToLowerInvariant()} colour {where}.";
    }
}
