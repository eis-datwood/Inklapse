using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Dock.Avalonia.Controls;

namespace Inklapse.Desktop.Shell;

/// <summary>Application-wide styles layered on top of the Fluent and Dock themes. Each method styles one part of the Photoshop-like chrome.</summary>
internal static class AppStyles
{
    public static void AddTo(Styles styles)
    {
        styles.Add(FloatingPanelGrip());
        styles.Add(FloatingPanelHost());
        styles.Add(PanelGrip(x => x.OfType<ToolChromeControl>()));
        styles.Add(PanelGrip(x => x.OfType<ToolChromeControl>().Class(":active")));
        styles.AddRange(FloatingToolboxHeader());
        styles.Add(PanelOutline());
        styles.Add(FlyoutList());
        styles.Add(OptionsBarField());
        styles.Add(OptionsBarFieldFrame(null));
        styles.Add(OptionsBarFieldFrame(":focus-within"));
        styles.Add(FlyoutRow());
        styles.Add(FlyoutRowHover());
        styles.Add(ToolButton());
        styles.Add(ToolButtonHover());
        styles.Add(ToolButtonActive());
        styles.Add(ToolButtonActiveHover());
        styles.Add(ColorPickerTheme());
    }

    /// <summary>The slim grip bar at the top of a floating panel.</summary>
    private static Style FloatingPanelGrip()
    {
        var style = new Style(x => x.OfType<HostWindowTitleBar>());
        style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brush.Parse("#3C3C3C")));
        style.Setters.Add(new Setter(Layoutable.HeightProperty, 16.0));
        style.Setters.Add(new Setter(Layoutable.MinHeightProperty, 16.0));
        return style;
    }

    /// <summary>Panel header strip: neutral grey instead of the theme's accent blue, with no divider line.</summary>
    private static Style PanelGrip(Func<Selector?, Selector?> owner)
    {
        var style = new Style(x => owner(x)!.Template().OfType<Grid>().Name("PART_Grip"));
        style.Setters.Add(new Setter(Panel.BackgroundProperty, Brush.Parse("#3C3C3C")));
        return style;
    }

    /// <summary>
    /// The floating toolbox is a narrow strip, too narrow for the dock header's buttons, and none of them help here: the menu (Float, Dock)
    /// makes a second floating dock for a panel that already floats, and a strip of tools has nothing to maximize. They are hidden, which leaves
    /// the whole header free to drag the toolbox by. The title, which only showed as "T...", goes too.
    /// </summary>
    private static IEnumerable<Style> FloatingToolboxHeader()
    {
        foreach (var name in new[] { "PART_MenuButton", "PART_MaximizeRestoreButton", "PART_MaximizeButton", "PART_Title", "PART_TitleTextPanel" })
        {
            var style = new Style(x => x.OfType<HostWindow>().Class("floatingToolbox").Descendant().OfType<ToolChromeControl>().Template().Name(name));
            style.Setters.Add(new Setter(Visual.IsVisibleProperty, false));
            yield return style;
        }
        // With its buttons and title hidden the header would collapse to a hairline, so it keeps a comfortable height to grab, with a move cursor.
        var grip = new Style(x => x.OfType<HostWindow>().Class("floatingToolbox").Descendant().OfType<ToolChromeControl>().Template().OfType<Grid>().Name("PART_Grip"));
        grip.Setters.Add(new Setter(Layoutable.MinHeightProperty, 22.0));
        grip.Setters.Add(new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.SizeAll)));
        yield return grip;
    }

    /// <summary>Removes the thin outline the theme draws around docked tool panels.</summary>
    private static Style PanelOutline()
    {
        var style = new Style(x => x.OfType<ToolControl>().Template().OfType<Border>().Name("PART_Border"));
        style.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0)));
        return style;
    }

    /// <summary>A floating panel window: flat dark panel with no chrome borders.</summary>
    private static Style FloatingPanelHost()
    {
        var style = new Style(x => x.OfType<HostWindow>());
        style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brush.Parse("#323232")));
        style.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        return style;
    }

    /// <summary>The hidden-tool list: flat grey panel with a thin dark border.</summary>
    private static Style FlyoutList()
    {
        var style = new Style(x => x.OfType<FlyoutPresenter>().Class("pslist"));
        style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brush.Parse("#535353")));
        style.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brush.Parse("#262626")));
        style.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(2)));
        style.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)));
        style.Setters.Add(new Setter(Layoutable.MinWidthProperty, 250.0));
        return style;
    }

    /// <summary>Compact, vertically centred number fields for the options bar.</summary>
    private static Style OptionsBarField()
    {
        var style = new Style(x => x.OfType<NumericUpDown>().Class("bar").Template().OfType<TextBox>());
        style.Setters.Add(new Setter(Layoutable.MinHeightProperty, 0.0));
        style.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(4, 0)));
        style.Setters.Add(new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(Layoutable.VerticalAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(TextBox.TextAlignmentProperty, TextAlignment.Center));
        return style;
    }

    /// <summary>The single outline around an options-bar number field; it brightens while the field has focus.</summary>
    private static Style OptionsBarFieldFrame(string? pseudoClass)
    {
        var style = new Style(x => pseudoClass == null ? x.OfType<NumericUpDown>().Class("bar") : x.OfType<NumericUpDown>().Class("bar").Class(pseudoClass));
        style.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brush.Parse(pseudoClass == null ? "#1E1E1E" : "#9A9A9A")));
        style.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        return style;
    }

    /// <summary>A row in the hidden-tool list.</summary>
    private static Style FlyoutRow()
    {
        var style = new Style(x => x.OfType<Button>().Class("psrow"));
        style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Layoutable.MinHeightProperty, 0.0));
        return style;
    }

    private static Style FlyoutRowHover()
    {
        var style = new Style(x => x.OfType<Button>().Class("psrow").Class(":pointerover").Template().OfType<ContentPresenter>());
        style.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Brush.Parse("#6E6E6E")));
        return style;
    }

    /// <summary>Flat toolbox buttons: no chrome until hovered, dark inset when the tool is active.</summary>
    private static Style ToolButton()
    {
        var style = new Style(x => x.OfType<Button>().Class("tool"));
        style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(3)));
        style.Setters.Add(new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        style.Setters.Add(new Setter(ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        return style;
    }

    private static Style ToolButtonHover() => PresenterBackground(x => x.OfType<Button>().Class("tool").Class(":pointerover"), "#4A4A4A");

    private static Style ToolButtonActive() => PresenterBackground(x => x.OfType<Button>().Class("tool").Class("active"), "#1E1E1E");

    private static Style ToolButtonActiveHover() => PresenterBackground(x => x.OfType<Button>().Class("tool").Class("active").Class(":pointerover"), "#1E1E1E");

    private static Style PresenterBackground(Func<Selector?, Selector?> button, string color)
    {
        var style = new Style(x => button(x)!.Template().OfType<ContentPresenter>());
        style.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Brush.Parse(color)));
        return style;
    }

    private static StyleInclude ColorPickerTheme()
    {
        var source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml");
        return new StyleInclude(source) { Source = source };
    }
}
