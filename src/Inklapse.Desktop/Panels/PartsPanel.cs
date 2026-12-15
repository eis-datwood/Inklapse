using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The Parts panel: every part on the layer as a tree of its parent links, like the hierarchy of a rig. Click to select (Ctrl adds), double-click to
/// rename, drag a part onto another to hang it from that one (or below the list to free it), toggle visibility, and reorder what draws in front.
/// </summary>
public sealed class PartsPanel : Border
{
    private const double RowHeight = 28;
    private const double Indent = 16;

    private readonly DrawingCanvas canvas;
    private readonly StackPanel rows = new();
    private readonly HashSet<Guid> collapsed = new();
    private readonly HashSet<string> expandedSets = new();
    private readonly List<(Border Row, CanvasObject Part)> built = new();
    private readonly TextBlock empty = new() { Text = "Draw shapes with the Pen to see them here. Drag a part onto another to link them.", TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#9FA8BC"), Margin = new Thickness(12), FontSize = 14 };

    private Guid? dragging;
    private Point dragStart;
    private bool dragActive;
    private Guid? dropTarget;
    private bool rebuilding;

    public PartsPanel(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        var up = Tool("▲", "Draw this part behind the one above it", () => canvas.MovePartOrder(-1));
        var down = Tool("▼", "Draw this part in front of the one below it", () => canvas.MovePartOrder(1));
        var free = Tool("Unlink", "Free the selected part from its parent", () => canvas.SetParentOfSelected(null));
        var duplicate = Tool("Duplicate rig", "Copy the selected parts, with their links, beside the originals", () => canvas.DuplicateRig(swapView: false));
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 6, LineSpacing = 6, Margin = new Thickness(8, 6) };
        foreach (var button in new[] { up, down, free, duplicate }) bar.Children.Add(button);
        var layout = new DockPanel();
        DockPanel.SetDock(bar, Avalonia.Controls.Dock.Bottom);
        layout.Children.Add(bar);
        layout.Children.Add(new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Child = layout;
        Background = Brush.Parse("#2B2B2B");
        canvas.DrawingChanged += Rebuild;
        Rebuild();
    }

    private static Button Tool(string text, string tip, Action action)
    {
        var button = new Button { Content = text, Padding = new Thickness(10, 3), FontSize = 13, MinHeight = 28 };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => action();
        return button;
    }

    private static string Glyph(string kind) => kind switch
    {
        ObjectKinds.Shape => "◇",
        ObjectKinds.Drawing => "✎",
        ObjectKinds.Text => "T",
        ObjectKinds.Image => "▣",
        ObjectKinds.Gradient => "▤",
        _ => "•"
    };

    private void Rebuild()
    {
        if (dragActive || rebuilding) return;
        rebuilding = true;
        rows.Children.Clear();
        built.Clear();
        var parts = canvas.PartObjects;
        if (parts.Count == 0) rows.Children.Add(empty);
        var ids = parts.Select(part => part.Id).ToHashSet();
        var children = parts.Where(part => part.Parent is { } parent && ids.Contains(parent)).GroupBy(part => part.Parent!.Value).ToDictionary(group => group.Key, group => group.ToList());
        // Front-most parts first, like the layer list, so a part's children read beneath it.
        // The drawings of one swap set (an eye's open, closed, happy...) are one row that expands, instead of a long list.
        void AddMany(IReadOnlyList<CanvasObject> items, int depth, Guid? owner)
        {
            var done = new HashSet<string>();
            foreach (var item in items)
            {
                if (item.SwapSet == null) { Add(item, depth); continue; }
                if (!done.Add(item.SwapSet)) continue;
                var members = items.Where(other => other.SwapSet == item.SwapSet).ToList();
                if (members.Count < 3) { foreach (var member in members) Add(member, depth); continue; }
                var key = $"{owner}|{item.SwapSet}";
                var open = expandedSets.Contains(key);
                AddSetRow(item.SwapSet, members, depth, open, () => { if (!expandedSets.Remove(key)) expandedSets.Add(key); Rebuild(); });
                if (open)
                {
                    // The drawings are named by what tells them apart ("Spiky", not "Hair Shared Spiky"), and the one showing is marked.
                    var labels = DrawingCanvas.DrawingLabels(members);
                    var showingNow = members.FirstOrDefault(member => member.Opacity > 0.5) ?? members[0];
                    for (var i = 0; i < members.Count; i++) Add(members[i], depth + 1, labels[i] + (members[i].Id == showingNow.Id ? "   (showing)" : ""));
                }
            }
        }
        void Add(CanvasObject part, int depth, string? label = null)
        {
            var kids = children.GetValueOrDefault(part.Id) ?? new List<CanvasObject>();
            AddRow(part, depth, kids.Count > 0, label);
            if (kids.Count == 0 || collapsed.Contains(part.Id)) return;
            AddMany(kids, depth + 1, part.Id);
        }
        AddMany(parts.Where(part => part.Parent is not { } parent || !ids.Contains(parent)).ToList(), 0, null);
        rebuilding = false;
    }

    /// <summary>One row for a whole swap set: its name, the drawing showing now and how many there are. The arrow shows or hides the drawings; clicking selects them all.</summary>
    private void AddSetRow(string setName, IReadOnlyList<CanvasObject> members, int depth, bool open, Action toggle)
    {
        var selected = members.Any(member => canvas.IsPartSelected(member.Id));
        var row = new Border
        {
            Height = RowHeight, Padding = new Thickness(6 + depth * Indent, 0, 8, 0), Cursor = new Cursor(StandardCursorType.Hand),
            Background = Brush.Parse(selected ? "#2F4F8F" : "#00000000")
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("30,*,Auto") };
        var arrow = new TextBlock { Text = open ? "▾" : "▸", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brush.Parse("#B9C0CE"), FontSize = 17 };
        var arrowBox = new Border { Background = Brush.Parse("#00000000"), Child = arrow, Margin = new Thickness(-4, 0, 2, 0), CornerRadius = new CornerRadius(4), Cursor = new Cursor(StandardCursorType.Hand) };
        ToolTip.SetTip(arrowBox, open ? "Hide the drawings" : "Show the drawings");
        arrowBox.PointerEntered += (_, _) => arrowBox.Background = Brush.Parse("#33FFFFFF");
        arrowBox.PointerExited += (_, _) => arrowBox.Background = Brush.Parse("#00000000");
        arrowBox.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(arrowBox).Properties.IsLeftButtonPressed) return; toggle(); e.Handled = true; };
        var showing = members.FirstOrDefault(member => member.Opacity > 0.5) ?? members[0];
        var label = showing.Name ?? "";
        if (label.StartsWith(setName, StringComparison.OrdinalIgnoreCase)) label = label[setName.Length..].Trim();
        var name = new TextBlock
        {
            Text = setName, VerticalAlignment = VerticalAlignment.Center, FontSize = 14, Foreground = Brush.Parse("#F0F0F0"), TextTrimming = TextTrimming.CharacterEllipsis
        };
        var detail = new TextBlock
        {
            Text = $"{label}  ·  {members.Count} drawings", VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = Brush.Parse("#7FD1B9"),
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 0, 0)
        };
        Grid.SetColumn(name, 1); Grid.SetColumn(detail, 2);
        foreach (var control in new Control[] { arrowBox, name, detail }) grid.Children.Add(control);
        row.Child = grid;
        ToolTip.SetTip(row, "A swap set: several drawings of one part, one showing at a time. Click to select them all.");
        row.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
            var ids = members.Select(member => member.Id).ToList();
            var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            canvas.SelectParts(ctrl ? canvas.SelectedPartIds.Union(ids).ToList() : ids);
            e.Handled = true;
        };
        rows.Children.Add(row);
    }

    private void AddRow(CanvasObject part, int depth, bool hasChildren, string? label = null)
    {
        var selected = canvas.IsPartSelected(part.Id);
        var row = new Border
        {
            Height = RowHeight, Padding = new Thickness(6 + depth * Indent, 0, 8, 0), Cursor = new Cursor(StandardCursorType.Hand),
            Background = Brush.Parse(selected ? "#2F4F8F" : "#00000000"), Tag = part.Id
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("30,20,*,Auto,Auto") };
        var arrow = new TextBlock { Text = hasChildren ? (collapsed.Contains(part.Id) ? "▸" : "▾") : "", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Brush.Parse("#B9C0CE"), FontSize = 17 };
        // The whole cell (as wide as the column and as tall as the row) is the click target, not just the glyph.
        var arrowBox = new Border { Background = Brush.Parse("#00000000"), Child = arrow, Margin = new Thickness(-4, 0, 2, 0), CornerRadius = new CornerRadius(4) };
        if (hasChildren)
        {
            arrowBox.Cursor = new Cursor(StandardCursorType.Hand);
            ToolTip.SetTip(arrowBox, collapsed.Contains(part.Id) ? "Expand" : "Collapse");
            arrowBox.PointerEntered += (_, _) => arrowBox.Background = Brush.Parse("#33FFFFFF");
            arrowBox.PointerExited += (_, _) => arrowBox.Background = Brush.Parse("#00000000");
            arrowBox.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(arrowBox).Properties.IsLeftButtonPressed) return;
                if (!collapsed.Remove(part.Id)) collapsed.Add(part.Id);
                Rebuild();
                e.Handled = true;
            };
        }
        var icon = new TextBlock { Text = Glyph(part.Kind), VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse(part.Hidden ? "#6A7080" : "#B7AFFA"), FontSize = 14 };
        var name = new TextBlock
        {
            Text = label ?? (string.IsNullOrWhiteSpace(part.Name) ? part.Kind : part.Name), VerticalAlignment = VerticalAlignment.Center, FontSize = 14,
            Foreground = Brush.Parse(part.Hidden ? "#6A7080" : "#F0F0F0"), TextTrimming = TextTrimming.CharacterEllipsis
        };
        var badges = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) };
        if (part.SwapSet != null) badges.Children.Add(Badge("⇄", $"Swap set: {part.SwapSet}", "#7FD1B9"));
        if (part.Tweens is { Length: > 0 }) badges.Children.Add(Badge("◆", "Has keyframes", "#FFC65C"));
        if (part.ClipToParent) badges.Children.Add(Badge("◩", "Clipped to its parent", "#B7AFFA"));
        var eye = new TextBlock { Text = part.Hidden ? "○" : "◉", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse(part.Hidden ? "#6A7080" : "#D8D8D8"), FontSize = 15, Cursor = new Cursor(StandardCursorType.Hand), Margin = new Thickness(4, 0, 0, 0) };
        ToolTip.SetTip(eye, part.Hidden ? "Show this part" : "Hide this part");
        eye.PointerPressed += (_, e) => { canvas.SetPartHidden(part.Id, !part.Hidden); e.Handled = true; };
        Grid.SetColumn(icon, 1); Grid.SetColumn(name, 2); Grid.SetColumn(badges, 3); Grid.SetColumn(eye, 4);
        foreach (var control in new Control[] { arrowBox, icon, name, badges, eye }) grid.Children.Add(control);
        row.Child = grid;
        ToolTip.SetTip(row, null);

        row.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
            if (e.ClickCount >= 2) { BeginRename(row, grid, name, part); e.Handled = true; return; }
            var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var current = canvas.SelectedPartIds;
            canvas.SelectParts(ctrl ? (current.Contains(part.Id) ? current.Where(id => id != part.Id) : current.Append(part.Id)).ToList() : new List<Guid> { part.Id });
            dragging = part.Id;
            dragStart = e.GetPosition(rows);
            dragActive = false;
            e.Pointer.Capture(row);
            e.Handled = true;
        };
        row.PointerMoved += (_, e) => DragMoved(e);
        row.PointerReleased += (_, e) => DragEnded(e);
        row.PointerCaptureLost += (_, _) => { if (dragActive) CancelDrag(); };
        rows.Children.Add(row);
        built.Add((row, part));
    }

    private static Control Badge(string text, string tip, string color)
    {
        var badge = new TextBlock { Text = text, Foreground = Brush.Parse(color), FontSize = 13 };
        ToolTip.SetTip(badge, tip);
        return badge;
    }

    private void BeginRename(Border row, Grid grid, TextBlock name, CanvasObject part)
    {
        var box = new TextBox { Text = part.Name ?? "", Padding = new Thickness(4, 0), MinHeight = 22, Height = 24, FontSize = 14 };
        Grid.SetColumn(box, 2);
        grid.Children.Remove(name);
        grid.Children.Add(box);
        box.AttachedToVisualTree += (_, _) => { box.Focus(); box.SelectAll(); };
        void Done(bool commit)
        {
            if (commit && !string.IsNullOrWhiteSpace(box.Text)) canvas.RenameItem("o:" + part.Id.ToString("N"), box.Text.Trim());
            Rebuild();
        }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Done(true); e.Handled = true; } else if (e.Key == Key.Escape) { Done(false); e.Handled = true; } };
        box.LostFocus += (_, _) => Done(true);
    }

    // ---- Drag a part onto another to link them ----

    private void DragMoved(PointerEventArgs e)
    {
        if (dragging is not { } source) return;
        var at = e.GetPosition(rows);
        if (!dragActive && (Math.Abs(at.X - dragStart.X) > 6 || Math.Abs(at.Y - dragStart.Y) > 6)) dragActive = true;
        if (!dragActive) return;
        var target = RowAt(at);
        dropTarget = target is { } id && id != source && !canvas.IsDescendantOf(id, source) ? id : null;
        foreach (var (row, part) in built)
            row.Background = Brush.Parse(part.Id == dropTarget ? "#3E7A5A" : canvas.IsPartSelected(part.Id) ? "#2F4F8F" : "#00000000");
        e.Handled = true;
    }

    private Guid? RowAt(Point at)
    {
        foreach (var (row, part) in built)
            if (at.Y >= row.Bounds.Top && at.Y < row.Bounds.Bottom) return part.Id;
        return null;
    }

    private void DragEnded(PointerReleasedEventArgs e)
    {
        if (dragging is not { } source) return;
        var wasDrag = dragActive;
        var target = dropTarget;
        var below = wasDrag && RowAt(e.GetPosition(rows)) == null;
        e.Pointer.Capture(null);
        dragging = null; dragActive = false; dropTarget = null;
        if (wasDrag && target is { } parent) canvas.SetParentOf(source, parent);
        else if (below) canvas.SetParentOf(source, null);
        else Rebuild();
    }

    private void CancelDrag()
    {
        dragging = null; dragActive = false; dropTarget = null;
        Rebuild();
    }
}
