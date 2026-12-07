using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Inklapse.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
}

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        Title = "Inklapse";
        Width = 1100;
        Height = 760;
        MinWidth = 640;
        MinHeight = 480;
        var canvas = new DrawingCanvas();
        var undo = new Button { Content = "Undo", IsEnabled = false };
        var redo = new Button { Content = "Redo", IsEnabled = false };
        var clear = new Button { Content = "Clear", IsEnabled = false };
        var status = new TextBlock { Margin = new Thickness(20, 12) };
        var historyList = new ListBox();
        var updatingHistory = false;
        var historyPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(0, 0, 20, 0)
        };
        historyPanel.Children.Add(new TextBlock { Text = "History", FontSize = 18, Margin = new Thickness(8) });
        Grid.SetRow(historyList, 1);
        historyPanel.Children.Add(historyList);
        var historyHint = new TextBlock
        {
            Text = "Select an edit to restore it. A new edit replaces redo history.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Margin = new Thickness(8)
        };
        Grid.SetRow(historyHint, 2);
        historyPanel.Children.Add(historyHint);
        historyList.SelectionChanged += (_, _) =>
        {
            if (!updatingHistory && historyList.SelectedIndex >= 0)
                canvas.GoToHistory(historyList.SelectedIndex);
        };
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var shortcutName = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
        ToolTip.SetTip(undo, $"{shortcutName}+Z");
        ToolTip.SetTip(redo, $"{shortcutName}+Shift+Z / {shortcutName}+Y");
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers == primary && e.Key == Key.Z)
            {
                canvas.Undo();
                e.Handled = true;
            }
            else if ((e.KeyModifiers == (primary | KeyModifiers.Shift) && e.Key == Key.Z) ||
                     (e.KeyModifiers == primary && e.Key == Key.Y))
            {
                canvas.Redo();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        void UpdateStatus()
        {
            updatingHistory = true;
            historyList.ItemsSource = canvas.HistoryLabels;
            historyList.SelectedIndex = canvas.HistoryPosition;
            updatingHistory = false;
            undo.IsEnabled = canvas.CanUndo;
            redo.IsEnabled = canvas.CanRedo;
            clear.IsEnabled = canvas.HasDrawing;
            status.Text = $"1280 × 720 • Pencil • {canvas.StrokeCount} strokes • Unsaved session";
        }
        canvas.DrawingChanged += UpdateStatus;
        undo.Click += (_, _) => canvas.Undo();
        redo.Click += (_, _) => canvas.Redo();
        clear.Click += (_, _) => canvas.ClearDrawing();
        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock { Text = "Inklapse", FontSize = 24, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "Pencil", VerticalAlignment = VerticalAlignment.Center },
                undo, redo, clear
            }
        };
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        layout.Children.Add(toolbar);
        canvas.Margin = new Thickness(24, 0);
        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions("*,220") };
        workspace.Children.Add(canvas);
        Grid.SetColumn(historyPanel, 1);
        workspace.Children.Add(historyPanel);
        Grid.SetRow(workspace, 1);
        layout.Children.Add(workspace);
        Grid.SetRow(status, 2);
        layout.Children.Add(status);
        Content = layout;
        UpdateStatus();
    }
}
