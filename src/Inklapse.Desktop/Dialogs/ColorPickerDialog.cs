using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Dialogs;

public static class ColorPickerDialog
{
    /// <summary>Shows the picker for a "#RRGGBB" colour and returns the chosen "#RRGGBB", or null when cancelled.</summary>
    public static async Task<string?> ShowHex(Window owner, string initialHex) =>
        await Show(owner, Color.Parse(initialHex)) is { } chosen ? HexColor.Format(chosen.R, chosen.G, chosen.B) : null;

    public static async Task<Color?> Show(Window owner, Color initial)
    {
        var view = new ColorView
        {
            Color = initial,
            IsAlphaEnabled = false,
            IsAlphaVisible = false,
            IsHexInputVisible = true,
            IsColorSpectrumVisible = true,
            IsColorSpectrumSliderVisible = true,
            IsColorComponentsVisible = true,
            IsColorPreviewVisible = true,
            IsColorPaletteVisible = true,
            MinWidth = 380,
            MinHeight = 365
        };
        var dialog = new Window
        {
            Title = "Choose brush color",
            Width = 480,
            Height = 620,
            MinWidth = 430,
            MinHeight = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#20232B")
        };
        var cancel = new Button { Content = "Cancel" };
        var apply = new Button { Content = "Use color", Background = Brush.Parse("#6258DC") };
        cancel.Click += (_, _) => dialog.Close((Color?)null);
        apply.Click += (_, _) => dialog.Close((Color?)view.Color);
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { cancel, apply }
        };
        dialog.Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(18),
            Children =
            {
                view,
                actions
            }
        };
        Grid.SetRow(actions, 1);
        return await dialog.ShowDialog<Color?>(owner);
    }
}
