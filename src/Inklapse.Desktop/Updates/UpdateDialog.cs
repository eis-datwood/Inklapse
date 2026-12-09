using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Updates;

/// <summary>Tells the user a newer release exists, shows its notes as readable, scrollable text, and returns the button they chose.</summary>
public static class UpdateDialog
{
    public const string Later = "Later";
    public const string ViewRelease = "View release";
    public const string Install = "Download and install";

    private const double NotesMaxHeight = 300;

    public static async Task<string?> Show(Window owner, UpdateInfo update, ReleaseVersion current)
    {
        var dialog = new Window
        {
            Title = "Update available", Width = 560, SizeToContent = SizeToContent.Height,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#20232B")
        };
        var notes = ReleaseNotes.ToPlainText(update.Notes);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var choice in new[] { Later, ViewRelease, Install })
        {
            var button = new Button { Content = choice };
            button.Click += (_, _) => dialog.Close(choice);
            buttons.Children.Add(button);
        }
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 16,
            Children =
            {
                new TextBlock { Text = "Update available", FontSize = 20, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = $"Inklapse {update.Version} is available. You have {current}.", TextWrapping = TextWrapping.Wrap },
                NotesBox(notes),
                new TextBlock { Text = "Installing closes Inklapse and runs the installer.", Foreground = Brush.Parse("#A8AFBF"), TextWrapping = TextWrapping.Wrap },
                buttons
            }
        };
        return await dialog.ShowDialog<string?>(owner);
    }

    private static Control NotesBox(string notes) => new Border
    {
        Background = Brush.Parse("#1A1D24"), CornerRadius = new CornerRadius(4), Padding = new Thickness(12),
        IsVisible = notes.Length > 0,
        Child = new ScrollViewer
        {
            MaxHeight = NotesMaxHeight, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = new TextBlock { Text = notes, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = Brush.Parse("#D8DCE6"), Margin = new Thickness(0, 0, 12, 0) }
        }
    };
}
