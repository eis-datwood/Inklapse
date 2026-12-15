using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop.Views;

/// <summary>
/// The Items list and multi-selection: every stroke and object of the active layer's drawing can be listed, selected, named, grouped,
/// moved and deleted. Strokes are identified by their point list; a group is just the name shared by its members' <c>Group</c> field.
/// </summary>
public sealed partial class DrawingCanvas
{
    /// <summary>One row of the Items list. Keys are "g:name" (a group), "s:index" (a stroke) or "o:id" (an object).</summary>
    public readonly record struct ItemRow(string Key, string Label, string Detail, int Depth, bool IsGroup, bool Selected);

    private readonly HashSet<List<Point>> selectedStrokes = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Guid> selectedObjects = new();

    public bool HasItemSelection => selectedStrokes.Count + selectedObjects.Count > 0;
    public int SelectedItemCount => selectedStrokes.Count + selectedObjects.Count;

    /// <summary>The name of the active layer, for the Items list heading.</summary>
    public string ActiveLayerName => Active.Name;

    private sealed record ItemEntry(string Key, string? Group, string Label, string Detail, bool Selected);

    private bool IsListable(CanvasObject item) => !ObjectKinds.IsMark(item.Kind) && item.Kind != ObjectKinds.Fill;

    private ItemEntry StrokeEntry(int index)
    {
        var style = currentStyles[index];
        var label = string.IsNullOrWhiteSpace(style.Name) ? $"Stroke {index + 1}" : style.Name!;
        return new ItemEntry("s:" + index, string.IsNullOrEmpty(style.Group) ? null : style.Group, label, $"{style.Color} · {style.Width:0.#}px · {strokes[index].Count} pts", selectedStrokes.Contains(strokes[index]));
    }

    private static ItemEntry ObjectEntry(CanvasObject item, bool selected)
    {
        var label = !string.IsNullOrWhiteSpace(item.Name) ? item.Name!
            : item.Kind == ObjectKinds.Text ? "Text “" + (item.Text is { Length: > 18 } text ? text[..18] + "…" : item.Text) + "”"
            : item.Kind;
        return new ItemEntry("o:" + item.Id.ToString("N"), string.IsNullOrEmpty(item.Group) ? null : item.Group, label, item.Kind, selected);
    }

    /// <summary>The active layer's drawing as list rows, front to back, with each group's members listed under its heading.</summary>
    public IReadOnlyList<ItemRow> ItemRows()
    {
        var count = strokes.Count;
        var objects = currentObjects.Where(IsListable).ToList();
        var bottomToTop = new List<ItemEntry>();
        for (var position = 0; position <= count; position++)
        {
            foreach (var item in objects)
                if (ObjectKinds.StackPosition(item, count) == position) bottomToTop.Add(ObjectEntry(item, selectedObjects.Contains(item.Id)));
            if (position < count) bottomToTop.Add(StrokeEntry(position));
        }
        bottomToTop.Reverse();

        var members = bottomToTop.Where(entry => entry.Group != null).GroupBy(entry => entry.Group!).ToDictionary(group => group.Key, group => group.ToList());
        var rows = new List<ItemRow>(bottomToTop.Count + members.Count);
        var shown = new HashSet<string>();
        foreach (var entry in bottomToTop)
        {
            if (entry.Group == null) { rows.Add(new ItemRow(entry.Key, entry.Label, entry.Detail, 0, false, entry.Selected)); continue; }
            if (!shown.Add(entry.Group)) continue;
            var group = members[entry.Group];
            rows.Add(new ItemRow("g:" + entry.Group, entry.Group, $"Group · {group.Count} items", 0, true, group.All(member => member.Selected)));
            rows.AddRange(group.Select(member => new ItemRow(member.Key, member.Label, member.Detail, 1, false, member.Selected)));
        }
        return rows;
    }

    private void ClearItemSelection()
    {
        selectedStrokes.Clear();
        selectedObjects.Clear();
    }

    /// <summary>Keeps the single-object selection (used by the inspector and handles) in step with the item selection.</summary>
    private void SyncPrimarySelection()
    {
        selectedObjectId = selectedStrokes.Count == 0 && selectedObjects.Count == 1 ? selectedObjects.First() : null;
    }

    private void SelectEntryMembers(string? group, List<Point>? stroke, Guid? objectId)
    {
        if (string.IsNullOrEmpty(group))
        {
            if (stroke != null) selectedStrokes.Add(stroke);
            if (objectId is { } id)
            {
                selectedObjects.Add(id);
                // The drawings of a swap set (an eye's open, closed and happy versions) move together, so none is left behind.
                if (currentObjects.FirstOrDefault(item => item.Id == id)?.SwapSet is { } swap)
                    foreach (var mate in currentObjects.Where(item => item.SwapSet == swap && !item.Hidden)) selectedObjects.Add(mate.Id);
            }
            return;
        }
        for (var i = 0; i < strokes.Count; i++)
            if (currentStyles[i].Group == group) selectedStrokes.Add(strokes[i]);
        foreach (var item in currentObjects)
            if (item.Group == group && IsListable(item)) selectedObjects.Add(item.Id);
    }

    /// <summary>Selects exactly the listed rows (a group row selects all its members).</summary>
    public void SelectKeys(IEnumerable<string> keys)
    {
        ClearItemSelection();
        foreach (var key in keys)
        {
            if (key.StartsWith("g:")) SelectEntryMembers(key[2..], null, null);
            else if (key.StartsWith("s:") && int.TryParse(key.AsSpan(2), out var index) && index >= 0 && index < strokes.Count) selectedStrokes.Add(strokes[index]);
            else if (key.StartsWith("o:") && Guid.TryParseExact(key[2..], "N", out var id) && currentObjects.Any(item => item.Id == id)) selectedObjects.Add(id);
        }
        SyncPrimarySelection();
        Changed();
    }

    public void ClearItemSelectionAndRefresh()
    {
        if (!HasItemSelection) return;
        SelectedObjectId = null;
        Changed();
    }

    // ---- Grouping, naming and deleting ----

    private bool CanEditItems => !Active.Locked && Active.Visible;

    /// <summary>Grouping needs two or more items, and is pointless when they already are exactly one group.</summary>
    public bool CanGroup => CanEditItems && SelectedItemCount >= 2 && !SelectionIsExactlyOneGroup();

    private bool SelectionIsExactlyOneGroup()
    {
        var groups = SelectedGroups();
        if (groups.Count != 1) return false;
        var name = groups.First();
        var members = 0;
        for (var i = 0; i < strokes.Count; i++)
            if (currentStyles[i].Group == name)
            {
                if (!selectedStrokes.Contains(strokes[i])) return false;
                members++;
            }
        foreach (var item in currentObjects)
            if (item.Group == name && IsListable(item))
            {
                if (!selectedObjects.Contains(item.Id)) return false;
                members++;
            }
        return members == SelectedItemCount;
    }

    public bool CanUngroup => CanEditItems && SelectedGroups().Count > 0;

    private HashSet<string> SelectedGroups()
    {
        var groups = new HashSet<string>();
        for (var i = 0; i < strokes.Count; i++)
            if (selectedStrokes.Contains(strokes[i]) && !string.IsNullOrEmpty(currentStyles[i].Group)) groups.Add(currentStyles[i].Group!);
        foreach (var item in currentObjects)
            if (selectedObjects.Contains(item.Id) && !string.IsNullOrEmpty(item.Group)) groups.Add(item.Group!);
        return groups;
    }

    private HashSet<string> AllGroupNames()
    {
        var names = new HashSet<string>(currentStyles.Where(style => !string.IsNullOrEmpty(style.Group)).Select(style => style.Group!));
        foreach (var item in currentObjects) if (!string.IsNullOrEmpty(item.Group)) names.Add(item.Group!);
        return names;
    }

    private void SetGroupOfSelection(string? name)
    {
        for (var i = 0; i < strokes.Count; i++)
            if (selectedStrokes.Contains(strokes[i])) currentStyles[i] = currentStyles[i] with { Group = name };
        foreach (var item in currentObjects.Where(o => selectedObjects.Contains(o.Id)).ToList()) ReplaceObject(item with { Group = name });
    }

    /// <summary>Puts the selected strokes and objects into one group, so they select and move together.</summary>
    public void GroupSelection()
    {
        if (!CanGroup) return;
        FinishStroke();
        var taken = AllGroupNames();
        var number = 1;
        while (taken.Contains($"Group {number}")) number++;
        SetGroupOfSelection($"Group {number}");
        history.Record("Group items", Capture());
        Changed();
    }

    public bool CanRemoveFromGroup => CanEditItems && SelectedGroups().Count > 0;

    /// <summary>Takes the selected items out of their group, leaving the rest of the group together (a group left with one item is dissolved).</summary>
    public void RemoveSelectionFromGroup()
    {
        if (!CanRemoveFromGroup) return;
        FinishStroke();
        SetGroupOfSelection(null);
        var counts = new Dictionary<string, int>();
        foreach (var style in currentStyles.Where(style => !string.IsNullOrEmpty(style.Group))) counts[style.Group!] = counts.GetValueOrDefault(style.Group!) + 1;
        foreach (var item in currentObjects.Where(item => !string.IsNullOrEmpty(item.Group))) counts[item.Group!] = counts.GetValueOrDefault(item.Group!) + 1;
        var lonely = counts.Where(pair => pair.Value < 2).Select(pair => pair.Key).ToHashSet();
        for (var i = 0; i < strokes.Count; i++)
            if (currentStyles[i].Group is { } g && lonely.Contains(g)) currentStyles[i] = currentStyles[i] with { Group = null };
        foreach (var item in currentObjects.Where(o => o.Group != null && lonely.Contains(o.Group)).ToList()) ReplaceObject(item with { Group = null });
        history.Record("Remove from group", Capture());
        Changed();
    }

    /// <summary>Dissolves every group that has a selected member, keeping the items.</summary>
    public void UngroupSelection()
    {
        if (!CanUngroup) return;
        FinishStroke();
        var groups = SelectedGroups();
        for (var i = 0; i < strokes.Count; i++)
            if (currentStyles[i].Group is { } g && groups.Contains(g)) currentStyles[i] = currentStyles[i] with { Group = null };
        foreach (var item in currentObjects.Where(o => o.Group != null && groups.Contains(o.Group)).ToList()) ReplaceObject(item with { Group = null });
        // The items are separate now, so drop the shared selection box instead of leaving them dragging as one.
        SelectedObjectId = null;
        history.Record("Ungroup items", Capture());
        Changed();
    }

    /// <summary>Renames a stroke, an object, or (renaming its members) a group. A blank name restores the default.</summary>
    public void RenameItem(string key, string name)
    {
        name = name.Trim();
        if (name.Length > 100) name = name[..100];
        FinishStroke();
        if (key.StartsWith("g:"))
        {
            var old = key[2..];
            if (name.Length == 0 || name == old) return;
            for (var i = 0; i < strokes.Count; i++)
                if (currentStyles[i].Group == old) currentStyles[i] = currentStyles[i] with { Group = name };
            foreach (var item in currentObjects.Where(o => o.Group == old).ToList()) ReplaceObject(item with { Group = name });
        }
        else if (key.StartsWith("s:") && int.TryParse(key.AsSpan(2), out var index) && index >= 0 && index < strokes.Count)
        {
            var value = name.Length == 0 ? null : name;
            if (currentStyles[index].Name == value) return;
            currentStyles[index] = currentStyles[index] with { Name = value };
        }
        else if (key.StartsWith("o:") && Guid.TryParseExact(key[2..], "N", out var id) && currentObjects.FirstOrDefault(o => o.Id == id) is { } target)
        {
            var value = name.Length == 0 ? null : name;
            if (target.Name == value) return;
            ReplaceObject(target with { Name = value });
        }
        else return;
        history.Record("Rename item", Capture());
        Changed();
    }

    /// <summary>Deletes every selected stroke and object.</summary>
    public void DeleteSelectedItems()
    {
        if (!HasItemSelection || !CanEditItems) return;
        FinishStroke();
        var removed = currentObjects.RemoveAll(item => selectedObjects.Contains(item.Id));
        for (var i = strokes.Count - 1; i >= 0; i--)
        {
            if (!selectedStrokes.Contains(strokes[i])) continue;
            strokes.RemoveAt(i);
            currentStyles.RemoveAt(i);
            ShiftErasures(i, -1);
            removed++;
        }
        strokeGeometryCache.Clear(); stampCache.Clear();
        SelectedObjectId = null;
        if (removed == 0) { Changed(); return; }
        history.Record("Delete items", Capture());
        Changed();
    }

    // ---- Selecting and moving on the canvas ----

    private IPointer? itemDragPointer;
    private Point itemDragStart;
    private List<(int Index, List<Point> Points)> itemDragStrokes = new();
    private List<CanvasObject> itemDragObjects = new();
    private Rect itemDragBounds;
    private bool itemDragMoved;

    /// <summary>
    /// Select tool: clicking a stroke (or any member of a group) selects it, Shift adds to the selection, and dragging moves everything selected.
    /// Returns false when the click should be handled as a plain single-object click (handles, resizing, text editing).
    /// </summary>
    private bool TryPressItems(PointerPressedEventArgs e, Point position, Point documentPoint)
    {
        if (PivotMode && SelectedObject != null && !IsPlaying && !LayerBlocksEditing())
        {
            SetPivotAt(documentPoint);
            e.Handled = true;
            return true;
        }
        if (TryStartItemTransform(e, documentPoint)) return true;
        var selected = SelectedObject;
        if (selected != null)
        {
            var rect = ObjectRect(selected, Page);
            if (IsOnRotationHandle(selected, documentPoint) || ResizeCorner(rect, RotatePoint(position, rect.Center, -selected.Rotation)) >= 0) return false;
        }
        var hitObject = currentObjects.LastOrDefault(item => HitsObject(item, documentPoint));
        // A hidden anchor (a pair of eyes) is selected: grabbing anything that hangs from it drags the anchor, so both move together.
        if (selected is { Hidden: true } anchor && !e.KeyModifiers.HasFlag(KeyModifiers.Shift) &&
            ((hitObject != null && IsDescendantOf(hitObject.Id, anchor.Id)) || new Rect(anchor.X, anchor.Y, anchor.Width, anchor.Height).Inflate(6 / Scale).Contains(documentPoint)))
        {
            SelectWithDescendants(anchor);
            BeginItemDrag(e, documentPoint);
            Changed();
            return true;
        }
        var strokeIndex = StrokeIndexAt(documentPoint);
        var useObject = hitObject != null && (strokeIndex < 0 || ObjectKinds.StackPosition(hitObject, strokes.Count) > strokeIndex);
        // Inside the selection box, something behind it that is not selected does not take over the click.
        if ((useObject || strokeIndex >= 0) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift) && PointInSelectionBox(documentPoint) &&
            !(useObject ? selectedObjects.Contains(hitObject!.Id) : selectedStrokes.Contains(strokes[strokeIndex])))
        {
            useObject = false;
            strokeIndex = -1;
        }
        if (!useObject && strokeIndex < 0)
        {
            // Pressing in the empty part of the selection box still grabs the selection.
            if (!PointInSelectionBox(documentPoint)) return false;
            BeginItemDrag(e, documentPoint);
            return true;
        }

        var group = useObject ? hitObject!.Group : currentStyles[strokeIndex].Group;
        var already = useObject ? selectedObjects.Contains(hitObject!.Id) : selectedStrokes.Contains(strokes[strokeIndex]);
        var add = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (!already || add)
        {
            if (!add) ClearItemSelection();
            SelectEntryMembers(group, useObject ? null : strokes[strokeIndex], useObject ? hitObject!.Id : null);
            SyncPrimarySelection();
        }
        // Double-click a shape to edit its points (the same as picking the Node tool with it selected).
        if (useObject && e.ClickCount >= 2 && hitObject is { Kind: ObjectKinds.Shape, Nodes: not null, SwapSet: null })
        {
            ClearItemSelection();
            selectedObjectId = hitObject.Id;
            selectedObjects.Add(hitObject.Id);
            Tool = DrawingTool.NodeEdit;
            Changed();
            e.Handled = true;
            return true;
        }
        // A part with others hanging from it (a head with its face) is dragged together with them: a part that is not animated does not carry its children by itself.
        if (useObject && !add && currentObjects.Any(item => item.Parent == hitObject!.Id))
        {
            SelectWithDescendants(hitObject!);
            BeginItemDrag(e, documentPoint);
            Changed();
            return true;
        }
        if (useObject && string.IsNullOrEmpty(group) && SelectedItemCount == 1)
        {
            // A lone object keeps its handles: hand over to the ordinary object drag.
            selectedObjectId = hitObject!.Id;
            BeginObjectDrag(e, position, documentPoint, hitObject, false);
            Changed();
            return true;
        }
        BeginItemDrag(e, documentPoint);
        Changed();
        return true;
    }

    /// <summary>
    /// Select tool: right-clicking a stroke, object or group selects it (if it is not already selected) and offers group commands,
    /// like most drawing tools do.
    /// </summary>
    private bool TryShowItemMenu(PointerPressedEventArgs e, Point position, PointerPointProperties properties)
    {
        if (IsPlaying || Tool != DrawingTool.Select || !properties.IsRightButtonPressed || !Page.Contains(position) || LayerBlocksEditing()) return false;
        var point = DocumentPoint(position);
        var hitObject = currentObjects.LastOrDefault(item => HitsObject(item, point));
        var strokeIndex = StrokeIndexAt(point);
        var useObject = hitObject != null && (strokeIndex < 0 || ObjectKinds.StackPosition(hitObject, strokes.Count) > strokeIndex);
        // Inside the selection box, something behind it that is not selected does not take over the click.
        if ((useObject || strokeIndex >= 0) && PointInSelectionBox(point) &&
            !(useObject ? selectedObjects.Contains(hitObject!.Id) : selectedStrokes.Contains(strokes[strokeIndex])))
        {
            useObject = false;
            strokeIndex = -1;
        }
        var hasHit = useObject || strokeIndex >= 0;
        // Anywhere inside the box around the selection counts, not only on a stroke.
        if (!hasHit && !PointInSelectionBox(point)) return false;

        if (hasHit)
        {
            var already = useObject ? selectedObjects.Contains(hitObject!.Id) : selectedStrokes.Contains(strokes[strokeIndex]);
            if (!already)
            {
                ClearItemSelection();
                SelectEntryMembers(useObject ? hitObject!.Group : currentStyles[strokeIndex].Group, useObject ? null : strokes[strokeIndex], useObject ? hitObject!.Id : null);
                SyncPrimarySelection();
                Changed();
            }
        }

        var menu = new ContextMenu();
        if (useObject && hitObject!.Kind == ObjectKinds.Image && SelectedItemCount == 1)
            foreach (var entry in ImageMenuEntries(hitObject)) menu.Items.Add(entry);
        MenuItem Entry(string header, bool enabled, Action action)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (_, _) => action();
            return item;
        }
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Entry("Group", CanGroup, GroupSelection));
        menu.Items.Add(Entry("Ungroup", CanUngroup, UngroupSelection));
        menu.Items.Add(Entry("Remove from group", CanRemoveFromGroup, RemoveSelectionFromGroup));
        menu.Items.Add(new Separator());
        menu.Items.Add(Entry("Delete", HasItemSelection, DeleteSelectedItems));
        menu.Open(this);
        e.Handled = true;
        return true;
    }

    /// <summary>True when the point is inside the box drawn around a multi-item or stroke selection.</summary>
    private bool PointInSelectionBox(Point point) =>
        (selectedStrokes.Count > 0 || selectedObjects.Count > 1) && SelectionBounds() is { } bounds && bounds.Inflate(4 / Scale).Contains(point);

    private void BeginItemDrag(PointerPressedEventArgs e, Point documentPoint)
    {
        itemDragStrokes = Enumerable.Range(0, strokes.Count).Where(i => selectedStrokes.Contains(strokes[i])).Select(i => (i, strokes[i])).ToList();
        itemDragStyles = itemDragStrokes.Select(entry => currentStyles[entry.Item1]).ToList();
        itemTransform = ItemTransform.None;
        itemDragObjects = currentObjects.Where(item => selectedObjects.Contains(item.Id) && !FollowsMovingParent(item)).ToList();
        itemDragBounds = SelectionBounds() ?? default;
        BuildSnapTargets(selectedStrokes, selectedObjects);
        itemDragStart = documentPoint;
        itemDragMoved = false;
        itemDragPointer = e.Pointer;
        e.Pointer.Capture(this);
    }

    /// <summary>
    /// True when a selected part hangs from another selected part that will carry it. With Auto-key on, moving the parent after its first key keys a shift that
    /// its children follow, so moving the child as well would shift it twice. At or before the parent's first key the move redefines its rest pose, which
    /// children do not follow, and with Auto-key off nothing is keyed; in those cases every part is moved directly.
    /// </summary>
    private bool FollowsMovingParent(CanvasObject item)
    {
        if (!AutoKey) return false;
        var anchor = Active.Shared ? 0 : SelectedExposureStart;
        var current = item;
        for (var depth = 0; current.Parent is { } parentId && depth < 64; depth++)
        {
            var parent = currentObjects.FirstOrDefault(other => other.Id == parentId);
            if (parent == null) return false;
            var first = parent.Tweens?.FirstOrDefault(t => t.Property == Inklapse.Core.Animation.TweenProperties.X)?.Keys.FirstOrDefault()?.Time ?? anchor;
            if (selectedObjects.Contains(parent.Id) && CurrentTick > first + 1e-6) return true;
            current = parent;
        }
        return false;
    }

    /// <summary>The box around everything selected, in document coordinates.</summary>
    private Rect? SelectionBounds()
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        void Add(double x, double y) { minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
        for (var i = 0; i < strokes.Count; i++)
        {
            if (!selectedStrokes.Contains(strokes[i])) continue;
            var half = currentStyles[i].Width / 2;
            foreach (var point in strokes[i]) { Add(point.X - half, point.Y - half); Add(point.X + half, point.Y + half); }
        }
        foreach (var item in currentObjects)
        {
            if (!selectedObjects.Contains(item.Id)) continue;
            Add(item.X, item.Y);
            Add(item.X + item.Width, item.Y + item.Height);
        }
        return minX > maxX ? null : new Rect(minX, minY, maxX - minX, maxY - minY);
    }

    private bool MoveItemDrag(PointerEventArgs e)
    {
        if (e.Pointer != itemDragPointer) return false;
        if (itemTransform != ItemTransform.None)
        {
            ApplyItemTransform(DocumentPoint(e.GetPosition(this)), e.KeyModifiers);
            InvalidateVisual();
            e.Handled = true;
            return true;
        }
        var raw = DocumentPoint(e.GetPosition(this)) - itemDragStart;
        // Strokes must stay on the page, so a selection with strokes stops at the edge together. Objects alone may go off the page, onto the pasteboard.
        var pasteboard = itemDragStrokes.Count == 0;
        double MinDx() => pasteboard ? PasteboardMinX - itemDragBounds.Left : -Math.Max(0, itemDragBounds.Left);
        double MaxDx() => pasteboard ? PasteboardMaxX - itemDragBounds.Right : Math.Max(0, DocumentWidth - itemDragBounds.Right);
        double MinDy() => pasteboard ? PasteboardMinY - itemDragBounds.Top : -Math.Max(0, itemDragBounds.Top);
        double MaxDy() => pasteboard ? PasteboardMaxY - itemDragBounds.Bottom : Math.Max(0, DocumentHeight - itemDragBounds.Bottom);
        var dx = Math.Clamp(raw.X, MinDx(), MaxDx());
        var dy = Math.Clamp(raw.Y, MinDy(), MaxDy());
        var (snapX, snapY) = SnapMove(new Rect(itemDragBounds.X + dx, itemDragBounds.Y + dy, itemDragBounds.Width, itemDragBounds.Height), !e.KeyModifiers.HasFlag(KeyModifiers.Alt));
        dx = Math.Clamp(dx + snapX, MinDx(), MaxDx());
        dy = Math.Clamp(dy + snapY, MinDy(), MaxDy());
        ApplyItemOffset(dx, dy);
        itemDragMoved |= dx != 0 || dy != 0;
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private void ApplyItemOffset(double dx, double dy)
    {
        selectedStrokes.Clear();
        foreach (var (index, original) in itemDragStrokes)
        {
            if (index >= strokes.Count) continue;
            // Finished strokes are shared with history snapshots, so a moved stroke is a new list.
            var moved = original.Select(point => new Point(Math.Clamp(point.X + dx, 0, DocumentWidth), Math.Clamp(point.Y + dy, 0, DocumentHeight))).ToList();
            strokes[index] = moved;
            selectedStrokes.Add(moved);
        }
        foreach (var original in itemDragObjects) ReplaceObject(original with { X = original.X + dx, Y = original.Y + dy });
    }

    private bool ReleaseItemDrag(PointerReleasedEventArgs e)
    {
        if (e.Pointer != itemDragPointer) return false;
        FinishItemDrag();
        e.Handled = true;
        return true;
    }

    private void FinishItemDrag()
    {
        if (itemDragPointer == null) return;
        var pointer = itemDragPointer;
        itemDragPointer = null;
        ClearGuides();
        strokeGeometryCache.Clear(); stampCache.Clear();
        if (itemDragMoved) history.Record(itemTransform switch { ItemTransform.Scale => "Scale items", ItemTransform.Rotate => "Rotate items", _ => "Move items" }, Capture());
        itemDragMoved = false;
        itemTransform = ItemTransform.None;
        pointer.Capture(null);
        Changed();
    }

    /// <summary>Outlines the strokes and objects that are selected, and the box around them all.</summary>
    private void DrawItemSelection(DrawingContext context, Rect page)
    {
        if (selectedStrokes.Count == 0 && selectedObjects.Count < 2) return;
        var accent = Brush.Parse("#6258DC");
        var faint = new Pen(accent, 1, DashStyle.Dash);
        for (var i = 0; i < strokes.Count; i++)
        {
            if (!selectedStrokes.Contains(strokes[i])) continue;
            var stroke = strokes[i];
            var half = currentStyles[i].Width / 2;
            var box = new Rect(stroke.Min(p => p.X) - half, stroke.Min(p => p.Y) - half, stroke.Max(p => p.X) - stroke.Min(p => p.X) + half * 2, stroke.Max(p => p.Y) - stroke.Min(p => p.Y) + half * 2);
            context.DrawRectangle(null, faint, new Rect(page.X + box.X * Scale, page.Y + box.Y * Scale, box.Width * Scale, box.Height * Scale));
        }
        foreach (var item in currentObjects)
            if (selectedObjects.Contains(item.Id)) context.DrawRectangle(null, faint, ObjectRect(item, page));
        if (SelectionBounds() is { } bounds)
        {
            var rect = new Rect(page.X + bounds.X * Scale, page.Y + bounds.Y * Scale, bounds.Width * Scale, bounds.Height * Scale).Inflate(3);
            context.DrawRectangle(null, new Pen(accent, 2), rect);
        }
        DrawItemHandles(context, page);
        DrawPivot(context, page);
    }
}
