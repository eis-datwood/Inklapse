using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>A flyout of one-click size/opacity/hardness presets. Editing any of the three values by hand clears the highlighted preset.</summary>
public sealed class BrushPresetsFlyout
{
    private static readonly IBrush Selected = Brush.Parse("#3D396B");
    private static readonly IBrush Normal = Brush.Parse("#292D37");

    private readonly List<(Button Button, BrushPreset Preset)> buttons = new();

    public BrushPresetsFlyout(NumericUpDown size, NumericUpDown opacity, NumericUpDown hardness, Action selectBrushTool)
    {
        var list = new StackPanel { Width = 245, Spacing = 9, Margin = new Thickness(6) };
        foreach (var preset in BrushPreset.Defaults)
        {
            var button = CreateButton(preset, isFirst: buttons.Count == 0);
            button.Click += (_, _) =>
            {
                size.Value = preset.Size;
                opacity.Value = preset.OpacityPercent;
                hardness.Value = preset.HardnessPercent;
                selectBrushTool();
                Highlight(button);
            };
            buttons.Add((button, preset));
            list.Children.Add(button);
        }
        size.ValueChanged += (_, _) => Highlight(null);
        opacity.ValueChanged += (_, _) => Highlight(null);
        hardness.ValueChanged += (_, _) => Highlight(null);

        Flyout = new Flyout
        {
            Placement = PlacementMode.Right,
            Content = new ScrollViewer
            {
                Content = list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            }
        };
    }

    public Flyout Flyout { get; }

    private static Button CreateButton(BrushPreset preset, bool isFirst) => new()
    {
        Padding = new Thickness(8, 5), Margin = new Thickness(8, 0), Background = isFirst ? Selected : Normal,
        Content = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new BrushPreview { Height = 25, StrokeWidth = (double)Math.Min(preset.Size, 14), InkOpacity = (double)preset.OpacityPercent / 100, Hardness = (double)preset.HardnessPercent / 100 },
                new TextBlock { Text = preset.Name, FontSize = 14 }
            }
        }
    };

    private void Highlight(Button? chosen)
    {
        foreach (var (button, _) in buttons) button.Background = button == chosen ? Selected : Normal;
    }
}
