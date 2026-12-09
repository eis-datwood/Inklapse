using Avalonia.Controls.Primitives;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>Live stroke sample drawn with the same dab engine the canvas uses.</summary>
public sealed class BrushStrokePreview : Control
{
    public InkStyle Style { get; set; } = new("#F5F5FA", 10, 1, 1, new BrushOptions());

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brush.Parse("#3A3A3A"), new Rect(Bounds.Size));
        if (Bounds.Width < 40 || Bounds.Height < 20) return;
        var points = new List<(double X, double Y)>();
        for (var i = 0; i <= 80; i++)
        {
            var t = i / 80.0;
            points.Add((20 + t * (Bounds.Width - 40), Bounds.Height * (0.5 + 0.28 * Math.Sin(t * Math.PI * 2 - 0.8) * (1 - 0.35 * t)) + 3 * Math.Sin(i * 2.9) * Math.Cos(i * 1.7)));
        }
        var preview = Style with { Width = Math.Clamp(Style.Width, 6, Bounds.Height * 0.45) };
        BrushRenderer.Paint(context, BrushEngine.Generate(points, preview), preview, 1, default, new Rect(Bounds.Size));
    }
}

/// <summary>Photoshop-style Brush panel: tip shape plus switchable dynamics groups, with a live preview. Hosted as a dockable panel.</summary>
public sealed class BrushSettingsPanel : UserControl
{
    /// <summary>One entry in the left-hand list: its panel, and (for optional groups) how to read and flip its checkbox.</summary>
    private readonly record struct Section(string Name, Func<Control> Build, Func<BrushOptions, bool>? Enabled, Func<BrushOptions, bool, BrushOptions>? Toggle);

    private const string SelectedRowColor = "#5C6E8F";

    private readonly NumericUpDown size;
    private readonly NumericUpDown hardness;
    private readonly Action<BrushOptions> apply;
    private readonly BrushStrokePreview preview = new() { Height = 110 };
    private readonly ContentControl content = new() { Margin = new Thickness(12) };
    private readonly List<Button> rows = new();
    private BrushOptions options;
    private Section[] sections = Array.Empty<Section>();
    /// <summary>True while a panel is being built, so initial slider/combo values are not written back as edits.</summary>
    private bool syncing;
    private int selectedIndex;
    /// <summary>True while the panel itself is writing the shared Size/Hardness boxes, so it must not rebuild under the user's mouse.</summary>
    private bool writingExternal;
    private readonly List<(Slider Slider, Func<double> Read)> linkedSliders = new();

    // Below this width the section list moves above the settings instead of beside them, so nothing is ever cut off.
    private const double WideLayoutMinWidth = 560;
    private const double ListWidth = 170;

    private readonly Grid layout = new();
    private readonly ScrollViewer listScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly Border previewHost = new() { Margin = new Thickness(6), BorderBrush = Brush.Parse("#2B2B2B"), BorderThickness = new Thickness(1) };
    private WrapPanel listPanel = new();
    private Button resetButton = new();
    private bool? narrowLayout;

    public BrushSettingsPanel(BrushOptions initial, NumericUpDown size, NumericUpDown hardness, Action<BrushOptions> apply)
    {
        FontSize = 15;
        Background = Brush.Parse("#444444");
        options = initial;
        this.size = size;
        this.hardness = hardness;
        this.apply = apply;
        sections = BuildSections();
        listPanel = BuildSectionList();
        HookExternalControls();
        BuildLayout();
        Content = new ScrollViewer { Content = layout, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        SizeChanged += (_, e) => ApplyLayoutMode(e.NewSize.Width < WideLayoutMinWidth);
        Select(0);
        Refresh();
    }

    // ---- State ----

    private void Refresh()
    {
        preview.Style = new InkStyle("#F5F5FA", (double)(size.Value ?? 3), 1, (double)(hardness.Value ?? 100) / 100, options);
        preview.InvalidateVisual();
    }

    private void Commit(BrushOptions updated) { options = updated; apply(options); Refresh(); }

    /// <summary>Shows the panel for section <paramref name="index"/> and highlights its row.</summary>
    private void Select(int index)
    {
        selectedIndex = index;
        syncing = true;
        content.Content = sections[index].Build();
        syncing = false;
        for (var i = 0; i < rows.Count; i++) rows[i].Background = Brush.Parse(i == index ? SelectedRowColor : "Transparent");
    }

    // ---- Layout ----

    /// <summary>Section list on the left, active panel on the right, live preview along the bottom.</summary>
    private void BuildLayout()
    {
        listScroll.Content = listPanel;
        preview.Height = 120;
        previewHost.Child = preview;
        layout.Children.Add(listScroll);
        layout.Children.Add(content);
        layout.Children.Add(previewHost);
        ApplyLayoutMode(narrow: false);
    }

    /// <summary>Wide: list on the left. Narrow: list wraps across the top. Either way every setting stays reachable.</summary>
    private void ApplyLayoutMode(bool narrow)
    {
        if (narrowLayout == narrow) return;
        narrowLayout = narrow;
        layout.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "Auto,*");
        layout.RowDefinitions = new RowDefinitions(narrow ? "Auto,*,Auto" : "*,Auto");
        Grid.SetRow(listScroll, 0); Grid.SetColumn(listScroll, 0);
        Grid.SetRow(content, narrow ? 1 : 0); Grid.SetColumn(content, narrow ? 0 : 1);
        Grid.SetRow(previewHost, narrow ? 2 : 1); Grid.SetColumn(previewHost, 0); Grid.SetColumnSpan(previewHost, narrow ? 1 : 2);
        listScroll.MaxHeight = narrow ? 170 : double.PositiveInfinity;
        listPanel.Orientation = narrow ? Orientation.Horizontal : Orientation.Vertical;
        listPanel.Width = narrow ? double.NaN : ListWidth;
        foreach (var row in rows) { row.Width = narrow ? 190 : ListWidth - 12; row.Margin = new Thickness(0, 0, narrow ? 6 : 0, narrow ? 4 : 0); }
        resetButton.Width = narrow ? 190 : ListWidth - 12;
        resetButton.Margin = new Thickness(0, narrow ? 0 : 10, 0, 0);
    }

    /// <summary>The list of sections, each a button with an optional enable checkbox.</summary>
    private WrapPanel BuildSectionList()
    {
        var listPanel = new WrapPanel { Margin = new Thickness(6) };
        for (var i = 0; i < sections.Length; i++)
        {
            var button = BuildSectionRow(i, sections[i]);
            rows.Add(button);
            listPanel.Children.Add(button);
        }
        resetButton = new Button { Content = "Reset brush", HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(resetButton, "Return the tip, dynamics, texture and every other option to the plain round brush");
        resetButton.Click += (_, _) => ResetBrush();
        listPanel.Children.Add(resetButton);
        return listPanel;
    }

    /// <summary>Back to the plain round tip: every option off and at its default. Size and hardness are left as they are.</summary>
    private void ResetBrush()
    {
        options = new BrushOptions();
        apply(options);
        syncing = true;
        for (var i = 0; i < sections.Length; i++)
            if (sections[i].Enabled != null && rows[i].Content is Grid { Children: [CheckBox check, ..] })
                check.IsChecked = sections[i].Enabled!(options);
        syncing = false;
        Select(selectedIndex);
        Refresh();
    }

    private Button BuildSectionRow(int index, Section section)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("26,*") };
        if (section.Enabled != null)
        {
            var check = new CheckBox { IsChecked = section.Enabled(options), MinWidth = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            check.IsCheckedChanged += (_, _) => { if (syncing) return; Commit(section.Toggle!(options, check.IsChecked == true)); if (rows.Count > 0 && content.Content != null) Select(index); };
            row.Children.Add(check);
        }
        var name = new TextBlock { Text = section.Name, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var button = new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent, Padding = new Thickness(4, 6), CornerRadius = new CornerRadius(0) };
        button.Click += (_, _) => Select(index);
        return button;
    }

    /// <summary>Keeps the panel's Size/Hardness in step with the options bar.</summary>
    private void HookExternalControls()
    {
        size.ValueChanged += OnExternalChange;
        hardness.ValueChanged += OnExternalChange;
    }

    /// <summary>Stops listening to the options bar. Call before replacing this panel with a fresh one.</summary>
    public void Detach()
    {
        size.ValueChanged -= OnExternalChange;
        hardness.ValueChanged -= OnExternalChange;
    }

    /// <summary>Size or Hardness changed. Edits made by this window only need a new preview; changes from the options bar also move our sliders.</summary>
    private void OnExternalChange(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        Refresh();
        if (writingExternal) return;
        syncing = true;
        foreach (var (slider, read) in linkedSliders) slider.Value = read();
        syncing = false;
    }

    /// <summary>Writes to the shared Size/Hardness boxes without the resulting change event touching our sliders.</summary>
    private void WriteExternal(Action write)
    {
        writingExternal = true;
        try { write(); }
        finally { writingExternal = false; }
    }

    // ---- Section definitions ----

    private Section[] BuildSections() => new[]
    {
        new Section("Brush Tip Shape", TipPanel, null, null),
        new Section("Shape Dynamics", DynamicsPanel, o => o.ShapeDynamics, (o, on) => on ? o with { ShapeDynamics = true, SizeJitter = o.SizeJitter > 0 ? o.SizeJitter : 0.5, AngleJitter = o.AngleJitter > 0 ? o.AngleJitter : 0.25 } : o with { ShapeDynamics = false }),
        new Section("Scattering", ScatterPanel, o => o.Scattering, (o, on) => on ? o with { Scattering = true, Scatter = o.Scatter > 0 ? o.Scatter : 1, Count = o.Count > 1 ? o.Count : 3 } : o with { Scattering = false }),
        new Section("Color Dynamics", ColorPanel, o => o.ColorDynamics, (o, on) => on ? o with { ColorDynamics = true, HueJitter = o.HueJitter > 0 ? o.HueJitter : 0.3 } : o with { ColorDynamics = false }),
        new Section("Transfer", TransferPanel, o => o.Transfer, (o, on) => on ? o with { Transfer = true, OpacityJitter = o.OpacityJitter > 0 ? o.OpacityJitter : 0.5 } : o with { Transfer = false }),
        new Section("Texture", TexturePanel, o => o.Texture, (o, on) => o with { Texture = on, TextureDepth = on && o.TextureDepth < 0.1 ? 0.6 : o.TextureDepth }),
        new Section("Noise", NoisePanel, o => o.Noise, (o, on) => o with { Noise = on }),
        new Section("Dual Brush", DualPanel, o => o.DualBrush, (o, on) => o with { DualBrush = on }),
        new Section("Build-up", BuildUpPanel, o => o.BuildUp, (o, on) => o with { BuildUp = on }),
        new Section("Smoothing", SmoothPanel, o => o.Smoothing > 0, (o, on) => o with { Smoothing = on ? Math.Max(o.Smoothing, 0.5) : 0 })
    };

    // ---- Reusable controls ----

    private static TextBlock Label(string text) =>
        new() { Text = text, Width = 120, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };

    /// <summary>Grey explanatory text under a panel's sliders.</summary>
    private static TextBlock Hint(string text) => new() { Text = text, Foreground = Brush.Parse("#CFCFCF"), FontSize = 14 };

    private static StackPanel LabeledRow(string label, Control editor) =>
        new() { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 4), Children = { Label(label), editor } };

    /// <summary>A label, a slider that fills the available width, and the current value on the right.</summary>
    private Grid Slider(string label, double min, double max, double value, Func<double, string> format, Action<double> set, Slider? created = null)
    {
        var text = new TextBlock { Text = format(value), TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
        var slider = created ?? new Slider();
        (slider.Minimum, slider.Maximum, slider.Value) = (min, max, value);
        slider.VerticalAlignment = VerticalAlignment.Center;
        slider.ValueChanged += (_, e) => { text.Text = format(e.NewValue); if (!syncing) set(e.NewValue); };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*,76"), ColumnSpacing = 10, Margin = new Thickness(0, 4, 12, 4) };
        row.Children.Add(Label(label));
        row.Children.Add(InColumn(slider, 1));
        row.Children.Add(InColumn(text, 2));
        return row;
    }

    private static T InColumn<T>(T control, int column) where T : Control
    {
        Grid.SetColumn(control, column);
        return control;
    }

    /// <summary>A slider tied to a shared box (Size or Hardness) so changes made elsewhere move it too.</summary>
    private Grid LinkedSlider(string label, double min, double max, Func<double> read, Func<double, string> format, Action<double> write)
    {
        var slider = new Slider();
        linkedSliders.Add((slider, read));
        return Slider(label, min, max, read(), format, v => WriteExternal(() => write(v)), slider);
    }

    /// <summary>A 0-1 option shown as a percentage slider; <paramref name="with"/> returns the options with the new fraction applied.</summary>
    private Grid PercentSlider(string label, double min, double max, double fraction, Func<BrushOptions, double, BrushOptions> with) =>
        Slider(label, min, max, fraction * 100, v => $"{Math.Round(v)}%", v => Commit(with(options, Math.Round(v) / 100)));

    // ---- Panels ----

    private Control TipPanel()
    {
        var panel = new StackPanel { Spacing = 2 };
        var tip = new ComboBox { ItemsSource = BrushCatalog.Tips, SelectedItem = options.Tip, Width = 220 };
        tip.SelectionChanged += (_, _) => { if (!syncing && tip.SelectedItem is string name) Commit(options with { Tip = name }); };
        panel.Children.Add(LabeledRow("Tip shape", tip));
        linkedSliders.Clear();
        panel.Children.Add(LinkedSlider("Size", 0.5, 100, () => (double)(size.Value ?? 3), v => $"{v:0.#} px", v => size.Value = (decimal)Math.Round(v, 1)));
        panel.Children.Add(Slider("Angle", -180, 180, options.Angle, v => $"{Math.Round(v)}°", v => Commit(options with { Angle = Math.Round(v) })));
        panel.Children.Add(Slider("Roundness", 5, 100, options.Roundness * 100, v => $"{Math.Round(v)}%", v => Commit(options with { Roundness = Math.Round(v) / 100 })));
        panel.Children.Add(LinkedSlider("Hardness", 0, 100, () => (double)(hardness.Value ?? 100), v => $"{Math.Round(v)}%", v => hardness.Value = (decimal)Math.Round(v)));
        panel.Children.Add(Slider("Spacing", 2, 200, options.Spacing * 100, v => $"{Math.Round(v)}%", v => Commit(options with { Spacing = Math.Round(v) / 100 })));
        return panel;
    }

    private Control DynamicsPanel() => new StackPanel { Children =
    {
        PercentSlider("Size Jitter", 0, 100, options.SizeJitter, (o, v) => o with { SizeJitter = v }),
        PercentSlider("Minimum Diameter", 0, 100, options.MinDiameter, (o, v) => o with { MinDiameter = v }),
        PercentSlider("Angle Jitter", 0, 100, options.AngleJitter, (o, v) => o with { AngleJitter = v }),
        PercentSlider("Roundness Jitter", 0, 100, options.RoundnessJitter, (o, v) => o with { RoundnessJitter = v }),
        FollowBox()
    } };

    private CheckBox FollowBox()
    {
        var box = new CheckBox { Content = "Angle follows stroke direction", IsChecked = options.FollowDirection, Foreground = Brushes.White };
        box.IsCheckedChanged += (_, _) => Commit(options with { FollowDirection = box.IsChecked == true });
        return box;
    }

    private Control ScatterPanel() => new StackPanel { Children =
    {
        PercentSlider("Scatter", 0, 300, options.Scatter, (o, v) => o with { Scatter = v }),
        Slider("Count", 1, 16, options.Count, v => $"{Math.Round(v)}", v => Commit(options with { Count = (int)Math.Round(v) }))
    } };

    private Control ColorPanel() => new StackPanel { Children =
        { PercentSlider("Hue Jitter", 0, 100, options.HueJitter, (o, v) => o with { HueJitter = v }) } };

    private Control TransferPanel() => new StackPanel { Children =
        { PercentSlider("Opacity Jitter", 0, 100, options.OpacityJitter, (o, v) => o with { OpacityJitter = v }) } };

    private Control TexturePanel()
    {
        var pattern = new ComboBox { ItemsSource = BrushCatalog.Patterns, SelectedItem = options.TexturePattern, Width = 220 };
        pattern.SelectionChanged += (_, _) => { if (!syncing && pattern.SelectedItem is string name) Commit(options with { TexturePattern = name }); };
        var invert = new CheckBox { Content = "Invert", IsChecked = options.TextureInvert, Foreground = Brushes.White };
        invert.IsCheckedChanged += (_, _) => Commit(options with { TextureInvert = invert.IsChecked == true });
        return new StackPanel { Children =
        {
            LabeledRow("Pattern", pattern),
            PercentSlider("Depth", 0, 100, options.TextureDepth, (o, v) => o with { TextureDepth = v }),
            Slider("Scale", 2, 100, options.TextureScale, v => $"{Math.Round(v)} px", v => Commit(options with { TextureScale = Math.Round(v) })),
            invert
        } };
    }

    private Control NoisePanel() => new StackPanel { Children =
    {
        PercentSlider("Amount", 0, 100, options.NoiseAmount, (o, v) => o with { NoiseAmount = v }),
        Hint("Adds fine grain across the stroke.")
    } };

    private Control DualPanel() => new StackPanel { Children =
    {
        PercentSlider("Size", 5, 200, options.DualSize, (o, v) => o with { DualSize = v }),
        PercentSlider("Spacing", 2, 400, options.DualSpacing, (o, v) => o with { DualSpacing = v }),
        PercentSlider("Scatter", 0, 300, options.DualScatter, (o, v) => o with { DualScatter = v }),
        Slider("Count", 1, 8, options.DualCount, v => $"{Math.Round(v)}", v => Commit(options with { DualCount = (int)Math.Round(v) })),
        Hint("Adds a second, smaller tip to the same stroke.")
    } };

    private static Control BuildUpPanel() => new TextBlock { Text = "Opacity applies to each dab, so overlapping dabs build up darker, like an airbrush. With this off, the whole stroke has one opacity.",
        Foreground = Brush.Parse("#CFCFCF"), FontSize = 15, TextWrapping = TextWrapping.Wrap, MaxWidth = 340, HorizontalAlignment = HorizontalAlignment.Left };

    private Control SmoothPanel() => new StackPanel { Children =
    {
        PercentSlider("Smoothing", 0, 100, options.Smoothing, (o, v) => o with { Smoothing = v }),
        Hint("Rounds off hand jitter as you draw.")
    } };
}
