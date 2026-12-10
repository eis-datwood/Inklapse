using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// Photoshop-style options bar: the quick settings of the active tool, shown right under the menu.
/// Brush tools show size/opacity/hardness/smoothing, the eraser its size, the polygon tool its side count.
/// </summary>
public sealed class OptionsBar : Border
{
    private const double FieldHeight = 32;

    private readonly DrawingCanvas canvas;
    private readonly TextBlock toolName = new()
    {
        FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, MinWidth = 160
    };
    private readonly NumericUpDown smoothing = new() { Minimum = 0, Maximum = 100, Increment = 5, Value = 0, FormatString = "0\"%\"" };
    private readonly Button presetsButton = BarButton("Presets ▾");
    private readonly Button brushPanelButton = BarButton("⚙ Brush settings");
    private readonly Control brushGroup;
    private readonly Control eraserGroup;
    private readonly Control polygonGroup;
    private readonly Control paintBucketGroup;
    private readonly Control customShapeGroup;
    private readonly Border shapePreview = new() { Width = 40, Height = 30 };
    private readonly TextBlock hint = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B8B8B8"), FontSize = 15 };
    private readonly Control gradientGroup;
    private readonly Border gradientPreview = new() { Width = 150, Height = FieldHeight, BorderBrush = Brush.Parse("#1E1E1E"), BorderThickness = new Thickness(1) };
    private readonly List<(string Type, Button Button)> typeButtons = new();
    private bool settingSmoothing;

    public OptionsBar(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        BrushSize = new NumericUpDown { Minimum = 0.5m, Maximum = 100, Increment = 0.5m, Value = 3, FormatString = "0.#" };
        BrushOpacity = new NumericUpDown { Minimum = 1, Maximum = 100, Increment = 5, Value = 100, FormatString = "0" };
        BrushHardness = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 5, Value = 100, FormatString = "0" };
        EraserSize = new NumericUpDown { Minimum = 1, Maximum = 100, Increment = 1, Value = 12, FormatString = "0" };
        EraserHardness = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 5, Value = 100, FormatString = "0\"%\"" };
        var polygonSides = new NumericUpDown { Minimum = 3, Maximum = 100, Increment = 1, Value = 5, FormatString = "0" };
        var cornerRadius = new NumericUpDown { Minimum = 0, Maximum = 200, Increment = 1, Value = 0, FormatString = "0\" px\"" };
        var starIndent = new NumericUpDown { Minimum = 1, Maximum = 95, Increment = 5, Value = 50, FormatString = "0\"%\"" };
        var star = new CheckBox { Content = "Star", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };

        BrushSize.ValueChanged += (_, _) => BrushChanged?.Invoke();
        BrushOpacity.ValueChanged += (_, _) => BrushChanged?.Invoke();
        BrushHardness.ValueChanged += (_, _) => BrushChanged?.Invoke();
        smoothing.ValueChanged += (_, _) => { if (!settingSmoothing) SmoothingChanged?.Invoke(); };
        EraserSize.ValueChanged += (_, _) => { canvas.EraserRadius = (double)(EraserSize.Value ?? 12); canvas.InvalidateVisual(); };
        EraserHardness.ValueChanged += (_, _) => { canvas.EraserHardness = (double)(EraserHardness.Value ?? 100) / 100; canvas.InvalidateVisual(); };
        polygonSides.ValueChanged += (_, _) => canvas.PolygonSides = (int)(polygonSides.Value ?? 5);
        cornerRadius.ValueChanged += (_, _) => canvas.PolygonCornerRadius = (double)(cornerRadius.Value ?? 0);
        var indentField = Field("Indent", starIndent);
        indentField.IsVisible = false;
        void ApplyStar() { indentField.IsVisible = star.IsChecked == true; canvas.PolygonStarIndent = star.IsChecked == true ? (double)(starIndent.Value ?? 50) : 0; }
        star.IsCheckedChanged += (_, _) => ApplyStar();
        starIndent.ValueChanged += (_, _) => ApplyStar();
        presetsButton.Click += (_, _) => PresetsRequested?.Invoke();
        brushPanelButton.Click += (_, _) => BrushSettingsRequested?.Invoke();
        ToolTip.SetTip(brushPanelButton, "Open the full Brush panel (F5)");

        brushGroup = Group(14, Field("Size", BrushSize), Field("Opacity", BrushOpacity), Field("Hardness", BrushHardness), Field("Smoothing", smoothing), presetsButton, brushPanelButton);
        eraserGroup = Group(16, Field("Size", EraserSize), Field("Hardness", EraserHardness));
        polygonGroup = Group(16, Field("Sides", polygonSides), Field("Corners", cornerRadius), star, indentField);
        customShapeGroup = BuildCustomShapeGroup();
        var gapClosing = new NumericUpDown { Minimum = 0, Maximum = 12, Increment = 1, Value = canvas.FillGapClosing, FormatString = "0\" px\"" };
        gapClosing.ValueChanged += (_, _) => canvas.FillGapClosing = (int)(gapClosing.Value ?? 0);
        paintBucketGroup = Group(16, Field("Gap closing", gapClosing));

        gradientGroup = BuildGradientGroup();
        typeMaskGroup = BuildTypeMaskGroup();
        regionGroup = BuildRegionGroup();

        Background = Brush.Parse("#3C3C3C");
        BorderBrush = Brush.Parse("#262626");
        BorderThickness = new Thickness(0, 0, 0, 1);
        Padding = new Thickness(12, 4);
        Height = 44;
        Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Children = { toolName, brushGroup, eraserGroup, polygonGroup, paintBucketGroup, customShapeGroup, gradientGroup, typeMaskGroup, regionGroup, hint } };

        canvas.DrawingChanged += Refresh;
        canvas.RegionChanged += Refresh;
        Refresh();
    }

    public NumericUpDown BrushSize { get; }
    public NumericUpDown BrushOpacity { get; }
    public NumericUpDown BrushHardness { get; }
    public NumericUpDown EraserSize { get; }
    public NumericUpDown EraserHardness { get; }

    /// <summary>Smoothing as a 0..1 fraction. Setting it does not raise <see cref="SmoothingChanged"/>.</summary>
    public double Smoothing
    {
        get => (double)(smoothing.Value ?? 0) / 100;
        set
        {
            settingSmoothing = true;
            smoothing.Value = (decimal)Math.Round(value * 100);
            settingSmoothing = false;
        }
    }

    public event Action? BrushChanged;
    public event Action? SmoothingChanged;
    public event Action? PresetsRequested;
    public event Action? BrushSettingsRequested;

    /// <summary>Shows the groups that belong to the active tool.</summary>
    public void Refresh()
    {
        var tool = canvas.Tool;
        toolName.Text = ToolCatalog.Info(tool).OptionsBarName;
        brushGroup.IsVisible = ToolCatalog.GroupOf(tool) == DrawingTool.Pencil;
        presetsButton.IsVisible = brushPanelButton.IsVisible = tool is DrawingTool.Pencil or DrawingTool.MixerBrush;
        eraserGroup.IsVisible = tool is DrawingTool.Eraser or DrawingTool.BackgroundEraser;
        polygonGroup.IsVisible = tool == DrawingTool.Polygon;
        paintBucketGroup.IsVisible = tool == DrawingTool.PaintBucket;
        customShapeGroup.IsVisible = tool == DrawingTool.Star;
        shapePreview.Child = ShapePreview.Create(canvas.CustomShapeName, 36, 26);
        gradientGroup.IsVisible = tool == DrawingTool.Gradient;
        typeMaskGroup.IsVisible = tool is DrawingTool.TextMask or DrawingTool.VerticalTextMask;
        SyncTypeMask();
        regionGroup.IsVisible = tool is DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.TextMask or DrawingTool.VerticalTextMask && canvas.MarqueeRegion != null;
        hint.Text = HintFor(tool);
        hint.IsVisible = hint.Text != "";
        gradientPreview.Background = GradientBrushes.Strip(canvas.ActiveGradientColors);
        foreach (var (type, button) in typeButtons) button.Background = Brush.Parse(type == canvas.GradientType ? "#1E1E1E" : "#5A5A5A");
    }

    private readonly Control regionGroup;

    /// <summary>What can be done with a selection: the ones that turn it into something (an object, a fill) come first.</summary>
    private Control BuildRegionGroup()
    {
        Button Command(string text, string command, string tip)
        {
            var button = BarButton(text);
            ToolTip.SetTip(button, tip);
            button.Click += (_, _) => canvas.RequestRegionCommand(command);
            return button;
        }
        return Group(6, new TextBlock { Text = "Selection", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 },
            Command("Fill", "fill", "Fill the selection with the foreground color (Alt+Backspace)"),
            Command("To object", "object", "Copy what is inside into a new object that shows in the Items list (Ctrl+J)"),
            Command("Move to object", "moveobject", "Lift what is inside into a new object, leaving a hole"),
            Command("Cut", "cut", "Cut to the clipboard (Ctrl+X)"),
            Command("Copy", "copy", "Copy to the clipboard (Ctrl+C)"),
            Command("Delete", "delete", "Clear what is inside (Delete)"),
            Command("Deselect", "deselect", "Remove the selection (Ctrl+D)"));
    }

    private readonly Control typeMaskGroup;
    private ComboBox typeMaskFont = null!;
    private NumericUpDown typeMaskSize = null!;
    private bool syncingTypeMask;

    private Control BuildTypeMaskGroup()
    {
        var fonts = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (!fonts.Contains(canvas.TypeMaskFont)) fonts.Insert(0, canvas.TypeMaskFont);
        typeMaskFont = new ComboBox { ItemsSource = fonts, SelectedItem = canvas.TypeMaskFont, Width = 190, Height = FieldHeight, MaxDropDownHeight = 320 };
        typeMaskSize = new NumericUpDown { Minimum = 6, Maximum = 300, Increment = 2, Value = (decimal)canvas.TypeMaskFontSize, FormatString = "0\" px\"" };
        void Apply()
        {
            if (!syncingTypeMask && typeMaskFont.SelectedItem is string family) canvas.SetTypeMaskFont(family, (double)(typeMaskSize.Value ?? 48));
        }
        typeMaskFont.SelectionChanged += (_, _) => Apply();
        typeMaskSize.ValueChanged += (_, _) => Apply();
        return Group(16, Group(8, new TextBlock { Text = "Font", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 }, typeMaskFont), Field("Size", typeMaskSize));
    }

    private void SyncTypeMask()
    {
        if (typeMaskFont == null) return;
        syncingTypeMask = true;
        typeMaskFont.SelectedItem = canvas.TypeMaskFont;
        typeMaskSize.Value = (decimal)Math.Round(canvas.TypeMaskFontSize);
        syncingTypeMask = false;
    }

    /// <summary>The Custom Shape picker: the current shape on a button that opens a grid of every shape.</summary>
    private Control BuildCustomShapeGroup()
    {
        var grid = new WrapPanel { Width = 330 };
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = grid };
        foreach (var name in CustomShapes.Names)
        {
            var shape = name;
            var swatch = new Button { Width = 58, Height = 48, Margin = new Thickness(3), Padding = new Thickness(0), Content = ShapePreview.Create(shape, 38, 30) };
            ToolTip.SetTip(swatch, shape);
            swatch.Click += (_, _) => { canvas.CustomShapeName = shape; flyout.Hide(); Refresh(); };
            grid.Children.Add(swatch);
        }
        var picker = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { shapePreview, new TextBlock { Text = "▾", FontSize = 14, VerticalAlignment = VerticalAlignment.Center } } }, Padding = new Thickness(6, 3) };
        ToolTip.SetTip(picker, "Choose a shape");
        FlyoutBase.SetAttachedFlyout(picker, flyout);
        picker.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(picker);
        return Group(14, new TextBlock { Text = "Shape", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 }, picker);
    }

    /// <summary>Gradient preview with a preset picker, plus the gradient type buttons.</summary>
    private Control BuildGradientGroup()
    {
        var presets = new WrapPanel { Width = 480 };
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = presets };
        foreach (var preset in GradientCatalog.Presets)
        {
            var colors = preset.Colors;
            var swatch = new Button
            {
                Width = 56, Height = 40, Margin = new Thickness(3), Padding = new Thickness(0), BorderThickness = new Thickness(1), BorderBrush = Brush.Parse("#1E1E1E"),
                Content = new Border { Background = new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight, GradientStops = PresetStops(colors) } }
            };
            ToolTip.SetTip(swatch, preset.Name);
            swatch.Click += (_, _) => { canvas.GradientColors = colors; flyout.Hide(); Refresh(); };
            presets.Children.Add(swatch);
        }
        var picker = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { gradientPreview, new TextBlock { Text = "▾", FontSize = 14, VerticalAlignment = VerticalAlignment.Center } } }, Padding = new Thickness(3), Height = FieldHeight + 6 };
        ToolTip.SetTip(picker, "Click to choose a gradient");
        FlyoutBase.SetAttachedFlyout(picker, flyout);
        picker.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(picker);

        var types = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var type in GradientCatalog.Types)
        {
            var button = BarButton(type);
            button.Click += (_, _) => { canvas.GradientType = type; Refresh(); };
            typeButtons.Add((type, button));
            types.Children.Add(button);
        }
        return Group(14, picker, types);
    }

    private GradientStops PresetStops(string[]? colors)
    {
        var stops = new GradientStops();
        var list = colors ?? new[] { "#161923", "#FFFFFF" };
        for (var i = 0; i < list.Length; i++) stops.Add(new GradientStop(Color.Parse(list[i]), (double)i / (list.Length - 1)));
        return stops;
    }

    /// <summary>One-line usage help for tools that have no settings of their own.</summary>
    private static string HintFor(DrawingTool tool) => tool switch
    {
        DrawingTool.Hand => "Drag to pan when zoomed in · double-click to fit the canvas",
        DrawingTool.Zoom => "Click to zoom in · Alt+click to zoom out · Ctrl+wheel also zooms",
        DrawingTool.Eyedropper => "Click a stroke or object to use its colour as the foreground",
        DrawingTool.PaintBucket => "Click inside an outline to fill it · Alt+click recolours a stroke or object · Magic Eraser removes a fill",
        DrawingTool.MagicEraser => "Click an object to delete it · click a stroke to delete that one continuous stroke",
        DrawingTool.ColorReplacement => "Drag over strokes, text or gradients to recolour them with the foreground colour",
        DrawingTool.Polygon => "Drag from the centre · the drag angle rotates the shape · tick Star for pointed stars",
        DrawingTool.Star => "Drag out a box · pick the shape from the list",
        DrawingTool.TextMask or DrawingTool.VerticalTextMask => "Click and type to turn text into a selection · drag it to move · drag a corner to resize · drag the round handle to rotate (Shift snaps) · double-click to retype",
        DrawingTool.Marquee or DrawingTool.EllipticalMarquee => "Drag a box to select what is inside · drag handles to resize · Ctrl+X cut, Ctrl+C copy, Delete clears",
        DrawingTool.Select => "Click to select · drag to move · corner handles resize · round handle rotates",
        _ => ""
    };

    private static Button BarButton(string text) =>
        new() { Content = text, Height = FieldHeight, MinHeight = FieldHeight, FontSize = 14, Padding = new Thickness(12, 0), VerticalContentAlignment = VerticalAlignment.Center };

    private static StackPanel Group(double spacing, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    /// <summary>
    /// A pen or finger cannot type a number, so touching the field opens a slider popup instead.
    /// A mouse still clicks in to type.
    /// </summary>
    private static void EnableStylusSlider(NumericUpDown input, string label)
    {
        var slider = new Slider { Width = 260, Minimum = (double)input.Minimum, Maximum = (double)input.Maximum };
        var value = new TextBlock { FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center };
        var syncing = false;
        void ShowValue() => value.Text = $"{label}: {input.Text}";
        slider.ValueChanged += (_, _) =>
        {
            if (syncing) return;
            syncing = true;
            var step = (double)input.Increment;
            input.Value = (decimal)Math.Clamp(Math.Round(slider.Value / step) * step, (double)input.Minimum, (double)input.Maximum);
            syncing = false;
            ShowValue();
        };
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = new StackPanel { Margin = new Thickness(8), Spacing = 10, Children = { value, slider } } };
        input.AddHandler(InputElement.PointerPressedEvent, (object? _, PointerPressedEventArgs e) =>
        {
            if (e.Pointer.Type == PointerType.Mouse) return;
            e.Handled = true;
            syncing = true;
            slider.Value = (double)(input.Value ?? input.Minimum);
            syncing = false;
            ShowValue();
            flyout.ShowAt(input);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private static StackPanel Field(string label, NumericUpDown input)
    {
        input.Classes.Add("bar");
        input.VerticalAlignment = VerticalAlignment.Center;
        input.Width = 76;
        input.Height = input.MinHeight = FieldHeight;
        input.FontSize = 15;
        input.ShowButtonSpinner = false;
        input.Padding = new Thickness(4, 0);
        input.HorizontalContentAlignment = HorizontalAlignment.Center;
        input.Background = Brush.Parse("#2B2B2B");
        // The theme paints a focused text box black with an accent outline; keep it a quiet grey instead.
        // The inner text box draws no box of its own; the field's single outer border shows hover and focus (see AppStyles).
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                                     "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" })
            input.Resources[key] = Brushes.Transparent;
        EnableStylusSlider(input, label);
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { text, input } };
    }
}
