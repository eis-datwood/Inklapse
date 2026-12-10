using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Shell;

/// <summary>The toolbox: tool slots with hidden-tool flyouts, colour swatches, utility buttons, and brush wiring.</summary>
public sealed partial class MainWindow
{
    private const string ActiveClass = "active";

    private readonly Dictionary<DrawingTool, Button> toolButtons = new();
    private readonly StackPanel toolsPanel = new() { Margin = new Thickness(0), Spacing = 4, Background = Brush.Parse("#323232") };
    private readonly Button focusButton = UtilityButton("⛶", 22, "Toggle focused editing (F12)");
    private readonly Button focusAddFrame = UtilityButton("+", 23, "New blank frame");
    private ScrollViewer toolboxScroll = null!;
    private BrushOptions? brushOptions;
    private Flyout eraserSettings = null!;

    private void BuildToolbox()
    {
        var slots = new UniformGrid { Columns = 1, Rows = ToolCatalog.Slots.Count, Margin = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var tool in ToolCatalog.Slots)
        {
            var button = CreateSlotButton(tool);
            toolButtons.Add(tool, button);
            slots.Children.Add(button);
        }
        foreach (var slot in ToolCatalog.Slots.Where(ToolCatalog.HasFlyout))
            SetVariants(toolButtons[slot], ToolCatalog.Variants(slot));
        AttachSettingsFlyouts();
        SelectTool(DrawingTool.Pencil);

        inspector.Button.Classes.Add("tool");
        colors.SwapButton.Classes.Add("tool");
        toolsPanel.Children.Add(slots);
        toolsPanel.Children.Add(Divider());
        toolsPanel.Children.Add(colors.ToolboxSwatches);
        toolsPanel.Children.Add(colors.SwapButton);
        toolsPanel.Children.Add(Divider());
        toolsPanel.Children.Add(focusButton);
        toolsPanel.Children.Add(focusAddFrame);
        toolsPanel.Children.Add(inspector.Button);

        toolboxScroll = new ScrollViewer { Content = toolsPanel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        toolboxScroll.AddHandler(KeyDownEvent, (_, e) =>
        {
            RunToolboxShortcut(e);
        }, RoutingStrategies.Tunnel);
        canvas.DrawingChanged += HighlightActiveSlot;
    }

    private static Button UtilityButton(string text, double fontSize, string tip)
    {
        var button = new Button { Content = text, Width = 38, Height = 36, Margin = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, FontSize = fontSize };
        button.Classes.Add("tool");
        ToolTip.SetTip(button, tip);
        return button;
    }

    private static Border Divider() => new() { Height = 1, Margin = new Thickness(8, 2), Background = Brush.Parse("#505768") };

    private Button CreateSlotButton(DrawingTool tool)
    {
        var info = ToolCatalog.Info(tool);
        var button = new Button { Content = SlotGlyph(tool, tool), Height = 36, Width = 38, Margin = new Thickness(1), HorizontalContentAlignment = HorizontalAlignment.Center };
        button.Classes.Add("tool");
        ToolTip.SetTip(button, SlotTip(tool));
        button.Click += (_, _) => { SelectTool(SlotTool(tool)); Activate(); canvas.Focus(); };
        return button;
    }

    private static string SlotTip(DrawingTool tool)
    {
        var info = ToolCatalog.Info(tool);
        var key = ShortcutTip(info);
        return $"{info.FlyoutName}{(key == "" ? "" : $" ({key})")}" + (tool == DrawingTool.Marquee ? " · drag a rectangle; Delete removes enclosed items" : "");
    }

    /// <summary>Tooltips show the key bound right now, so they follow changes made in Settings.</summary>
    private void RefreshToolTips()
    {
        foreach (var (tool, button) in toolButtons) ToolTip.SetTip(button, SlotTip(tool));
    }

    private static ToolGlyph SlotGlyph(DrawingTool slot, DrawingTool shown) =>
        new() { Tool = shown, ShowFlyoutIndicator = ToolCatalog.HasFlyout(slot), Width = 24, Height = 24 };

    /// <summary>The tool each slot last used, so its key and a click on it return to that tool (Pencil, say) rather than the slot's first tool.</summary>
    private readonly Dictionary<DrawingTool, DrawingTool> lastInSlot = new();

    private DrawingTool SlotTool(DrawingTool slot) => lastInSlot.GetValueOrDefault(slot, slot);

    private void SelectTool(DrawingTool selected)
    {
        canvas.Tool = selected;
        var group = ToolCatalog.GroupOf(selected);
        lastInSlot[group] = selected;
        // A slot shows whichever of its hidden tools was used last.
        if (toolButtons.TryGetValue(group, out var slot) && slot.Content is ToolGlyph glyph && glyph.Tool != selected)
            slot.Content = SlotGlyph(group, selected);
        HighlightActiveSlot();
        optionsBar.Refresh();
    }

    private void HighlightActiveSlot()
    {
        var active = ToolCatalog.GroupOf(canvas.Tool);
        foreach (var (tool, button) in toolButtons) button.Classes.Set(ActiveClass, tool == active);
    }

    /// <summary>Hidden tools open from a right-click on the slot, like Photoshop's flyout.</summary>
    private void SetVariants(Button slot, IReadOnlyList<ToolInfo> items)
    {
        // Left-clicking the slot that is already active also opens the list, as Photoshop's click-and-hold does.
        var wasActive = false;
        slot.AddHandler(PointerPressedEvent, (_, _) => wasActive = ToolCatalog.GroupOf(canvas.Tool) == ToolCatalog.GroupOf(items[0].Tool), RoutingStrategies.Tunnel);
        slot.Click += (_, _) => { if (wasActive) slot.ContextFlyout?.ShowAt(slot); };
        var flyout = new Flyout { Placement = PlacementMode.RightEdgeAlignedTop, FlyoutPresenterClasses = { "pslist" } };
        flyout.Opening += (_, _) =>
        {
            var list = new StackPanel();
            foreach (var item in items) list.Children.Add(VariantRow(item, flyout));
            flyout.Content = list;
        };
        slot.ContextFlyout = flyout;
    }

    private Button VariantRow(ToolInfo info, Flyout owner)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("16,26,*,Auto"), Height = 32 };
        row.Children.Add(new Border
        {
            Width = 5, Height = 5, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, IsVisible = canvas.Tool == info.Tool
        });
        row.Children.Add(InColumn(new ToolGlyph { Tool = info.Tool, Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center }, 1));
        row.Children.Add(InColumn(RowText(info.FlyoutName, new Thickness(6, 0, 12, 0)), 2));
        row.Children.Add(InColumn(RowText(ShortcutTip(info), new Thickness(0, 0, 8, 0)), 3));
        var button = new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        button.Classes.Add("psrow");
        button.Click += (_, _) => { owner.Hide(); SelectTool(info.Tool); Activate(); canvas.Focus(); };
        return button;
    }

    private static TextBlock RowText(string text, Thickness margin) =>
        new() { Text = text, FontSize = 14, Foreground = Brush.Parse("#F2F2F2"), Margin = margin, VerticalAlignment = VerticalAlignment.Center };

    private static T InColumn<T>(T control, int column) where T : Control
    {
        Grid.SetColumn(control, column);
        return control;
    }

    /// <summary>Clicking the already-active slot opens its settings flyout (gradient colours, brush presets, image import).</summary>
    private void AttachSettingsFlyouts()
    {
        // The presets flyout opens from the options bar's Presets button; clicking the active Brush slot shows its tool list instead.
        FlyoutBase.SetAttachedFlyout(toolButtons[DrawingTool.Pencil],
            new BrushPresetsFlyout(optionsBar.BrushSize, optionsBar.BrushOpacity, optionsBar.BrushHardness, () => SelectTool(DrawingTool.Pencil)).Flyout);
        AttachSettings(DrawingTool.Image, BuildImageFlyout());
    }

    private void AttachSettings(DrawingTool group, Flyout flyout)
    {
        var slot = toolButtons[group];
        FlyoutBase.SetAttachedFlyout(slot, flyout);
        var wasActive = false;
        slot.AddHandler(PointerPressedEvent, (_, _) => wasActive = ToolCatalog.GroupOf(canvas.Tool) == group, RoutingStrategies.Tunnel);
        slot.Click += (_, _) => { if (wasActive) FlyoutBase.ShowAttachedFlyout(slot); };
    }

    private Flyout BuildImageFlyout()
    {
        var import = new Button { Content = "Import image…" };
        import.Click += async (_, _) => await ImportImageAt(canvas.LastDocumentPoint);
        var paste = new Button { Content = "Paste image" };
        paste.Click += async (_, _) => await PasteImage();
        return new Flyout
        {
            Placement = PlacementMode.Right,
            Content = new StackPanel { Width = 220, Margin = new Thickness(8), Spacing = 6, Children = { import, paste } }
        };
    }

    /// <summary>The key currently bound to the slot a tool lives in, for tooltips and flyout rows.</summary>
    private static string ShortcutTip(ToolInfo info) => ShortcutService.Display(ShortcutCatalog.ToolId(ToolCatalog.GroupOf(info.Tool)));

    /// <summary>Connects the options bar, colour panel and Brush window to the canvas's current brush.</summary>
    private void WireBrushAndColors()
    {
        colors.ColorsChanged += optionsBar.Refresh;
        colors.ForegroundChanged += color =>
        {
            UpdateBrush();
            // With the Move tool and a text object selected, the foreground color recolors that text.
            if (canvas.Tool == DrawingTool.Select && canvas.SelectedObject is { Kind: ObjectKinds.Text } text && text.Color != color)
                canvas.UpdateSelectedObject(text with { Color = color });
        };
        optionsBar.BrushChanged += UpdateBrush;
        optionsBar.SmoothingChanged += () =>
        {
            brushOptions = (brushOptions ?? new BrushOptions()) with { Smoothing = optionsBar.Smoothing };
            UpdateBrush();
        };
        eraserSettings = new EraserSettingsFlyout(optionsBar.EraserSize, optionsBar.EraserHardness).Flyout;
        optionsBar.PresetsRequested += () => FlyoutBase.ShowAttachedFlyout(toolButtons[DrawingTool.Pencil]);
        optionsBar.BrushSettingsRequested += ShowBrushSettings;
        // Right-click a selected object on the canvas to open its properties (font, size, colour, rotation).
        canvas.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != MouseButton.Right) return;
            if (canvas.Tool is DrawingTool.Eraser or DrawingTool.BackgroundEraser) eraserSettings.ShowAt(canvas);
            else if (canvas.SelectedObject != null) inspector.Show();
        };
    }

    private void UpdateBrush() => canvas.CurrentStyle = new InkStyle(colors.Foreground,
        (double)(optionsBar.BrushSize.Value ?? 3), (double)(optionsBar.BrushOpacity.Value ?? 100) / 100,
        (double)(optionsBar.BrushHardness.Value ?? 100) / 100, brushOptions);

    private void ShowBrushSettings()
    {
        SelectTool(DrawingTool.Pencil);
        brushPanel?.Detach();
        brushPanel = new BrushSettingsPanel(brushOptions ?? new BrushOptions(), optionsBar.BrushSize, optionsBar.BrushHardness, updated =>
        {
            brushOptions = updated;
            optionsBar.Smoothing = updated.Smoothing;
            UpdateBrush();
        });
        dock.ShowBrush(brushPanel);
    }

    private BrushSettingsPanel? brushPanel;
}
