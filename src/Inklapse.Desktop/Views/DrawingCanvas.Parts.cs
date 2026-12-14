using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>One animated part's row in the timeline: its name and the ticks it has keys at.</summary>
public sealed record KeyLane(Guid Id, string Name, bool Selected, int[] Ticks, string[]? Labels = null);

/// <summary>What the Parts panel needs: the layer's parts, selecting them, relinking, hiding and reordering.</summary>
public sealed partial class DrawingCanvas
{
    /// <summary>The parts on the active layer (every object that can be rigged), back to front.</summary>
    public IReadOnlyList<CanvasObject> PartObjects => RiggableObjects.ToList();

    /// <summary>
    /// A lane for every animated part, for the key rows in the timeline. The drawings of one swap set (an eye's open, closed, happy...)
    /// share a single lane named after the set, so a blink is one row per eye instead of one per drawing.
    /// </summary>
    public IReadOnlyList<KeyLane> KeyLanes
    {
        get
        {
            static int[] TicksOf(IEnumerable<CanvasObject> parts) =>
                parts.Where(part => part.Tweens != null).SelectMany(part => part.Tweens!).SelectMany(tween => tween.Keys).Select(key => (int)Math.Round(key.Time)).Distinct().OrderBy(tick => tick).ToArray();
            var parts = PartObjects;
            var lanes = new List<KeyLane>();
            var done = new HashSet<(string, Guid?)>();
            var heads = parts.Where(part => part.SwapSet != null).Select(HeadOf).Distinct().Count();
            foreach (var part in parts)
            {
                if (part.SwapSet == null)
                {
                    if (part.Tweens is { Length: > 0 })
                        lanes.Add(new KeyLane(part.Id, string.IsNullOrWhiteSpace(part.Name) ? part.Kind : part.Name!, IsPartSelected(part.Id), TicksOf(new[] { part })));
                    continue;
                }
                // The drawings of a face feature (both eyes, say) share one lane per head: Eyes, Brows, Mouth...
                var feature = FeatureOf(part.SwapSet) ?? part.SwapSet;
                var head = HeadOf(part);
                if (!done.Add((feature, head))) continue;
                var sets = parts.Where(item => item.SwapSet != null && (FeatureOf(item.SwapSet) ?? item.SwapSet) == feature && HeadOf(item) == head)
                    .GroupBy(item => item.SwapSet!).Select(group => group.ToList()).ToList();
                var members = sets.SelectMany(set => set).ToList();
                var selected = members.Any(item => IsPartSelected(item.Id));
                if (!selected && !members.Any(item => item.Tweens is { Length: > 0 })) continue;
                var first = sets[0];
                var labels = DrawingLabels(first);
                var ticks = TicksOf(members);
                var keyLabels = ticks.Select(tick =>
                {
                    var index = first.FindIndex(item => item.Tweens != null && item.Tweens.Any(tween => tween.Property == Inklapse.Core.Animation.TweenProperties.Opacity
                        && tween.Keys.Any(key => (int)Math.Round(key.Time) == tick && key.Value >= 0.99)));
                    return index >= 0 ? labels[index] : "hidden";
                }).ToArray();
                var name = sets.Count > 1 ? FaceParts.Plural(feature) : feature;
                if (heads > 1 && head != null && currentObjects.FirstOrDefault(item => item.Id == head)?.Name is { Length: > 0 } headName) name += " · " + headName;
                var chosen = members.FirstOrDefault(item => IsPartSelected(item.Id)) ?? part;
                lanes.Add(new KeyLane(chosen.Id, name, selected, ticks, keyLabels));
            }
            // With something selected, show only its keys; with nothing selected, show them all.
            return lanes.Any(lane => lane.Selected) ? lanes.Where(lane => lane.Selected).ToList() : lanes;
        }
    }

    public bool IsPartSelected(Guid id) => selectedObjects.Contains(id) || SelectedObjectId == id;

    public IReadOnlyList<Guid> SelectedPartIds => SelectedObjectList.Select(item => item.Id).ToList();

    /// <summary>Selects exactly these parts.</summary>
    public void SelectParts(IReadOnlyList<Guid> ids)
    {
        SelectKeys(ids.Select(id => "o:" + id.ToString("N")));
        InvalidateVisual();
    }

    /// <summary>True when <paramref name="candidate"/> hangs (directly or through other parts) from <paramref name="ancestor"/>.</summary>
    public bool IsDescendantOf(Guid candidate, Guid ancestor)
    {
        var current = currentObjects.FirstOrDefault(item => item.Id == candidate);
        for (var depth = 0; current?.Parent is { } parent && depth < 64; depth++)
        {
            if (parent == ancestor) return true;
            current = currentObjects.FirstOrDefault(item => item.Id == parent);
        }
        return false;
    }

    /// <summary>Hangs a part from another (or frees it with null). Refuses links that would make a part its own ancestor.</summary>
    public bool SetParentOf(Guid id, Guid? parent)
    {
        var item = currentObjects.FirstOrDefault(other => other.Id == id);
        if (item == null || item.Parent == parent || !CanEditItems) return false;
        if (parent is { } wanted && (wanted == id || IsDescendantOf(wanted, id) || currentObjects.All(other => other.Id != wanted))) return false;
        FinishStroke();
        ReplaceObject(item with { Parent = parent, ClipToParent = parent == null ? false : item.ClipToParent }, keyEdits: false);
        history.Record(parent == null ? "Free part" : "Link part", Capture());
        Changed();
        return true;
    }

    public void SetParentOfSelected(Guid? parent)
    {
        foreach (var id in SelectedPartIds) SetParentOf(id, parent);
    }

    public void SetPartHidden(Guid id, bool hidden)
    {
        var item = currentObjects.FirstOrDefault(other => other.Id == id);
        if (item == null || item.Hidden == hidden || !CanEditItems) return;
        FinishStroke();
        ReplaceObject(item with { Hidden = hidden }, keyEdits: false);
        history.Record(hidden ? "Hide part" : "Show part", Capture());
        Changed();
    }

    /// <summary>Moves the selected parts one step toward the back (-1) or the front (+1) among the layer's parts.</summary>
    public void MovePartOrder(int direction)
    {
        var selected = SelectedPartIds.ToHashSet();
        if (selected.Count == 0 || !CanEditItems) return;
        var indices = currentObjects.Select((item, index) => (item, index)).Where(pair => !ObjectKinds.IsMark(pair.item.Kind) && pair.item.Kind != ObjectKinds.Fill).Select(pair => pair.index).ToList();
        var order = direction < 0 ? Enumerable.Range(0, indices.Count) : Enumerable.Range(0, indices.Count).Reverse();
        var moved = false;
        foreach (var slot in order)
        {
            var neighbour = slot + direction;
            if (neighbour < 0 || neighbour >= indices.Count) continue;
            if (!selected.Contains(currentObjects[indices[slot]].Id) || selected.Contains(currentObjects[indices[neighbour]].Id)) continue;
            (currentObjects[indices[slot]], currentObjects[indices[neighbour]]) = (currentObjects[indices[neighbour]], currentObjects[indices[slot]]);
            moved = true;
        }
        if (!moved) return;
        FinishStroke();
        history.Record(direction < 0 ? "Send part back" : "Bring part forward", Capture());
        Changed();
    }
}
