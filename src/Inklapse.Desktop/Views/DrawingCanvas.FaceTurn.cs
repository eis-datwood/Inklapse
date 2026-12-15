using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>Turning a character: a new frame with the same head and face parts redrawn for another view, keeping each part's drawing, height and colors.</summary>
public sealed partial class DrawingCanvas
{
    private sealed record TurnPlan(FaceSet Set, string Style, string VariantName, int VariantIndex, double YFraction, double Order, string? LeftColor, string? RightColor);

    /// <summary>The head to turn: the selected head (or the head of the selected part), or the only head with a face on it.</summary>
    private CanvasObject? TurnHead()
    {
        var heads = currentObjects.Where(item => item.SwapSet == null && !item.Hidden && currentObjects.Any(other => other.SwapSet != null && HeadOf(other) == item.Id)).ToList();
        foreach (var picked in SelectedObjectList)
        {
            var id = picked.SwapSet != null ? HeadOf(picked) : picked.Hidden ? picked.Parent : picked.Id;
            if (heads.FirstOrDefault(head => head.Id == id) is { } head) return head;
        }
        return heads.Count == 1 ? heads[0] : null;
    }

    private static string StyleOf(string feature, string memberName) =>
        FaceParts.Sets.Where(set => set.Name == feature).Select(set => set.Style).Where(style => style != "Cartoon" && memberName.Contains(" " + style + " ", StringComparison.Ordinal))
            .OrderByDescending(style => style.Length).FirstOrDefault() ?? "Cartoon";

    private static string? IrisColorOf(ShapeLayer[]? layers) =>
        layers == null ? null : CurrentColorOf(new CanvasObject(Guid.Empty, ObjectKinds.Shape, 0, 0, 10, 10, Layers: layers));

    /// <summary>Adds a frame after this one with the character redrawn facing <paramref name="view"/>.</summary>
    public string TurnTo(string view)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        if (TurnHead() is not { } head) return "Select a head (or one of its face parts) first.";
        FinishStroke();
        var pose = ObjectAnimator.Pose(currentObjects, CurrentTick).ToDictionary(item => item.Id, item => item.Opacity);
        var swapped = currentObjects.Where(item => item.SwapSet != null && HeadOf(item) == head.Id).ToList();

        // One entry per placed feature: a pair (hanging from its anchor) or a single part.
        var plans = new List<TurnPlan>();
        foreach (var placement in swapped.GroupBy(item => currentObjects.FirstOrDefault(other => other.Id == item.Parent) is { Hidden: true } anchor ? anchor.Id.ToString() : item.SwapSet!))
        {
            var members = placement.ToList();
            var first = members[0];
            if (FeatureOf(first.SwapSet!) is not { } feature) continue;
            var style = StyleOf(feature, first.Name ?? "");
            if (FaceParts.Find(feature, style) is not { } frontSet) continue;
            var parent = currentObjects.FirstOrDefault(other => other.Id == first.Parent);
            var y = parent is { Hidden: true } ? parent.Y + parent.Height / 2 : first.Y + first.Height / 2;

            // The drawing showing now (by name), and the user's own color for a side: the first drawing that has one, if it differs from how that drawing starts.
            (string Name, int Index, string? Color) Look(string swapName)
            {
                var own = members.Where(item => item.SwapSet == swapName).ToList();
                var shown = own.FirstOrDefault(item => pose.GetValueOrDefault(item.Id, item.Opacity) > 0.5) ?? own[0];
                var prefix = $"{swapName} {(style == "Cartoon" ? "" : style + " ")}";
                var name = shown.Name != null && shown.Name.StartsWith(prefix, StringComparison.Ordinal) ? shown.Name[prefix.Length..] : "";
                string? color = null;
                for (var j = 0; j < own.Count && j < frontSet.Variants.Length && color == null; j++)
                {
                    var now = feature == "Eye" ? IrisColorOf(own[j].Layers) : own[j].FillColor;
                    var original = feature == "Eye" ? IrisColorOf(frontSet.Variants[j].Layers) : frontSet.Variants[j].Fill;
                    if (now != null && now != original && now != "#FFFFFF" && (feature != "Eye" || own[j].Layers != null)) color = now;
                }
                return (name, own.IndexOf(shown), color);
            }

            var sets = members.Select(item => item.SwapSet!).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToList();
            var left = Look(sets[0]);
            var right = sets.Count > 1 ? Look(sets[1]) : left;
            plans.Add(new TurnPlan(frontSet, style, left.Name, left.Index, (y - head.Y) / head.Height, members.Min(item => currentObjects.IndexOf(item)), left.Color, right.Color));
        }

        var removed = currentObjects.Select((item, index) => (item, index)).Where(pair => pair.item.Id == head.Id || IsDescendantOf(pair.item.Id, head.Id)).Select(pair => pair.index).ToList();
        var headIndex = currentObjects.FindIndex(item => item.Id == head.Id);
        var oldAspect = head.Height / head.Width;
        // The same head family in the new view (Female stays Female); a head reshaped beyond recognition falls back to the closest proportions.
        var known = head.Nodes is { } outline ? HeadShapes.Recognise(outline, oldAspect) : null;
        var family = known != null ? HeadShapes.Family(known) : null;
        // Which view the head was in, so heights can be carried over between views (a profile mouth sits higher than a front one).
        var oldView = known == null ? FaceViews.Front : FaceViews.All.Skip(1).FirstOrDefault(candidate => known.Name.EndsWith(" " + candidate, StringComparison.Ordinal)) ?? FaceViews.Front;
        var candidates = HeadShapes.ForView(view);
        var shape = candidates.FirstOrDefault(candidate => family != null && HeadShapes.Family(candidate) == family) ?? candidates.OrderBy(candidate => Math.Abs(candidate.Aspect - oldAspect)).First();
        var newHead = BuildHead(shape, head.Name ?? "Head", head.X + head.Width / 2, head.Y, head.Height);
        if (newHead == null) return "Could not turn that head.";
        newHead = newHead with { FillColor = head.FillColor, StrokeColor = head.StrokeColor, StrokeWidth = head.StrokeWidth };

        AddFrame(duplicate: true);
        foreach (var index in removed.OrderByDescending(index => index)) currentObjects.RemoveAt(index);
        currentObjects.Insert(Math.Min(headIndex - removed.Count(index => index < headIndex), currentObjects.Count), newHead);

        foreach (var plan in plans.OrderBy(plan => plan.Order))
        {
            if (FaceParts.Find(plan.Set.Name, plan.Style, view) is not { } set) continue;
            var index = Array.FindIndex(set.Variants, variant => variant.Name == plan.VariantName);
            if (index < 0) index = Math.Min(plan.VariantIndex, set.Variants.Length - 1);
            var width = newHead.Width * set.RelativeWidth;
            var centre = newHead.X + newHead.Width / 2 + set.Shift * newHead.Width;
            var oldAtY = FaceParts.Find(plan.Set.Name, plan.Style, oldView)?.AtY ?? plan.Set.AtY;
            var y = newHead.Y + plan.YFraction * (oldAtY > 0 ? set.AtY / oldAtY : 1) * newHead.Height;
            var placed = FaceParts.PlaceAt(set, width, set.Pair ? centre - newHead.Width * set.FromCentreX : centre, y, centre, newHead.Id, newHead.Group, index);
            placed = placed.Select(part =>
            {
                if (part.SwapSet == null) return part;
                var color = part.SwapSet.EndsWith(" R", StringComparison.Ordinal) ? plan.RightColor : plan.LeftColor;
                if (set.Name == "Eye") return color != null && part.Layers != null && Color.TryParse(color, out var iris) ? part with { Layers = RecoloredIris(part.Layers, iris) } : part;
                return color != null && (HairFeatures.Contains(set.Name) || SkinFeatures.Contains(set.Name)) ? part with { FillColor = color } : part;
            }).ToArray();
            InsertFaceParts(set, placed, newHead);
        }

        selectedStrokes.Clear();
        selectedObjects.Clear();
        SelectedObjectId = newHead.Id;
        selectedObjects.Add(newHead.Id);
        history.Record($"Turn to {view}", Capture());
        Changed();
        return $"Added frame {SelectedFrame + 1} with the character facing {view}. It keeps each part's drawing, height and color; sizes and any keys are reset.";
    }
}
