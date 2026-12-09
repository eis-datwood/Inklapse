using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Settings;

/// <summary>
/// The Shortcuts page of the Settings dialog: every command with its key. Click a key, press the new combination, done.
/// Taking a key that another command uses moves it, and says so. Escape cannot be reassigned.
/// </summary>
internal sealed class ShortcutsPage
{
    private const string AccentColor = "#B7AFFA";
    private const string MutedColor = "#A8AFBF";

    private readonly StackPanel root = new() { Spacing = 10 };
    private readonly StackPanel list = new() { Spacing = 2 };
    private readonly TextBox search = new() { Watermark = "Search commands or keys", Width = 280 };
    private readonly TextBlock status = new() { FontSize = 14, Foreground = Brush.Parse(AccentColor), TextWrapping = TextWrapping.Wrap, MinHeight = 20 };
    private string? capturingId;

    private ShortcutsPage()
    {
        var resetAll = new Button { Content = "Reset all to defaults" };
        resetAll.Click += (_, _) => { Change(new Dictionary<string, string>(), "All shortcuts are back to their defaults."); };
        search.TextChanged += (_, _) => Rebuild();
        root.Children.Add(new TextBlock { Text = "Keyboard shortcuts", FontSize = 22, FontWeight = FontWeight.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = "Click a shortcut, then press the keys you want. Escape always leaves full screen and focus mode and cannot be changed.",
            FontSize = 14, Foreground = Brush.Parse(MutedColor), TextWrapping = TextWrapping.Wrap
        });
        root.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { search, resetAll } });
        root.Children.Add(status);
        root.Children.Add(list);
        root.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Rebuild();
    }

    public static Control Build() => new ShortcutsPage().root;

    private static IReadOnlyDictionary<string, string> Overrides => SettingsService.Current.Shortcuts;

    private void Rebuild()
    {
        list.Children.Clear();
        var filter = search.Text?.Trim() ?? "";
        var map = ShortcutService.Current;
        foreach (var group in ShortcutCatalog.All.GroupBy(action => action.Category))
        {
            var rows = group.Where(action => Matches(action, map.GestureOf(action.Id), filter)).ToList();
            if (rows.Count == 0) continue;
            list.Children.Add(new TextBlock { Text = group.Key, FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 14, 0, 4) });
            foreach (var action in rows) list.Children.Add(BuildRow(action, map.GestureOf(action.Id)));
        }
    }

    private static bool Matches(ShortcutAction action, string gesture, string filter) =>
        filter == "" || action.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
        ShortcutService.DisplayGesture(gesture).Contains(filter, StringComparison.OrdinalIgnoreCase);

    private Control BuildRow(ShortcutAction action, string gesture)
    {
        var changed = Overrides.ContainsKey(action.Id);
        var key = new Button
        {
            Content = capturingId == action.Id ? "Press keys…" : gesture == "" ? "Not set" : ShortcutService.DisplayGesture(gesture),
            Width = 190, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
            Foreground = Brush.Parse(capturingId == action.Id ? AccentColor : changed ? AccentColor : gesture == "" ? MutedColor : "#FFFFFF")
        };
        key.Click += (_, _) => BeginCapture(action.Id, key);
        key.LostFocus += (_, _) => { if (capturingId == action.Id) { capturingId = null; Rebuild(); } };
        var clear = SmallButton("✕", "Remove this shortcut", gesture != "");
        clear.Click += (_, _) => Change(ShortcutMap.Unbind(Overrides, action.Id), $"{action.Name} has no shortcut now.");
        var reset = SmallButton("↺", "Back to the default", changed);
        reset.Click += (_, _) => Change(ShortcutMap.Reset(Overrides, action.Id), $"{action.Name} is back to its default.");

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), MinHeight = 36 };
        var name = new TextBlock { Text = action.Name, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (control, column) in new (Control, int)[] { (name, 0), (key, 1), (clear, 2), (reset, 3) })
        {
            Grid.SetColumn(control, column);
            row.Children.Add(control);
        }
        return row;
    }

    private static Button SmallButton(string glyph, string tip, bool enabled)
    {
        var button = new Button { Content = glyph, Width = 34, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = enabled, Margin = new Thickness(0, 0, 4, 0) };
        ToolTip.SetTip(button, tip);
        return button;
    }

    private void BeginCapture(string actionId, Button button)
    {
        capturingId = actionId;
        status.Text = "";
        button.Content = "Press keys…";
        button.Foreground = Brush.Parse(AccentColor);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (capturingId is not { } id) return;
        e.Handled = true;
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) { Finish("Cancelled."); return; }
        if (ShortcutService.FromEvent(e) is not { } gesture) return;
        if (!gesture.IsAssignable)
        {
            // A bare Ctrl/Shift/Alt press is just the start of a combination; only Escape needs an explanation.
            if (gesture.Key == ShortcutGesture.ReservedKey) status.Text = "Escape is reserved and cannot be assigned.";
            return;
        }
        var name = ShortcutCatalog.Find(id)?.Name ?? id;
        var overrides = ShortcutMap.Assign(Overrides, id, gesture, out var displaced);
        var shown = ShortcutService.DisplayGesture(gesture.ToString());
        var message = displaced == null
            ? $"{name} is now {shown}."
            : $"{name} is now {shown}. It was used by {ShortcutCatalog.Find(displaced)?.Name}, which now has no shortcut.";
        capturingId = null;
        Change(overrides, message);
    }

    private void Finish(string message)
    {
        capturingId = null;
        status.Text = message;
        Rebuild();
    }

    private void Change(Dictionary<string, string> overrides, string message)
    {
        capturingId = null;
        SettingsService.Update(settings => settings with { Shortcuts = overrides });
        status.Text = message;
        Rebuild();
    }
}
