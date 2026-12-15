using Inklapse.Core.Animation;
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
    private readonly TextBlock hint = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B8B8B8"), FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 900 };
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

        var opacityField = Field("Opacity", BrushOpacity);
        var hardnessField = Field("Hardness", BrushHardness);
        var smoothingField = Field("Smoothing", smoothing);
        advancedBrushControls = new Control[] { opacityField, hardnessField, smoothingField, presetsButton, brushPanelButton };
        brushGroup = Group(14, Field("Size", BrushSize), opacityField, hardnessField, smoothingField, presetsButton, brushPanelButton);
        eraserGroup = Group(16, Field("Size", EraserSize), Field("Hardness", EraserHardness));
        polygonGroup = Group(16, Field("Sides", polygonSides), Field("Corners", cornerRadius), star, indentField);
        customShapeGroup = BuildCustomShapeGroup();
        var gapClosing = new NumericUpDown { Minimum = 0, Maximum = 12, Increment = 1, Value = canvas.FillGapClosing, FormatString = "0\" px\"" };
        gapClosing.ValueChanged += (_, _) => canvas.FillGapClosing = (int)(gapClosing.Value ?? 0);
        paintBucketGroup = Group(16, Field("Gap closing", gapClosing));

        gradientGroup = BuildGradientGroup();
        typeMaskGroup = BuildTypeMaskGroup();
        regionGroup = BuildRegionGroup();
        shapeGroup = BuildShapeGroup();
        objectGroup = BuildObjectGroup();
        strokeGroup = BuildStrokeGroup();
        partsGroup = BuildPartsGroup();
        BrushSize.ValueChanged += (_, _) => SyncShapeWidth();

        Background = Brush.Parse("#3C3C3C");
        BorderBrush = Brush.Parse("#262626");
        BorderThickness = new Thickness(0, 0, 0, 1);
        Padding = new Thickness(12, 4);
        MinHeight = 44;
        Child = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 18, LineSpacing = 6, Children = { toolName, brushGroup, eraserGroup, polygonGroup, paintBucketGroup, customShapeGroup, gradientGroup, typeMaskGroup, shapeGroup, regionGroup, hint } };

        // What is selected is edited in the Properties panel, which uses the same controls.
        PropertiesContent = new StackPanel { Spacing = 12, Margin = new Thickness(12), Children = { strokeGroup, partsGroup, objectGroup } };

        canvas.DrawingChanged += Refresh;
        canvas.RegionChanged += Refresh;
        Refresh();
    }

    private readonly Control[] advancedBrushControls;

    /// <summary>Simple mode: the brush shows just its size.</summary>
    public bool Simple
    {
        set { foreach (var control in advancedBrushControls) control.IsVisible = !value; }
    }

    /// <summary>The controls for whatever is selected (a part's size, look, rig and keys), hosted by the Properties panel.</summary>
    public Control PropertiesContent { get; }

    /// <summary>True when something is selected that has properties to show.</summary>
    public bool HasProperties => objectGroup.IsVisible || strokeGroup.IsVisible || partsGroup.IsVisible;

    /// <summary>Raised after the properties shown may have changed (a different selection, workspace or tool).</summary>
    public event Action? PropertiesChanged;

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
        penOutline.IsVisible = tool == DrawingTool.Pen;
        shapeGroup.IsVisible = tool is DrawingTool.Pen or DrawingTool.Rectangle or DrawingTool.RoundedRectangle or DrawingTool.Ellipse or DrawingTool.Line or DrawingTool.Polygon or DrawingTool.Star;
        SyncShapeWidth();
        SyncObject();
        var strokesSelected = canvas.SelectedStrokeCount > 0 && canvas.Tool is DrawingTool.Select or DrawingTool.Marquee or DrawingTool.EllipticalMarquee;
        strokeGroup.IsVisible = strokesSelected;
        var partCount = canvas.SelectedObjectList.Count;
        var partsShown = workspace == WorkspaceMode.Rig && partCount >= 2 && canvas.Tool is DrawingTool.Select or DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.NodeEdit;
        partsGroup.IsVisible = partsShown;
        if (partsShown) { partsCount.Text = $"{partCount} parts"; showView.IsVisible = canvas.CanShowSelectedView; }
        if (strokesSelected) strokeCount.Text = canvas.SelectedStrokeCount == 1 ? "1 stroke" : $"{canvas.SelectedStrokeCount} strokes";
        regionGroup.IsVisible = tool is DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.TextMask or DrawingTool.VerticalTextMask && canvas.MarqueeRegion != null;
        hint.Text = HintFor(tool);
        hint.IsVisible = hint.Text != "";
        PropertiesChanged?.Invoke();
        gradientPreview.Background = GradientBrushes.Strip(canvas.ActiveGradientColors);
        foreach (var (type, button) in typeButtons) button.Background = Brush.Parse(type == canvas.GradientType ? "#1E1E1E" : "#5A5A5A");
    }

    private readonly Control regionGroup;
    private readonly Control shapeGroup;
    private readonly Panel objectGroup;
    private TextBlock objectKind = null!;
    private ComboBox objectFont = null!, objectStacking = null!;
    private NumericUpDown objectSize = null!, objectWidth = null!, objectHeight = null!, objectRotation = null!;
    private Button objectColor = null!, objectEndColor = null!, objectEdit = null!;
    private CheckBox objectVertical = null!;
    private bool syncingObject;
    private Control objectSizeField = null!;

    private static readonly string[] StackingChoices = { "Behind all strokes", "Above the strokes drawn so far", "In front of all strokes" };

    /// <summary>Adds the "more properties" gear to the selected-object controls (it opens the full property panel).</summary>
    public void AddObjectMoreButton(Button more) => objectGroup.Children.Add(more);

    /// <summary>
    /// The selected object's properties, in the bar like Photoshop's Move tool: size and rotation for every object, plus font, size, color and
    /// orientation for text, the colors of a gradient, and where an image or gradient sits among the strokes.
    /// </summary>
    private Panel BuildObjectGroup()
    {
        var label = (string text) => new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 };
        objectKind = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B7AFFA"), FontSize = 15, FontWeight = FontWeight.SemiBold };

        var fonts = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        objectFont = new ComboBox
        {
            ItemsSource = fonts, Width = 170, Height = FieldHeight, MaxDropDownHeight = 320,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((name, _) => new TextBlock { Text = name, FontFamily = new FontFamily(name ?? "Arial"), FontSize = 15 })
        };
        objectSize = new NumericUpDown { Minimum = 6, Maximum = 300, Increment = 2, Value = 48, FormatString = "0" };
        objectColor = new Button { Width = 36, Height = FieldHeight - 6, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        objectEndColor = new Button { Width = 36, Height = FieldHeight - 6, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        objectVertical = new CheckBox { Content = "Vertical", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        objectEdit = BarButton("Edit text");
        objectStacking = new ComboBox { ItemsSource = StackingChoices, Width = 230, Height = FieldHeight };
        objectWidth = new NumericUpDown { Minimum = 10, Maximum = ProjectValidator.SupportedWidth * 5, Increment = 5, FormatString = "0" };
        objectHeight = new NumericUpDown { Minimum = 10, Maximum = ProjectValidator.SupportedHeight * 5, Increment = 5, FormatString = "0" };
        objectRotation = new NumericUpDown { Minimum = -360, Maximum = 360, Increment = 5, FormatString = "0.#" };
        ToolTip.SetTip(objectColor, "Text or gradient start color");
        ToolTip.SetTip(objectEndColor, "Gradient end color");
        ToolTip.SetTip(objectStacking, "Where this object sits among the strokes");

        void Change(Func<CanvasObject, bool> applies, Func<CanvasObject, CanvasObject> update)
        {
            if (!syncingObject && canvas.SelectedObject is { } item && applies(item)) canvas.UpdateSelectedObject(update(item));
        }
        objectFont.SelectionChanged += (_, _) => { if (objectFont.SelectedItem is string family) Change(i => i.Kind == ObjectKinds.Text, i => i with { FontFamily = family }); };
        objectSize.ValueChanged += (_, _) => { if (objectSize.Value is { } v) Change(i => i.Kind == ObjectKinds.Text, i => i with { FontSize = (double)v }); };
        objectVertical.IsCheckedChanged += (_, _) => Change(i => i.Kind == ObjectKinds.Text, i => i with { Vertical = objectVertical.IsChecked == true });
        objectWidth.ValueChanged += (_, _) => { if (objectWidth.Value is { } v) Change(_ => true, i => i with { Width = (double)v }); };
        objectHeight.ValueChanged += (_, _) => { if (objectHeight.Value is { } v) Change(_ => true, i => i with { Height = (double)v }); };
        objectRotation.ValueChanged += (_, _) => { if (objectRotation.Value is { } v) Change(_ => true, i => i with { Rotation = (double)v }); };
        objectStacking.SelectionChanged += (_, _) => Change(i => i.Kind is ObjectKinds.Gradient or ObjectKinds.Image && objectStacking.SelectedIndex >= 0,
            i => i with { StackAfter = objectStacking.SelectedIndex switch { 0 => 0, 1 => canvas.StrokeCount, _ => ObjectKinds.InFront } });
        objectEdit.Click += (_, _) => canvas.RequestSelectedTextEdit();
        objectColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Text or ObjectKinds.Gradient } item || TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, item.Color) is { } hex) canvas.UpdateSelectedObject(item with { Color = hex });
        };
        objectEndColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Gradient } item || TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, item.EndColor) is { } hex) canvas.UpdateSelectedObject(item with { EndColor = hex, GradientStops = null });
        };

        objectSizeField = Field("Size", objectSize);
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 14, LineSpacing = 6, IsVisible = false };
        foreach (var control in new Control[] { objectKind, objectFont, objectSizeField, objectColor, objectEndColor, objectVertical, objectEdit, objectStacking,
                     Field("W", objectWidth), Field("H", objectHeight), Field("Rotate", objectRotation),
                     Host(BuildShapeLook(), WorkspaceMode.Draw, WorkspaceMode.Rig), Host(Group(14, BuildSwapControls(), BuildRigControls()), WorkspaceMode.Rig), Host(BuildAnimationControls(), WorkspaceMode.Animate) })
            panel.Children.Add(control);
        return panel;
    }

    private readonly Panel partsGroup;
    private TextBlock partsCount = null!;
    private Button duplicateRig = null!, duplicateView = null!, showView = null!;

    /// <summary>Shown when several parts are selected: copy the rig for another view, or cut a whole view in at the playhead.</summary>
    private Panel BuildPartsGroup()
    {
        partsCount = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B7AFFA"), FontSize = 15, FontWeight = FontWeight.SemiBold };
        duplicateRig = BarButton("Duplicate rig");
        duplicateView = BarButton("Duplicate as swap view");
        showView = BarButton("Show these here");
        ToolTip.SetTip(duplicateRig, "Copy the selected parts (their parent links and names too) beside the originals, to redraw as another character or outfit");
        ToolTip.SetTip(duplicateView, "Copy the selected parts exactly on top of the originals, hidden. Redraw the copy (a 3/4 turn, a side view), then cut between the views.");
        ToolTip.SetTip(showView, "From the playhead on, show the selected parts and hide the other views of them (a hard cut)");
        duplicateRig.Click += (_, _) => canvas.DuplicateRig(swapView: false);
        duplicateView.Click += (_, _) => canvas.DuplicateRig(swapView: true);
        showView.Click += (_, _) => canvas.ShowSelectedView();
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 6, IsVisible = false };
        panel.Children.Add(partsCount);
        panel.Children.Add(duplicateRig);
        panel.Children.Add(duplicateView);
        panel.Children.Add(showView);
        return panel;
    }

    private readonly Panel strokeGroup;
    private TextBlock strokeCount = null!;
    private Button makeObject = null!, releaseObject = null!;

    /// <summary>Shown when strokes are selected: lifts them into one object that can be moved, keyframed and rigged.</summary>
    private Panel BuildStrokeGroup()
    {
        strokeCount = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B7AFFA"), FontSize = 15, FontWeight = FontWeight.SemiBold };
        makeObject = BarButton("Make object");
        ToolTip.SetTip(makeObject, "Turn the selected strokes into one object you can animate, scale and rig (stays sharp at any size)");
        makeObject.Click += (_, _) => canvas.MakeDrawingObject();
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 6, IsVisible = false };
        panel.Children.Add(strokeCount);
        panel.Children.Add(makeObject);
        return panel;
    }

    private readonly List<(Control Host, WorkspaceMode[] Modes)> hosts = new();
    private WorkspaceMode workspace = WorkspaceMode.Draw;

    /// <summary>The job the user is on. Changing it shows only the controls for that job.</summary>
    public WorkspaceMode Workspace
    {
        get => workspace;
        set
        {
            workspace = value;
            foreach (var (host, modes) in hosts) host.IsVisible = modes.Contains(workspace);
            Refresh();
        }
    }

    /// <summary>Wraps a group of controls so it only shows in the given workspaces; the group still hides itself when it does not apply.</summary>
    private Control Host(Control content, params WorkspaceMode[] modes)
    {
        var host = new Border { Child = content, IsVisible = modes.Contains(workspace) };
        hosts.Add((host, modes));
        return host;
    }

    private TextBox swapName = null!;
    private Button swapJoin = null!, swapShow = null!, swapLeave = null!;
    private TextBlock swapLabel = null!;

    /// <summary>Swap sets: several drawings of one part (mouth shapes, eye directions) of which one shows at a time; show a chosen one from the playhead on.</summary>
    private Control BuildSwapControls()
    {
        swapName = new TextBox { PlaceholderText = "Swap set (e.g. Mouth)", Width = 150, Height = FieldHeight, MinHeight = FieldHeight };
        swapJoin = BarButton("Add to set");
        swapShow = BarButton("Show this one here");
        swapLeave = BarButton("Leave set");
        swapLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B7AFFA"), FontSize = 15 };
        ToolTip.SetTip(swapJoin, "Put this drawing in a swap set with the others of the same name. Only one drawing in a set shows at a time.");
        ToolTip.SetTip(swapShow, "From the playhead on, show this drawing and hide the rest of its set (a hard cut)");
        swapJoin.Click += (_, _) => canvas.JoinSwapSet(swapName.Text ?? "");
        swapShow.Click += (_, _) => canvas.ShowSwapVariant();
        swapLeave.Click += (_, _) => canvas.LeaveSwapSet();
        return Group(10, swapLabel, swapName, swapJoin, swapShow, swapLeave);
    }

    private void SyncSwap(CanvasObject item)
    {
        var inSet = item.SwapSet != null;
        swapLabel.Text = inSet ? $"Swap: {item.SwapSet}" : "";
        swapLabel.IsVisible = swapShow.IsVisible = swapLeave.IsVisible = inSet;
        swapName.IsVisible = swapJoin.IsVisible = !inSet;
    }

    private Control shapeLook = null!;
    private CheckBox lookFillOn = null!, lookStrokeOn = null!;
    private Button lookFill = null!, lookStroke = null!;
    private NumericUpDown lookWidth = null!, lookTaperStart = null!, lookTaperEnd = null!;
    private CheckBox lookClip = null!;
    private Button partColor = null!;
    private Border partColorSwatch = null!;
    private TextBlock partColorLabel = null!;
    private Control lookTaper = null!;

    /// <summary>Fill, outline and outline width of the selected shape object.</summary>
    private Control BuildShapeLook()
    {
        lookFillOn = new CheckBox { Content = "Fill", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        lookStrokeOn = new CheckBox { Content = "Outline", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        lookFill = new Button { Width = 36, Height = FieldHeight - 6, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        lookStroke = new Button { Width = 36, Height = FieldHeight - 6, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        lookWidth = new NumericUpDown { Minimum = 0.5m, Maximum = 100, Increment = 0.5m, FormatString = "0.#" };
        lookTaperStart = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, FormatString = "0", Value = 100 };
        lookTaperEnd = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, FormatString = "0", Value = 100 };
        lookClip = new CheckBox { Content = "Clip to parent", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(lookClip, "Show this shape only where its parent shape is, so shading and markings stay inside it");
        ToolTip.SetTip(lookTaperStart, "How wide the open line is at its start, as a percent of the line width");
        ToolTip.SetTip(lookTaperEnd, "How wide the open line is at its end, as a percent of the line width");
        void Apply(Func<CanvasObject, CanvasObject> update)
        {
            if (syncingObject || canvas.SelectedObject is not { Kind: ObjectKinds.Shape } shape) return;
            var changed = update(shape);
            // A shape needs something to show: turning off the last of fill and outline is ignored.
            if (changed.FillColor == null && changed.StrokeColor == null) { SyncObject(); return; }
            canvas.UpdateSelectedObject(changed);
        }
        lookFillOn.IsCheckedChanged += (_, _) => Apply(s => s with { FillColor = lookFillOn.IsChecked == true ? s.FillColor ?? canvas.CurrentStyle.Color : null });
        lookStrokeOn.IsCheckedChanged += (_, _) => Apply(s => s with { StrokeColor = lookStrokeOn.IsChecked == true ? s.StrokeColor ?? "#161923" : null, StrokeWidth = lookStrokeOn.IsChecked == true ? Math.Max(0.5, s.StrokeWidth) : 0 });
        lookClip.IsCheckedChanged += (_, _) => Apply(s => s with { ClipToParent = lookClip.IsChecked == true });
        lookTaperStart.ValueChanged += (_, _) => { if (lookTaperStart.Value is { } v) Apply(s => s with { TaperStart = (double)v / 100 }); };
        lookTaperEnd.ValueChanged += (_, _) => { if (lookTaperEnd.Value is { } v) Apply(s => s with { TaperEnd = (double)v / 100 }); };
        lookWidth.ValueChanged += (_, _) => { if (lookWidth.Value is { } v) Apply(s => s.StrokeColor == null ? s : s with { StrokeWidth = (double)v }); };
        lookFill.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Shape } shape || TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, shape.FillColor ?? "#FFFFFF") is { } hex) Apply(s => s with { FillColor = hex });
        };
        lookStroke.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Shape } shape || TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, shape.StrokeColor ?? "#161923") is { } hex) Apply(s => s with { StrokeColor = hex, StrokeWidth = Math.Max(0.5, s.StrokeWidth) });
        };
        ToolTip.SetTip(lookFill, "Fill color");
        ToolTip.SetTip(lookStroke, "Outline color");
        lookTaper = Group(10, Field("Taper start %", lookTaperStart), Field("end %", lookTaperEnd));
        partColorSwatch = new Border { Width = 36, Height = FieldHeight - 10, CornerRadius = new CornerRadius(3), BorderBrush = Brush.Parse("#00000088"), BorderThickness = new Thickness(1) };
        partColorLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8") };
        partColor = new Button { Padding = new Thickness(6, 0), Height = FieldHeight - 6, VerticalAlignment = VerticalAlignment.Center, Content = Group(8, partColorSwatch, partColorLabel) };
        partColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { } item || canvas.ColorPartOf(item) is not { } part || TopLevel.GetTopLevel(this) is not Window owner) return;
            if (await ColorPickerDialog.ShowHex(owner, DrawingCanvas.CurrentColorOf(item)) is { } hex) canvas.SetFaceColor(part, hex);
        };
        ToolTip.SetTip(partColor, "Recolor this part (and its pair, such as both eyes) in one go, keeping the shading");
        shapeLook = Group(10, partColor, Group(6, lookFillOn, lookFill), Group(6, lookStrokeOn, lookStroke), Field("Line", lookWidth), lookTaper, lookClip);
        return shapeLook;
    }

    private void SyncShapeLook(CanvasObject item)
    {
        var shape = item.Kind == ObjectKinds.Shape;
        shapeLook.IsVisible = shape;
        if (!shape) return;
        var colorPart = canvas.ColorPartOf(item);
        partColor.IsVisible = colorPart != null;
        partColorLabel.Text = colorPart switch { DrawingCanvas.FaceColorPart.Eyes => "Eye color", DrawingCanvas.FaceColorPart.Hair => "Hair color", _ => "Skin color" };
        partColorSwatch.Background = Brush.Parse(DrawingCanvas.CurrentColorOf(item));
        lookFillOn.IsChecked = item.FillColor != null;
        lookStrokeOn.IsChecked = item.StrokeColor != null;
        lookFill.Background = Brush.Parse(item.FillColor ?? "#FFFFFF");
        lookStroke.Background = Brush.Parse(item.StrokeColor ?? "#161923");
        lookFill.IsEnabled = item.FillColor != null;
        lookStroke.IsEnabled = lookWidth.IsEnabled = item.StrokeColor != null;
        lookWidth.Value = (decimal)Math.Round(item.StrokeWidth, 1);
        lookTaper.IsVisible = !item.PathClosed && item.StrokeColor != null;
        lookTaperStart.Value = (decimal)Math.Round(item.TaperStart * 100);
        lookTaperEnd.Value = (decimal)Math.Round(item.TaperEnd * 100);
        lookClip.IsVisible = canvas.ParentIsShape(item);
        lookClip.IsChecked = item.ClipToParent;
    }

    private ComboBox parentChoice = null!;
    private ToggleButton pivotButton = null!;
    private Button resetPivot = null!;
    private List<Guid?> parentIds = new();
    private Control parentField = null!;

    /// <summary>Rig controls: which part this one hangs from, and the joint it turns about.</summary>
    private Control BuildRigControls()
    {
        parentChoice = new ComboBox { Width = 150, Height = FieldHeight };
        pivotButton = new ToggleButton { Content = "⌖ Set pivot", Height = FieldHeight, MinHeight = FieldHeight, FontSize = 14, Padding = new Thickness(12, 0), VerticalContentAlignment = VerticalAlignment.Center };
        resetPivot = BarButton("Reset pivot");
        parentField = Group(8, new TextBlock { Text = "Parent", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 }, parentChoice);
        ToolTip.SetTip(parentChoice, "The part this one hangs from. When the parent moves or turns, this part follows.");
        ToolTip.SetTip(pivotButton, "Click, then click the page where this part's joint is (the shoulder for an arm). The part turns about that point. Set joints before animating.");
        ToolTip.SetTip(resetPivot, "Put the pivot back at the part's centre");
        parentChoice.SelectionChanged += (_, _) =>
        {
            if (syncingObject || parentChoice.SelectedIndex < 0 || parentChoice.SelectedIndex >= parentIds.Count) return;
            canvas.SetParent(parentIds[parentChoice.SelectedIndex]);
        };
        pivotButton.IsCheckedChanged += (_, _) => canvas.PivotMode = pivotButton.IsChecked == true;
        resetPivot.Click += (_, _) => canvas.ResetPivot();
        return Group(10, parentField, pivotButton, resetPivot);
    }

    private void SyncRig(CanvasObject item)
    {
        var choices = canvas.ParentChoices();
        parentIds = new List<Guid?> { null };
        parentIds.AddRange(choices.Select(choice => (Guid?)choice.Id));
        var labels = new List<string> { "None" };
        labels.AddRange(choices.Select(choice => choice.Label));
        parentChoice.ItemsSource = labels;
        var at = item.Parent == null ? 0 : parentIds.IndexOf(item.Parent);
        parentChoice.SelectedIndex = Math.Max(0, at);
        pivotButton.IsChecked = canvas.PivotMode;
        resetPivot.IsVisible = item.PivotX != null || item.PivotY != null;
    }

    private ToggleButton autoKey = null!;
    private ComboBox keyEasing = null!;
    private Button removeKey = null!, clearAnimation = null!;
    private TextBlock tickReadout = null!;

    private static readonly (string Name, Easing Curve)[] EasingChoices =
    {
        ("Linear", Easing.Linear), ("Ease in", Easing.EaseIn), ("Ease out", Easing.EaseOut), ("Ease in-out", Easing.EaseInOut),
        ("Bounce", new Easing(EasingKinds.BounceOut)), ("Elastic", new Easing(EasingKinds.ElasticOut)), ("Hold", new Easing(EasingKinds.Hold))
    };

    /// <summary>A small drawing of how an easing curve moves a value over time (time across, value up), shown in place of its name.</summary>
    private static Control EasingSample(Easing curve)
    {
        const double width = 44, height = 20, pad = 3;
        var points = new Avalonia.Collections.AvaloniaList<Point>();
        for (var i = 0; i <= 24; i++)
        {
            var t = i / 24.0;
            // Bounce and elastic overshoot a little, so the drawing leaves room above and below the 0..1 range.
            var value = Math.Clamp(curve.Apply(t), -0.25, 1.25);
            points.Add(new Point(pad + t * (width - 2 * pad), height - pad - (value + 0.25) / 1.5 * (height - 2 * pad)));
        }
        return new Avalonia.Controls.Shapes.Polyline { Points = points, Stroke = Brushes.White, StrokeThickness = 1.75, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Width = width, Height = height };
    }

    /// <summary>Animation controls for the selected object: Auto-key, the easing for new keys, removing keys at the playhead, and clearing the animation.</summary>
    private Control BuildAnimationControls()
    {
        autoKey = new ToggleButton { Content = "● Auto-key", Height = FieldHeight, MinHeight = FieldHeight, FontSize = 14, Padding = new Thickness(12, 0), VerticalContentAlignment = VerticalAlignment.Center };
        keyEasing = new ComboBox
        {
            ItemsSource = EasingChoices.Select(choice => choice.Name).ToList(), SelectedIndex = 3, Width = 92, Height = FieldHeight,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((name, _) => EasingSample(EasingChoices.First(choice => choice.Name == name).Curve))
        };
        releaseObject = BarButton("Release to strokes");
        ToolTip.SetTip(releaseObject, "Put this drawing's strokes back on the layer as ordinary strokes");
        releaseObject.Click += (_, _) => canvas.ReleaseDrawingObject();
        removeKey = BarButton("◆ Remove key");
        clearAnimation = BarButton("Clear animation");
        tickReadout = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#FFC65C"), FontSize = 15, MinWidth = 60 };
        ToolTip.SetTip(autoKey, "Record keyframes when you move, resize or turn the object at a tick other than where it began. Properties that already have keys always record.");
        ToolTip.SetTip(keyEasing, "How fast the object moves between keys: the curve is time across, value up");
        ToolTip.SetTip(removeKey, "Remove this object's keys at the playhead");
        ToolTip.SetTip(clearAnimation, "Remove all animation, leaving the object as it looks at the playhead");
        autoKey.IsCheckedChanged += (_, _) => canvas.AutoKey = autoKey.IsChecked == true;
        keyEasing.SelectionChanged += (_, _) => { if (keyEasing.SelectedIndex >= 0) canvas.KeyEasing = EasingChoices[keyEasing.SelectedIndex].Curve; };
        removeKey.Click += (_, _) => canvas.RemoveKeysAtPlayhead();
        clearAnimation.Click += (_, _) => canvas.ClearSelectedAnimation();
        canvas.KeyEasing = EasingChoices[3].Curve;
        return Group(10, tickReadout, autoKey, keyEasing, removeKey, clearAnimation, releaseObject);
    }

    private void SyncAnimation(CanvasObject item)
    {
        tickReadout.Text = $"Tick {canvas.CurrentTick}";
        var animated = item.Tweens is { Length: > 0 };
        removeKey.IsVisible = clearAnimation.IsVisible = animated;
        releaseObject.IsVisible = item.Kind == ObjectKinds.Drawing;
        removeKey.IsEnabled = animated && canvas.SelectedKeyTicks.Contains(canvas.CurrentTick);
    }

    private void SyncObject()
    {
        var item = canvas.SelectedObject;
        var showFor = canvas.Tool is DrawingTool.Select or DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.NodeEdit;
        objectGroup.IsVisible = item != null && showFor;
        if (item == null || !showFor) return;
        syncingObject = true;
        SyncAnimation(item);
        SyncRig(item);
        SyncShapeLook(item);
        SyncSwap(item);
        objectKind.Text = item.Kind;
        var text = item.Kind == ObjectKinds.Text;
        var gradient = item.Kind == ObjectKinds.Gradient;
        var stackable = item.Kind is ObjectKinds.Gradient or ObjectKinds.Image;
        // The list has the font, size field and orientation toggle; the color swatch serves text and gradients.
        objectFont.IsVisible = objectSizeField.IsVisible = objectVertical.IsVisible = objectEdit.IsVisible = text;
        objectColor.IsVisible = text || gradient;
        objectEndColor.IsVisible = gradient;
        objectStacking.IsVisible = stackable;
        objectColor.Background = Brush.Parse(item.Color);
        objectEndColor.Background = Brush.Parse(item.EndColor);
        if (text)
        {
            if (objectFont.ItemsSource is List<string> fonts && !fonts.Contains(item.FontFamily)) { fonts.Add(item.FontFamily); objectFont.ItemsSource = null; objectFont.ItemsSource = fonts; }
            objectFont.SelectedItem = item.FontFamily;
            objectSize.Value = (decimal)Math.Round(item.FontSize);
            objectVertical.IsChecked = item.Vertical;
        }
        objectStacking.SelectedIndex = item.StackAfter switch { null or <= 0 => 0, ObjectKinds.InFront => 2, _ => 1 };
        objectWidth.Value = (decimal)Math.Round(item.Width);
        objectHeight.Value = (decimal)Math.Round(item.Height);
        objectRotation.Value = (decimal)(item.Rotation > 180 ? item.Rotation - 360 : item.Rotation);
        syncingObject = false;
    }
    private CheckBox shapeFillOn = null!;
    private Button shapeFillSwatch = null!;
    private NumericUpDown shapeWidth = null!;
    private CheckBox penOutline = null!;
    private ComboBox shapeDash = null!;
    private string shapeFillColor = "#F5A340";
    private bool syncingShape;

    /// <summary>Photoshop's shape options: fill, stroke width and line type. The stroke color is the foreground color.</summary>
    private Control BuildShapeGroup()
    {
        var label = (string text) => new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#D8D8D8"), FontSize = 15 };
        shapeFillOn = new CheckBox { Content = "Fill", Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        shapeFillSwatch = new Button { Width = 36, Height = FieldHeight - 6, Padding = new Thickness(0), Background = Brush.Parse(shapeFillColor), VerticalAlignment = VerticalAlignment.Center };
        shapeWidth = new NumericUpDown { Minimum = 0.5m, Maximum = 100, Increment = 0.5m, Value = 3, FormatString = "0.#" };
        // Each line type is shown as a short sample of the line itself, in the list and in the closed box.
        shapeDash = new ComboBox
        {
            ItemsSource = new[] { "Solid", "Dashed", "Dotted" }, SelectedIndex = 0, Width = 120, Height = FieldHeight,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((name, _) => new Avalonia.Controls.Shapes.Line
            {
                StartPoint = new Point(0, 8), EndPoint = new Point(78, 8), Stroke = Brushes.White, StrokeThickness = 3, Width = 80, Height = 16,
                StrokeLineCap = PenLineCap.Round,
                StrokeDashArray = name switch
                {
                    "Dashed" => new Avalonia.Collections.AvaloniaList<double> { 3, 2 },
                    "Dotted" => new Avalonia.Collections.AvaloniaList<double> { 0.01, 2 },
                    _ => null
                }
            })
        };
        ToolTip.SetTip(shapeFillSwatch, "Choose the fill color");
        ToolTip.SetTip(shapeFillOn, "Fill closed shapes (the fill sits just under the outline and is grouped with it)");

        void Apply()
        {
            canvas.ShapeFill = shapeFillOn.IsChecked == true ? shapeFillColor : null;
            canvas.ShapeDash = shapeDash.SelectedIndex switch { 1 => StrokeDashes.Dashed, 2 => StrokeDashes.Dotted, _ => null };
        }
        shapeFillOn.IsCheckedChanged += (_, _) => Apply();
        shapeDash.SelectionChanged += (_, _) => Apply();
        shapeWidth.ValueChanged += (_, _) => { if (!syncingShape && shapeWidth.Value != null) BrushSize.Value = shapeWidth.Value; };
        shapeFillSwatch.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner || await ColorPickerDialog.ShowHex(owner, shapeFillColor) is not { } hex) return;
            shapeFillColor = hex;
            shapeFillSwatch.Background = Brush.Parse(hex);
            shapeFillOn.IsChecked = true;
            Apply();
        };
        penOutline = new CheckBox { Content = "Outline", IsChecked = true, Foreground = Brush.Parse("#D8D8D8"), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(penOutline, "Draw the path's outline in the foreground color (a closed path can also be filled)");
        penOutline.IsCheckedChanged += (_, _) => canvas.PenOutline = penOutline.IsChecked == true;
        return Group(14, Field("Stroke", shapeWidth), Group(8, label("Line"), shapeDash), Group(6, shapeFillOn, shapeFillSwatch), penOutline,
            new TextBlock { Text = "Stroke color is the foreground color", VerticalAlignment = VerticalAlignment.Center, Foreground = Brush.Parse("#B8B8B8"), FontSize = 13 });
    }

    private void SyncShapeWidth()
    {
        if (shapeWidth == null) return;
        syncingShape = true;
        shapeWidth.Value = BrushSize.Value;
        syncingShape = false;
    }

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
        DrawingTool.Zoom => "Click to zoom in · Alt+click or right-click to zoom out · drag a box to zoom to that area · Ctrl+wheel also zooms",
        DrawingTool.Eyedropper => "Click a stroke or object to use its color as the foreground",
        DrawingTool.PaintBucket => "Click inside an outline to fill it · Alt+click recolors a stroke or object · Magic Eraser removes a fill",
        DrawingTool.MagicEraser => "Click an object to delete it · click a stroke to delete that one continuous stroke",
        DrawingTool.ColorReplacement => "Drag over strokes, text or gradients to recolor them with the foreground color",
        DrawingTool.Polygon => "Drag from the centre · the drag angle rotates the shape · tick Star for pointed stars",
        DrawingTool.Star => "Drag out a box · pick the shape from the list",
        DrawingTool.TextMask or DrawingTool.VerticalTextMask => "Click and type to turn text into a selection · drag it to move · drag a corner to resize · drag the round handle to rotate (Shift snaps) · double-click to retype",
        DrawingTool.Marquee or DrawingTool.EllipticalMarquee => "Drag a box to select what is inside · drag handles to resize · Ctrl+X cut, Ctrl+C copy, Delete clears",
        DrawingTool.Select => "Click to select · drag to move · corner handles resize · round handle rotates",
        DrawingTool.Pen => "Click for a corner · click and drag for a curve · click the first point to close · Enter finishes an open path · Backspace takes back a point",
        DrawingTool.NodeEdit => "Click a shape · drag its nodes and handles · double-click the outline to add a node · double-click or right-click a node to remove it · Alt+click a node to smooth or corner it",
        _ => ""
    };

    private static Button BarButton(string text) =>
        new() { Content = text, Height = FieldHeight, MinHeight = FieldHeight, FontSize = 14, Padding = new Thickness(12, 0), VerticalContentAlignment = VerticalAlignment.Center };

    private static Panel Group(double spacing, params Control[] children)
    {
        // Wraps when the space is narrow (the Properties panel), and stays on one line in the options bar.
        var panel = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = spacing, LineSpacing = 6 };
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
