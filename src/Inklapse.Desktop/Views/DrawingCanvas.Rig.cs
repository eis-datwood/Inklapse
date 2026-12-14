using Avalonia;
using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Rigging and characters on the canvas: choosing a part's parent and joint (pivot), saving the selected parts as a character, dropping a
/// character in, and laying a saved clip onto the selected parts.
/// </summary>
public sealed partial class DrawingCanvas
{
    /// <summary>While on, the next click on the page moves the selected part's pivot (the joint it turns about) there.</summary>
    public bool PivotMode { get; set; }

    private IEnumerable<CanvasObject> RiggableObjects => currentObjects.Where(item => !ObjectKinds.IsMark(item.Kind) && item.Kind != ObjectKinds.Fill);

    /// <summary>The parts the selected object can hang from: any other object on this layer that does not itself hang from it.</summary>
    public IReadOnlyList<(Guid Id, string Label)> ParentChoices()
    {
        if (SelectedObject is not { } selected) return Array.Empty<(Guid, string)>();
        var children = new HashSet<Guid> { selected.Id };
        var grew = true;
        while (grew)
        {
            grew = false;
            foreach (var item in currentObjects)
                if (item.Parent is { } parent && children.Contains(parent) && children.Add(item.Id)) grew = true;
        }
        return RiggableObjects.Where(item => !children.Contains(item.Id)).Select(item => (item.Id, ObjectLabel(item))).ToList();
    }

    private static string ObjectLabel(CanvasObject item) => string.IsNullOrWhiteSpace(item.Name) ? item.Kind : item.Name!;

    /// <summary>True when the object hangs from a shape (so it can be clipped to that shape).</summary>
    public bool ParentIsShape(CanvasObject item) =>
        item.Parent is { } parent && currentObjects.FirstOrDefault(other => other.Id == parent) is { Kind: ObjectKinds.Shape };

    /// <summary>Hangs the selected object from <paramref name="parent"/> (or frees it), keeping it where it is.</summary>
    public void SetParent(Guid? parent)
    {
        if (SelectedObject is not { } item || item.Parent == parent) return;
        UpdateSelectedObject(item with { Parent = parent });
    }

    /// <summary>Sets the selected object's pivot to a page point (kept as an offset from the object's centre, so it travels with the object).</summary>
    public void SetPivotAt(Point point)
    {
        if (SelectedObject is not { } item) return;
        var centre = ObjectCenter(item);
        FinishStroke();
        ReplaceObject(item with { PivotX = Math.Round(point.X - centre.X, 2), PivotY = Math.Round(point.Y - centre.Y, 2) }, keyEdits: false);
        history.Record("Set pivot", Capture());
        PivotMode = false;
        Changed();
    }

    /// <summary>Moves the selected object's pivot back to its centre.</summary>
    public void ResetPivot()
    {
        if (SelectedObject is not { } item || (item.PivotX == null && item.PivotY == null)) return;
        FinishStroke();
        ReplaceObject(item with { PivotX = null, PivotY = null }, keyEdits: false);
        history.Record("Reset pivot", Capture());
        Changed();
    }

    /// <summary>Marks the selected object's joint with a ring and cross, and its link to its parent's.</summary>
    private void DrawPivot(DrawingContext context, Rect page)
    {
        if (SelectedObject is not { } item || IsPlaying) return;
        var centre = ObjectCenter(item);
        var pivot = new Point(centre.X + (item.PivotX ?? 0), centre.Y + (item.PivotY ?? 0));
        Point Screen(Point at) => new(Math.Round(page.X + at.X * Scale), Math.Round(page.Y + at.Y * Scale));
        var accent = Brush.Parse(PivotMode ? "#FFC65C" : "#E96A8D");
        var at = Screen(pivot);
        if (item.Parent is { } parentId && currentObjects.FirstOrDefault(o => o.Id == parentId) is { } parent)
            context.DrawLine(new Pen(Brush.Parse("#8E86F2"), 1.5, dashStyle: new DashStyle(new[] { 3.0, 3.0 }, 0)), at, Screen(ObjectCenter(parent)));
        context.DrawEllipse(null, new Pen(Brushes.White, 3), at, 7, 7);
        context.DrawEllipse(null, new Pen(accent, 1.75), at, 7, 7);
        context.DrawLine(new Pen(accent, 1.75), new Point(at.X - 11, at.Y), new Point(at.X + 11, at.Y));
        context.DrawLine(new Pen(accent, 1.75), new Point(at.X, at.Y - 11), new Point(at.X, at.Y + 11));
    }

    // ---- Swap sets: several drawings of one part (mouth shapes, eye directions, a head turn) of which one shows at a time ----

    public bool CanShowSwapVariant => SelectedObject is { SwapSet: not null } && CanEditItems && !IsPlaying;

    /// <summary>The swap sets used on this layer.</summary>
    public IReadOnlyList<string> SwapSetNames => RiggableObjects.Select(item => item.SwapSet).Where(name => !string.IsNullOrEmpty(name)).Distinct().Select(name => name!).ToList();

    /// <summary>Adds the selected drawing to a swap set. The first drawing of a set shows; later ones start hidden.</summary>
    public void JoinSwapSet(string name)
    {
        name = name.Trim();
        if (SelectedObject is not { } item || name.Length is 0 or > 100 || item.SwapSet == name) return;
        var first = !currentObjects.Any(other => other.Id != item.Id && other.SwapSet == name);
        FinishStroke();
        ReplaceObject(item with { SwapSet = name, Opacity = first ? 1 : 0 }, keyEdits: false);
        history.Record("Add to swap set", Capture());
        Changed();
    }

    public void LeaveSwapSet()
    {
        if (SelectedObject is not { SwapSet: not null } item) return;
        FinishStroke();
        ReplaceObject(item with { SwapSet = null, Opacity = 1 }, keyEdits: false);
        history.Record("Leave swap set", Capture());
        Changed();
    }

    /// <summary>From the playhead on, shows the selected drawing and hides the rest of its set. The change is a held (instant) key, so the swap is a cut.</summary>
    public void ShowSwapVariant()
    {
        if (!CanShowSwapVariant || SelectedObject is not { } chosen) return;
        FinishStroke();
        ShowVariants(new[] { chosen });
        history.Record("Show drawing", Capture());
        Changed();
    }

    /// <summary>True when any selected part is in a swap set, so "Show these here" can switch a whole view.</summary>
    public bool CanShowSelectedView => CanEditItems && !IsPlaying && SelectedObjectList.Any(item => item.SwapSet != null);

    /// <summary>From the playhead on, shows every selected part that is in a swap set and hides the other members of its set: a whole view in one cut.</summary>
    public void ShowSelectedView()
    {
        if (!CanShowSelectedView) return;
        FinishStroke();
        ShowVariants(SelectedObjectList.Where(item => item.SwapSet != null).ToList());
        history.Record("Show view", Capture());
        Changed();
    }

    private void ShowVariants(IReadOnlyList<CanvasObject> chosen)
    {
        var tick = CurrentTick;
        var anchor = Active.Shared ? 0 : SelectedExposureStart;
        var hold = new Easing(EasingKinds.Hold);
        // Only one drawing of a set shows: of several chosen from the same set, the one that is visible at rest (else the first).
        var shown = chosen.GroupBy(item => item.SwapSet).Select(set => set.FirstOrDefault(item => item.Opacity > 0.5) ?? set.First()).Select(item => item.Id).ToHashSet();
        var sets = chosen.Select(item => item.SwapSet).ToHashSet();
        foreach (var member in currentObjects.Where(item => item.SwapSet != null && sets.Contains(item.SwapSet)).ToList())
        {
            var value = shown.Contains(member.Id) ? 1.0 : 0.0;
            var tweens = (member.Tweens ?? Array.Empty<ObjectTween>()).ToList();
            var index = tweens.FindIndex(tween => tween.Property == TweenProperties.Opacity);
            var keys = index >= 0 ? tweens[index].Keys : Array.Empty<Keyframe>();
            if (keys.Length == 0 && anchor < tick) keys = new[] { new Keyframe(anchor, member.Opacity, hold) };
            keys = KeyframeTrack.SetKey(keys, new Keyframe(tick, value, hold));
            var track = new ObjectTween(TweenProperties.Opacity, keys);
            if (index >= 0) tweens[index] = track; else tweens.Add(track);
            ReplaceObject(member with { Tweens = tweens.ToArray() }, keyEdits: false);
        }
    }

    // ---- Duplicating a rig for another view ----

    public bool CanDuplicateRig => CanEditItems && !IsPlaying && SelectedObjectList.Count >= 1;

    /// <summary>
    /// Copies the selected parts as a second rig. A plain copy appears beside the original; a swap view sits exactly on it, hidden, and shares swap sets with it
    /// so the two can be cut between with "Show these here". Names are kept, so saved clips apply to the copy too.
    /// </summary>
    public void DuplicateRig(bool swapView)
    {
        if (!CanDuplicateRig) return;
        FinishStroke();
        var parts = SelectedObjectList;
        var family = parts.Select(part => part.Group).FirstOrDefault(group => !string.IsNullOrEmpty(group)) ?? "Rig";
        var taken = currentObjects.Select(item => item.Group).Where(group => group != null).ToHashSet();
        var label = swapView ? "view" : "copy";
        var group = $"{family} {label}";
        for (var n = 2; taken.Contains(group); n++) group = $"{family} {label} {n}";
        var (originals, copies) = CharacterRules.DuplicateRig(parts, group, family, swapView, 60, 0);
        // Keep each copy inside the page.
        var shift = swapView ? 0 : Math.Min(0, DocumentWidth - copies.Max(copy => copy.X + copy.Width));
        if (shift != 0) copies = copies.Select(copy => copy with { X = copy.X + shift }).ToArray();
        for (var i = 0; i < originals.Length; i++)
            if (!ReferenceEquals(originals[i], parts[i])) ReplaceObject(originals[i], keyEdits: false);
        currentObjects.AddRange(copies);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        foreach (var copy in copies) selectedObjects.Add(copy.Id);
        SelectedObjectId = copies[0].Id;
        history.Record(swapView ? "Duplicate as swap view" : "Duplicate rig", Capture());
        Changed();
    }

    /// <summary>
    /// Drops a face feature (eyes, mouth, ...) from the starter library onto the selected part, linked to it so it moves with it. With nothing selected it
    /// goes in the middle of the page. Every drawing of it is a swap set; cut between them with "Show this one here".
    /// </summary>
    public int AddFaceParts(FaceSet set)
    {
        if (!CanEditItems || IsPlaying) return 0;
        FinishStroke();
        var target = SelectedObject;
        var (x, y, width, height) = target != null
            ? (target.X, target.Y, target.Width, target.Height)
            : (DocumentWidth / 2 - DocumentWidth / 6, DocumentHeight / 2 - DocumentWidth / 6, DocumentWidth / 3, DocumentWidth / 3);
        var parts = FaceParts.Place(set, x, y, width, height, target?.Id, target?.Group);
        currentObjects.AddRange(parts);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        SelectedObjectId = parts[0].Id;
        selectedObjects.Add(parts[0].Id);
        history.Record($"Add {set.Name.ToLowerInvariant()} drawings", Capture());
        Changed();
        return parts.Length;
    }

    // ---- Characters and clips ----

    /// <summary>The selected objects (every part of a selected group).</summary>
    public IReadOnlyList<CanvasObject> SelectedObjectList =>
        currentObjects.Where(item => selectedObjects.Contains(item.Id) || item.Id == SelectedObjectId).ToList();

    public bool HasRigSelection => SelectedObjectList.Count > 0;

    /// <summary>Builds a character from the selected parts, with the animation they carry as its first clip.</summary>
    public Character? CharacterFromSelection(string name) => CharacterRules.FromObjects(name, SelectedObjectList);

    /// <summary>Captures how the selected parts look at the playhead as a pose clip.</summary>
    public AnimationClip? PoseFromSelection(string name) => ClipOps.CapturePose(SelectedObjectList, name, CurrentTick);

    /// <summary>Captures the animation on the selected parts, from the first key to the last, as a clip.</summary>
    public AnimationClip? ClipFromSelection(string name) => ClipOps.Capture(SelectedObjectList, name);

    /// <summary>Drops a character onto this layer at the middle of the page, grouped so it moves as one, and selects it.</summary>
    public void PlaceCharacter(Character character)
    {
        if (!CanEditItems || IsPlaying) return;
        FinishStroke();
        var taken = currentObjects.Select(item => item.Group).Where(group => group != null).ToHashSet();
        var group = character.Name;
        for (var n = 2; taken.Contains(group); n++) group = $"{character.Name} {n}";
        var parts = CharacterRules.Instantiate(character, DocumentWidth / 2, DocumentHeight / 2, DocumentWidth, DocumentHeight, group);
        currentObjects.AddRange(parts);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        foreach (var part in parts) selectedObjects.Add(part.Id);
        SelectedObjectId = parts[0].Id;
        history.Record($"Add {character.Name}", Capture());
        Changed();
    }

    /// <summary>Lays a clip onto the selected parts (matched by name) starting at the playhead. Returns how many parts it moved.</summary>
    public int ApplyClipToSelection(AnimationClip clip, double speed, int repeats, bool reversed)
    {
        if (!CanEditItems || IsPlaying) return 0;
        var targets = SelectedObjectList;
        var updated = ClipOps.Apply(targets, clip, CurrentTick, speed, repeats, reversed);
        var moved = 0;
        FinishStroke();
        for (var i = 0; i < targets.Count; i++)
        {
            if (ReferenceEquals(targets[i], updated[i])) continue;
            ReplaceObject(updated[i], keyEdits: false);
            moved++;
        }
        if (moved == 0) return 0;
        history.Record($"Apply {clip.Name}", Capture());
        Changed();
        return moved;
    }
}
