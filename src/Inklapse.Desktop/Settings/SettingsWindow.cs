using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Settings;

/// <summary>
/// The Settings dialog: categories on the left, the chosen category's options on the right.
/// Changes apply and save immediately. Add a category by adding one entry to <see cref="Pages"/>.
/// </summary>
public sealed class SettingsWindow : Window
{
    private static SettingsWindow? open;

    private readonly record struct Page(string Title, Func<Control> Build);

    private static readonly Page[] Pages =
    {
        new("Timeline", BuildTimelinePage),
        new("Shortcuts", ShortcutsPage.Build)
    };

    private readonly ContentControl content = new() { Padding = new Thickness(24) };

    private SettingsWindow()
    {
        Title = "Settings";
        Width = 760;
        Height = 520;
        MinWidth = 560;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush.Parse("#20232B");

        var categories = new ListBox { ItemsSource = Pages.Select(page => page.Title).ToArray(), Background = Brush.Parse("#1A1D24"), FontSize = 16, Width = 190 };
        categories.SelectionChanged += (_, _) => { if (categories.SelectedIndex >= 0) content.Content = Pages[categories.SelectedIndex].Build(); };
        categories.SelectedIndex = 0;

        var close = new Button { Content = "Close", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16) };
        close.Click += (_, _) => Close();

        var right = new DockPanel();
        DockPanel.SetDock(close, Avalonia.Controls.Dock.Bottom);
        right.Children.Add(close);
        right.Children.Add(new ScrollViewer { Content = content });

        var layout = new DockPanel();
        DockPanel.SetDock(categories, Avalonia.Controls.Dock.Left);
        layout.Children.Add(categories);
        layout.Children.Add(right);
        Content = layout;
        Closed += (_, _) => open = null;
    }

    public static void ShowOrActivate(Window owner)
    {
        if (open != null) { open.Activate(); return; }
        open = new SettingsWindow();
        open.Show(owner);
    }

    private static Control BuildTimelinePage()
    {
        var background = new CheckBox { IsChecked = SettingsService.Current.ShowBackgroundInTimelinePreviews, Content = "Show the background in every frame preview" };
        background.IsCheckedChanged += (_, _) =>
            SettingsService.Update(settings => settings with { ShowBackgroundInTimelinePreviews = background.IsChecked == true });
        return Section("Timeline", background,
            "Off (default): a frame's preview shows only what is drawn on that frame.\nOn: previews also include the background layer, like the finished animation.");
    }

    private static StackPanel Section(string title, Control setting, string description) => new()
    {
        Spacing = 10,
        Children =
        {
            new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.SemiBold },
            setting,
            new TextBlock { Text = description, FontSize = 14, Foreground = Brush.Parse("#A8AFBF"), TextWrapping = TextWrapping.Wrap }
        }
    };
}
