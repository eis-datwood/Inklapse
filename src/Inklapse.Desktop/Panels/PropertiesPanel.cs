using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// The Properties panel: size, look, rig and keys of whatever is selected, kept beside the canvas so the options bar stays one steady line for the tool.
/// The Draw, Rig and Animate workspaces choose which of these sections show.
/// </summary>
public sealed class PropertiesPanel : Border
{
    public PropertiesPanel(OptionsBar bar)
    {
        var empty = new TextBlock
        {
            Text = "Select a part, shape or text to see its size, look, parent, joints and keys here.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brush.Parse("#9FA8BC"), FontSize = 14, Margin = new Thickness(14)
        };
        var stack = new StackPanel { Children = { empty, bar.PropertiesContent } };
        Child = new ScrollViewer { Content = stack, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Background = Brush.Parse("#2B2B2B");
        void Sync() => empty.IsVisible = !bar.HasProperties;
        bar.PropertiesChanged += Sync;
        Sync();
    }
}
