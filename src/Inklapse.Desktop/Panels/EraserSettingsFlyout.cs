using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The eraser's brush picker, opened by right-clicking the canvas with an eraser tool: a size slider and field plus
/// round presets, kept in sync with the options bar's eraser size.
/// </summary>
public sealed class EraserSettingsFlyout
{
    private static readonly double[] PresetSizes = { 3, 6, 12, 20, 35, 55, 80 };

    private readonly NumericUpDown shared;
    private readonly Slider slider = new() { Minimum = 1, Maximum = 100, Width = 230 };
    private readonly NumericUpDown field = new() { Minimum = 1, Maximum = 100, Increment = 1, Width = 100, FormatString = "0\" px\"" };
    private bool syncing;

    public EraserSettingsFlyout(NumericUpDown sharedSize)
    {
        shared = sharedSize;
        slider.ValueChanged += (_, _) => Apply(slider.Value);
        field.ValueChanged += (_, _) => Apply((double)(field.Value ?? 12));
        shared.ValueChanged += (_, _) => Show((double)(shared.Value ?? 12));
        Show((double)(shared.Value ?? 12));

        Flyout = new Flyout
        {
            Placement = PlacementMode.Pointer,
            Content = new StackPanel
            {
                Width = 270, Margin = new Thickness(8), Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "ERASER BRUSH", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B7AFFA") },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "Size:", VerticalAlignment = VerticalAlignment.Center }, field } },
                    slider,
                    BuildPresets()
                }
            }
        };
    }

    public Flyout Flyout { get; }

    private void Apply(double value)
    {
        if (syncing) return;
        shared.Value = (decimal)Math.Round(value);
    }

    private void Show(double value)
    {
        syncing = true;
        slider.Value = value;
        field.Value = (decimal)Math.Round(value);
        syncing = false;
    }

    private WrapPanel BuildPresets()
    {
        var panel = new WrapPanel();
        foreach (var size in PresetSizes)
        {
            var diameter = Math.Max(6, Math.Min(34, size * 0.6 + 4));
            var button = new Button
            {
                Width = 42, Height = 42, Margin = new Thickness(2), Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Content = new Ellipse { Width = diameter, Height = diameter, Fill = Brushes.White }
            };
            ToolTip.SetTip(button, $"{size:0} px");
            button.Click += (_, _) => Apply(size);
            panel.Children.Add(button);
        }
        return panel;
    }
}
