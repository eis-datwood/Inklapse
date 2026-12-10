using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The Layers panel: the stack from top to bottom, with a visibility box, a name, and a lock for each layer; buttons to add, duplicate,
/// delete and reorder; and the opacity of the selected layer. A layer marked "shared" shows the same drawing on every frame.
/// </summary>
public sealed class LayersPanel : UserControl
{
    private const string ActiveColor = "#4B4F7A";
    private const string SharedMark = "∞";

    private readonly DrawingCanvas canvas;
    private readonly StackPanel list = new() { Spacing = 2 };
    private readonly Slider opacity = new() { Minimum = 0, Maximum = 100, Width = 150, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock opacityValue = new() { Width = 44, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 };
    private readonly ComboBox blend = new() { Width = 170, FontSize = 14 };
    private readonly CheckBox paintMask = new() { Content = "Paint on mask", FontSize = 14 };
    private readonly List<Border> rows = new();
    private readonly TextBlock itemsHeader = new() { FontSize = 14, FontWeight = FontWeight.SemiBold, Margin = new Thickness(8, 6, 8, 2), Foreground = Brush.Parse("#B7AFFA") };
    private readonly ListBox items = new() { SelectionMode = SelectionMode.Multiple | SelectionMode.Toggle, MaxHeight = 190, Background = Brush.Parse("#20242E") };
    private readonly TextBox itemName = new() { PlaceholderText = "Name", FontSize = 14, MinWidth = 150 };
    private readonly Button groupButton = new() { Content = "Group", FontSize = 14, Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 4, 4) };
    private readonly Button ungroupButton = new() { Content = "Ungroup", FontSize = 14, Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 4, 4) };
    private readonly Button deleteItems = new() { Content = "Delete", FontSize = 14, Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 4, 4) };
    private IReadOnlyList<DrawingCanvas.ItemRow> itemRows = Array.Empty<DrawingCanvas.ItemRow>();
    private string itemStructure = "";
    private readonly HashSet<string> collapsedGroups = new();
    private Control itemsSection = null!;
    private int itemsPlacedFor = -1;
    private string structure = "";
    private bool refreshing;

    public LayersPanel(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        Background = Brush.Parse("#252A35");
        Content = BuildLayout();
        opacity.ValueChanged += (_, _) =>
        {
            if (refreshing) return;
            opacityValue.Text = $"{opacity.Value:0}%";
            canvas.SetLayerOpacity(canvas.ActiveLayer, opacity.Value / 100, commit: false);
        };
        // One undo step per drag, recorded when the slider is let go.
        opacity.AddHandler(PointerReleasedEvent, (_, _) => canvas.SetLayerOpacity(canvas.ActiveLayer, opacity.Value / 100, commit: true),
            Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        foreach (var mode in BlendModes.All) blend.Items.Add(BlendModes.Display(mode));
        blend.SelectionChanged += (_, _) =>
        {
            if (!refreshing && blend.SelectedIndex >= 0) canvas.SetLayerBlend(canvas.ActiveLayer, BlendModes.All[blend.SelectedIndex]);
        };
        paintMask.IsCheckedChanged += (_, _) => canvas.EditingMask = paintMask.IsChecked == true;
        items.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DrawingCanvas.ItemRow>((row, _) => BuildItemRow(row));
        items.SelectionChanged += (_, _) =>
        {
            if (refreshing) return;
            canvas.SelectKeys(items.SelectedItems?.OfType<DrawingCanvas.ItemRow>().Select(row => row.Key).ToList() ?? new List<string>());
        };
        itemName.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || SingleSelectedRow() is not { } row) return;
            canvas.RenameItem(row.Key, itemName.Text ?? "");
            canvas.Focus();
            e.Handled = true;
        };
        BuildItemMenu();
        groupButton.Click += (_, _) => canvas.GroupSelection();
        ungroupButton.Click += (_, _) => canvas.UngroupSelection();
        deleteItems.Click += (_, _) => canvas.DeleteSelectedItems();
        ToolTip.SetTip(groupButton, "Put the selected items into one group that selects and moves together");
        ToolTip.SetTip(ungroupButton, "Split the selected group back into separate items");
        ToolTip.SetTip(deleteItems, "Delete the selected items");
        ToolTip.SetTip(itemName, "Type a new name for the selected item or group and press Enter");
        ToolTip.SetTip(items, "Click to select, Ctrl or Shift+click for several, right-click (or press and hold) for more, such as Remove from group. With the Select tool, click strokes on the canvas and drag to move them");
        canvas.DrawingChanged += Refresh;
        Refresh();
    }

    /// <summary>Right-click (or press and hold) an item: remove it from its group, group, ungroup, rename or delete.</summary>
    private void BuildItemMenu()
    {
        MenuItem Entry(string header, Action action)
        {
            var entry = new MenuItem { Header = header };
            entry.Click += (_, _) => action();
            return entry;
        }
        var remove = Entry("Remove from group", canvas.RemoveSelectionFromGroup);
        var group = Entry("Group selected items", canvas.GroupSelection);
        var ungroup = Entry("Ungroup (dissolve the group)", canvas.UngroupSelection);
        var rename = Entry("Rename", () => { itemName.Focus(); itemName.SelectAll(); });
        var delete = Entry("Delete", canvas.DeleteSelectedItems);
        var menu = new ContextMenu { ItemsSource = new object[] { remove, group, ungroup, new Separator(), rename, delete } };
        menu.Opening += (_, _) =>
        {
            remove.IsEnabled = canvas.CanRemoveFromGroup;
            group.IsEnabled = canvas.CanGroup;
            ungroup.IsEnabled = canvas.CanUngroup;
            rename.IsEnabled = SingleSelectedRow() != null;
            delete.IsEnabled = canvas.HasItemSelection;
        };
        items.ContextMenu = menu;
    }

    /// <summary>The row the Name box renames: the one selected row, or a group when its heading and members are what is selected.</summary>
    private DrawingCanvas.ItemRow? SingleSelectedRow()
    {
        var selected = items.SelectedItems?.OfType<DrawingCanvas.ItemRow>().ToList() ?? new List<DrawingCanvas.ItemRow>();
        if (selected.Count == 1) return selected[0];
        var groups = selected.Where(row => row.IsGroup).ToList();
        return groups.Count == 1 && selected.All(row => row.IsGroup || row.Depth == 1) ? groups[0] : null;
    }

    private Control BuildItemRow(DrawingCanvas.ItemRow row) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(row.Depth * 18, 1, 0, 1),
        Children =
        {
            row.IsGroup ? GroupToggle(row) : new TextBlock { Text = "\u2022", Foreground = Brush.Parse("#B7AFFA"), VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = row.Label, FontSize = 14, FontWeight = row.IsGroup ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = row.Detail, FontSize = 12, Foreground = Brush.Parse("#8B93A5"), VerticalAlignment = VerticalAlignment.Center }
        }
    };

    /// <summary>The arrow in front of a group: a large touch target. Tap it to collapse the group to one row, or expand it again.</summary>
    private Control GroupToggle(DrawingCanvas.ItemRow row)
    {
        var collapsed = collapsedGroups.Contains(row.Label);
        var target = new Border
        {
            MinWidth = 48, MinHeight = 44, Margin = new Thickness(-6, -4, 0, -4), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand), VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = collapsed ? "\u25B6" : "\u25BC", FontSize = 18, Foreground = Brush.Parse("#D5D0FF"), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = "\u25A3", FontSize = 16, Foreground = Brush.Parse("#B7AFFA"), VerticalAlignment = VerticalAlignment.Center }
                }
            }
        };
        ToolTip.SetTip(target, "Collapse or expand this group");
        target.PointerPressed += (_, e) =>
        {
            if (!collapsedGroups.Remove(row.Label)) collapsedGroups.Add(row.Label);
            e.Handled = true;
            refreshing = true;
            RefreshItems();
            refreshing = false;
        };
        return target;
    }

    /// <summary>Rebuilds the Items list when what it shows changed, and otherwise only follows the canvas selection.</summary>
    private void RefreshItems()
    {
        var allRows = canvas.ItemRows();
        var itemCountText = allRows.Count(row => !row.IsGroup).ToString();
        var rowsNow = new List<DrawingCanvas.ItemRow>();
        var hidingMembers = false;
        foreach (var row in allRows)
        {
            if (row.IsGroup) hidingMembers = collapsedGroups.Contains(row.Label);
            else if (row.Depth == 0) hidingMembers = false;
            else if (hidingMembers) continue;
            rowsNow.Add(row);
        }
        var structureNow = canvas.ActiveLayer + "|" + string.Join('\n', rowsNow.Select(row => $"{row.Key}\t{row.Label}\t{row.Detail}\t{row.Depth}\t{(row.IsGroup && collapsedGroups.Contains(row.Label))}"));
        itemsHeader.Text = $"Items ({itemCountText})";
        if (structureNow != itemStructure)
        {
            itemStructure = structureNow;
            items.ItemsSource = rowsNow.ToList();
        }
        itemRows = rowsNow;
        for (var i = 0; i < itemRows.Count; i++)
        {
            var wanted = itemRows[i].Selected;
            if (wanted && !items.Selection.IsSelected(i)) items.Selection.Select(i);
            else if (!wanted && items.Selection.IsSelected(i)) items.Selection.Deselect(i);
        }
        groupButton.IsEnabled = canvas.CanGroup;
        ungroupButton.IsEnabled = canvas.CanUngroup;
        deleteItems.IsEnabled = canvas.HasItemSelection;
        if (SingleSelectedRow() is { } single) { if (!itemName.IsFocused) itemName.Text = single.IsGroup ? single.Key[2..] : single.Label; }
        else itemName.Text = "";
        itemName.IsEnabled = SingleSelectedRow() != null;
    }

    private Control BuildLayout()
    {
        var toolbar = new WrapPanel { Margin = new Thickness(6, 6, 6, 2) };
        toolbar.Children.Add(Tool("New", "Add a layer above the selected one", () => canvas.AddLayer(shared: false)));
        toolbar.Children.Add(Tool($"New {SharedMark}", "Add a shared layer: one drawing that shows on every frame, like a background", () => canvas.AddLayer(shared: true)));
        toolbar.Children.Add(Tool("Copy", "Duplicate the selected layer", () => canvas.DuplicateLayer(canvas.ActiveLayer)));
        toolbar.Children.Add(Tool("▲", "Move the selected layer up", () => canvas.MoveLayer(canvas.ActiveLayer, +1)));
        toolbar.Children.Add(Tool("▼", "Move the selected layer down", () => canvas.MoveLayer(canvas.ActiveLayer, -1)));
        toolbar.Children.Add(Tool("Delete", "Delete the selected layer", () => canvas.DeleteLayer(canvas.ActiveLayer)));

        var fade = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(8, 4),
            Children = { new TextBlock { Text = "Opacity", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, opacity, opacityValue }
        };
        var blendRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(8, 4),
            Children = { new TextBlock { Text = "Blend", FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Width = 44 }, blend }
        };
        ToolTip.SetTip(blend, "How this layer combines with the layers beneath it");
        ToolTip.SetTip(paintMask, "While on, the Pencil reveals and the Eraser hides this layer through its mask, instead of drawing and erasing");
        var maskRow = new WrapPanel { Margin = new Thickness(8, 2, 8, 6) };
        maskRow.Children.Add(paintMask);
        maskRow.Children.Add(Tool("Hide all", "Hide the whole layer, then paint back the parts to show", () => { canvas.FillMask(false); }));
        maskRow.Children.Add(Tool("Show all", "Show the whole layer through its mask", () => { canvas.FillMask(true); }));
        maskRow.Children.Add(Tool("Delete mask", "Remove this layer's mask on this frame", canvas.DeleteMask));
        var itemButtons = new WrapPanel { Margin = new Thickness(8, 2, 8, 4) };
        itemButtons.Children.Add(groupButton);
        itemButtons.Children.Add(ungroupButton);
        itemButtons.Children.Add(deleteItems);
        itemButtons.Children.Add(itemName);
        itemsSection = new Border
        {
            Margin = new Thickness(22, 0, 0, 4), Padding = new Thickness(0, 0, 0, 2), BorderBrush = Brush.Parse("#4B4F7A"), BorderThickness = new Thickness(2, 0, 0, 0),
            Child = new StackPanel { Children = { itemsHeader, new Border { Child = items, Margin = new Thickness(6, 0), CornerRadius = new CornerRadius(4) }, itemButtons } }
        };
        var controls = new StackPanel { Children = { fade, blendRow, maskRow } };
        var layout = new DockPanel();
        DockPanel.SetDock(toolbar, Avalonia.Controls.Dock.Top);
        DockPanel.SetDock(controls, Avalonia.Controls.Dock.Bottom);
        layout.Children.Add(toolbar);
        layout.Children.Add(controls);
        layout.Children.Add(new ScrollViewer { Content = list, Padding = new Thickness(6, 2) });
        return layout;
    }

    private static Button Tool(string text, string tip, Action action)
    {
        var button = new Button { Content = text, FontSize = 14, Padding = new Thickness(8, 3), Margin = new Thickness(0, 0, 4, 4) };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Rebuilds the rows only when a layer was added, removed, renamed, shown, hidden, locked or faded; selecting just moves the highlight.</summary>
    private void Refresh()
    {
        refreshing = true;
        RefreshItems();
        refreshing = false;
        var layers = canvas.Layers;
        var current = string.Join('|', layers.Select(layer => $"{layer.Name}/{layer.Visible}/{layer.Locked}/{layer.Opacity:0.###}/{layer.Shared}/{layer.BlendMode}/{layer.HasMask}"));
        if (current != structure)
        {
            structure = current;
            Rebuild(layers);
        }
        PlaceItemsSection();
        refreshing = true;
        for (var i = 0; i < rows.Count; i++) rows[i].Background = Brush.Parse(rows[i].Tag as int? == canvas.ActiveLayer ? ActiveColor : "#2D3342");
        if (canvas.ActiveLayer < layers.Count)
        {
            opacity.Value = layers[canvas.ActiveLayer].Opacity * 100;
            opacityValue.Text = $"{opacity.Value:0}%";
            blend.SelectedIndex = Math.Max(0, BlendModes.All.ToList().IndexOf(layers[canvas.ActiveLayer].BlendMode));
        }
        refreshing = false;
    }

    /// <summary>Keeps the Items list directly under the selected layer's row, indented, as that layer's children.</summary>
    private void PlaceItemsSection()
    {
        var row = rows.FirstOrDefault(candidate => candidate.Tag as int? == canvas.ActiveLayer);
        if (row == null) return;
        var wanted = list.Children.IndexOf(row) + 1;
        if (itemsPlacedFor == canvas.ActiveLayer && list.Children.IndexOf(itemsSection) == wanted) return;
        list.Children.Remove(itemsSection);
        list.Children.Insert(list.Children.IndexOf(row) + 1, itemsSection);
        itemsPlacedFor = canvas.ActiveLayer;
    }

    private void Rebuild(IReadOnlyList<DrawingCanvas.LayerView> layers)
    {
        itemsPlacedFor = -1;
        list.Children.Clear();
        rows.Clear();
        for (var index = layers.Count - 1; index >= 0; index--)
        {
            var row = BuildRow(index, layers[index]);
            rows.Add(row);
            list.Children.Add(row);
        }
    }

    private Border BuildRow(int index, DrawingCanvas.LayerView layer)
    {
        var visible = new CheckBox { IsChecked = layer.Visible, MinWidth = 0, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(visible, "Show or hide this layer");
        visible.IsCheckedChanged += (_, _) => canvas.SetLayerVisible(index, visible.IsChecked == true);

        var name = new TextBox
        {
            Text = layer.Name, Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 15, MinHeight = 30,
            VerticalContentAlignment = VerticalAlignment.Center, IsReadOnly = true, IsHitTestVisible = false, Focusable = false, Foreground = layer.Visible ? Brushes.White : Brush.Parse("#8B93A5")
        };
        void EndEdit()
        {
            name.IsReadOnly = true; name.IsHitTestVisible = false; name.Focusable = false;
        }
        name.LostFocus += (_, _) => { if (!name.IsReadOnly) { EndEdit(); canvas.RenameLayer(index, name.Text ?? ""); } };
        name.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Escape) { if (e.Key == Key.Escape) name.Text = layer.Name; canvas.Focus(); e.Handled = true; } };

        var shared = new TextBlock
        {
            Text = (layer.Shared ? SharedMark : "") + (layer.HasMask ? " ▣" : ""), FontSize = 18, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center,
            IsVisible = layer.Shared || layer.HasMask,
            Foreground = Brush.Parse("#B7AFFA")
        };
        ToolTip.SetTip(shared, "∞ shared: shows the same drawing on every frame.  ▣ has a mask.");

        var locked = new CheckBox { Content = "🔒", IsChecked = layer.Locked, MinWidth = 0, Margin = new Thickness(0, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(locked, "Lock this layer so it cannot be drawn on");
        locked.IsCheckedChanged += (_, _) => canvas.SetLayerLocked(index, locked.IsChecked == true);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
        foreach (var (control, column) in new (Control, int)[] { (visible, 0), (name, 1), (shared, 2), (locked, 3) })
        {
            Grid.SetColumn(control, column);
            grid.Children.Add(control);
        }
        var row = new Border { Child = grid, Tag = index, CornerRadius = new CornerRadius(4), Padding = new Thickness(2) };
        row.AddHandler(PointerPressedEvent, (_, _) => { if (canvas.ActiveLayer != index) canvas.SetActiveLayer(index); },
            Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        Point? dragStart = null;
        var dragging = false;
        row.PointerPressed += (_, e) => { if (e.GetCurrentPoint(row).Properties.IsLeftButtonPressed && e.Source is not CheckBox) dragStart = e.GetPosition(list); };
        row.PointerMoved += (_, e) =>
        {
            if (dragStart is not { } start || name.IsHitTestVisible) return;
            if (!dragging && Math.Abs(e.GetPosition(list).Y - start.Y) < 8) return;
            if (!dragging) { dragging = true; e.Pointer.Capture(row); row.Opacity = 0.6; }
            var y = e.GetPosition(list).Y;
            foreach (var other in rows) other.BorderThickness = new Thickness(0);
            var over = rows.FirstOrDefault(other => y >= other.Bounds.Top && y < other.Bounds.Bottom);
            if (over != null && over != row) over.BorderBrush = Brush.Parse("#B7AFFA");
            if (over != null && over != row) over.BorderThickness = new Thickness(0, y < over.Bounds.Center.Y ? 2 : 0, 0, y < over.Bounds.Center.Y ? 0 : 2);
        };
        row.PointerReleased += (_, e) =>
        {
            var wasDragging = dragging;
            dragStart = null; dragging = false; row.Opacity = 1;
            foreach (var other in rows) other.BorderThickness = new Thickness(0);
            if (!wasDragging) return;
            e.Pointer.Capture(null);
            var y = e.GetPosition(list).Y;
            var over = rows.FirstOrDefault(other => y >= other.Bounds.Top && y < other.Bounds.Bottom);
            if (over?.Tag is int target && target != index) canvas.MoveLayerTo(index, target);
        };
        row.DoubleTapped += (_, e) =>
        {
            if (e.Source is CheckBox || (e.Source as Visual)?.FindAncestorOfType<CheckBox>() != null) return;
            name.IsReadOnly = false; name.IsHitTestVisible = true; name.Focusable = true;
            name.Focus(); name.SelectAll();
        };
        return row;
    }
}
