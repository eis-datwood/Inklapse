using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// Properties of the selected canvas object (text, image or gradient). The gear <see cref="Button"/> appears in the toolbox
/// while something is selected and opens a flyout with font, size, colour, size and rotation fields.
/// </summary>
public sealed class ObjectInspector
{
    private static readonly IBrush LabelBrush = Brush.Parse("#9FA8BC");

    private readonly DrawingCanvas canvas;
    private readonly Window owner;
    private readonly StackPanel panel = new() { Margin = new Thickness(8, 16, 8, 8), Spacing = 6, IsVisible = false };
    private readonly TextBlock title = new() { Text = "SELECTED OBJECT", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B7AFFA") };
    private readonly TextBox textContent = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 90, PlaceholderText = "Type text here" };
    private readonly Button editOnCanvas = new() { Content = "Edit on canvas" };
    private readonly ComboBox fontInput;
    private readonly NumericUpDown fontSize = Field(6, 300, 1);
    private readonly CheckBox vertical = new() { Content = "Vertical text (columns, right to left)" };
    private readonly Button primaryColor = new() { Content = "Text color…" };
    private readonly Button endColor = new() { Content = "End color…" };
    private readonly NumericUpDown width = Field(10, ProjectValidator.SupportedWidth, 1);
    private readonly NumericUpDown height = Field(10, ProjectValidator.SupportedHeight, 1);
    private readonly NumericUpDown rotation = Field(-360, 360, 5);
    private static readonly string[] StackingChoices = { "Behind all strokes", "Above the strokes drawn so far", "In front of all strokes" };
    private readonly ComboBox stacking = new() { ItemsSource = StackingChoices, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock stackingLabel = new() { Text = "STACKING", FontSize = 14, Foreground = Brush.Parse("#9FA8BC") };
    private readonly Button delete = new() { Content = "Delete object" };
    private readonly List<Control> textOnlyControls = new();
    private readonly List<string> fontNames = FontManager.Current.SystemFonts.Select(f => f.Name).Distinct()
        .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
    private bool refreshing;

    public ObjectInspector(DrawingCanvas canvas, Window owner)
    {
        this.canvas = canvas;
        this.owner = owner;
        fontInput = new ComboBox
        {
            ItemsSource = fontNames, HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 320,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((name, _) =>
                new TextBlock { Text = name, FontFamily = new FontFamily(name ?? "Arial"), FontSize = 15 })
        };
        Button = new Button { Content = "⚙", Width = 38, Height = 36, Margin = new Thickness(2), Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Center, FontSize = 20, IsVisible = false };
        ToolTip.SetTip(Button, "Selected object properties");

        BuildLayout();
        WireEvents();
        FlyoutBase.SetAttachedFlyout(Button, new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedRight,
            Content = new ScrollViewer { Content = panel, Width = 275, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        });
        Button.Click += (_, _) => Show();
        canvas.DrawingChanged += Refresh;
    }

    /// <summary>The toolbox button that opens the inspector. Hidden while nothing is selected.</summary>
    public Button Button { get; }

    public void Show() => FlyoutBase.ShowAttachedFlyout(Button);

    /// <summary>Applies text typed in the content box that has not lost focus yet, so a save or export includes it.</summary>
    public void CommitPendingEdits()
    {
        if (refreshing || canvas.SelectedObject is not { Kind: ObjectKinds.Text } item) return;
        var family = fontInput.SelectedItem as string ?? item.FontFamily;
        canvas.UpdateSelectedObject(item with { Text = textContent.Text ?? "", FontFamily = family });
    }

    private static NumericUpDown Field(decimal min, decimal max, decimal increment) =>
        new() { Minimum = min, Maximum = max, Increment = increment, FormatString = "0.#" };

    private static TextBlock Label(string text) => new() { Text = text, FontSize = 14, Foreground = LabelBrush };

    private void BuildLayout()
    {
        var contentLabel = Label("CONTENT");
        var familyLabel = Label("FONT FAMILY");
        var sizeLabel = Label("FONT SIZE");
        textOnlyControls.AddRange(new Control[] { contentLabel, editOnCanvas, textContent, familyLabel, fontInput, sizeLabel, fontSize, vertical });
        foreach (var control in new Control[]
        {
            title, contentLabel, editOnCanvas, textContent, familyLabel, fontInput, sizeLabel, fontSize, vertical, primaryColor, endColor,
            stackingLabel, stacking, Label("WIDTH"), width, Label("HEIGHT"), height, Label("ROTATION  (degrees)"), rotation, delete
        })
            panel.Children.Add(control);
    }

    private void WireEvents()
    {
        textContent.LostFocus += (_, _) => CommitPendingEdits();
        fontInput.SelectionChanged += (_, _) => CommitPendingEdits();
        editOnCanvas.Click += (_, _) => canvas.RequestSelectedTextEdit();
        delete.Click += (_, _) => canvas.DeleteSelectedObject();
        fontSize.ValueChanged += (_, _) => Change(item => item.Kind == ObjectKinds.Text && fontSize.Value is not null, item => item with { FontSize = (double)fontSize.Value! });
        vertical.IsCheckedChanged += (_, _) => Change(item => item.Kind == ObjectKinds.Text, item => item with { Vertical = vertical.IsChecked == true });
        width.ValueChanged += (_, _) => Change(_ => width.Value is not null, item => item with { Width = Math.Min((double)width.Value!, ProjectValidator.SupportedWidth - item.X) });
        height.ValueChanged += (_, _) => Change(_ => height.Value is not null, item => item with { Height = Math.Min((double)height.Value!, ProjectValidator.SupportedHeight - item.Y) });
        stacking.SelectionChanged += (_, _) => Change(item => item.Kind is ObjectKinds.Gradient or ObjectKinds.Image && stacking.SelectedIndex >= 0,
            item => item with { StackAfter = stacking.SelectedIndex switch { 0 => 0, 1 => canvas.StrokeCount, _ => ObjectKinds.InFront } });
        rotation.ValueChanged += (_, _) => Change(_ => rotation.Value is not null, item => item with { Rotation = (double)rotation.Value! });
        primaryColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Text or ObjectKinds.Gradient } item) return;
            if (await ColorPickerDialog.ShowHex(owner, item.Color) is { } hex) canvas.UpdateSelectedObject(item with { Color = hex });
        };
        endColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: ObjectKinds.Gradient } item) return;
            if (await ColorPickerDialog.ShowHex(owner, item.EndColor) is { } hex) canvas.UpdateSelectedObject(item with { EndColor = hex });
        };
    }

    /// <summary>Updates the selected object from a field edit, ignoring changes made by <see cref="Refresh"/> itself.</summary>
    private void Change(Func<CanvasObject, bool> applies, Func<CanvasObject, CanvasObject> update)
    {
        if (!refreshing && canvas.SelectedObject is { } item && applies(item)) canvas.UpdateSelectedObject(update(item));
    }

    private void Refresh()
    {
        var item = canvas.SelectedObject;
        refreshing = true;
        panel.IsVisible = Button.IsVisible = item != null;
        if (item != null) Load(item);
        refreshing = false;
    }

    private void Load(CanvasObject item)
    {
        var isText = item.Kind == ObjectKinds.Text;
        title.Text = item.Kind switch { ObjectKinds.Text => "TEXT OBJECT", ObjectKinds.Gradient => "GRADIENT OBJECT", _ => "IMAGE OBJECT" };
        primaryColor.Content = item.Kind == ObjectKinds.Gradient ? "Start color…" : "Text color…";
        foreach (var control in textOnlyControls) control.IsVisible = isText;
        primaryColor.IsVisible = item.Kind is ObjectKinds.Text or ObjectKinds.Gradient;
        endColor.IsVisible = item.Kind == ObjectKinds.Gradient;
        stacking.IsVisible = stackingLabel.IsVisible = item.Kind is ObjectKinds.Gradient or ObjectKinds.Image;
        stacking.SelectedIndex = item.StackAfter switch { null or <= 0 => 0, ObjectKinds.InFront => 2, _ => 1 };

        textContent.Text = item.Text;
        if (!fontNames.Contains(item.FontFamily)) fontNames.Add(item.FontFamily);
        fontInput.ItemsSource = null;
        fontInput.ItemsSource = fontNames;
        fontInput.SelectedItem = item.FontFamily;
        fontSize.Value = (decimal)item.FontSize;
        vertical.IsChecked = item.Vertical;
        width.Value = (decimal)item.Width;
        height.Value = (decimal)item.Height;
        rotation.Value = (decimal)(item.Rotation > 180 ? item.Rotation - 360 : item.Rotation);
    }
}
