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
        MinWidth = 900;
        MinHeight = 480;
        var canvas = new DrawingCanvas();
        var undo = new Button { Content = "Undo", IsEnabled = false };
        var redo = new Button { Content = "Redo", IsEnabled = false };
        var clear = new Button { Content = "Clear", IsEnabled = false };
        var status = new TextBlock { Margin = new Thickness(20, 12) };
        var historyList = new ListBox();
        var updatingHistory = false;
        var frameList = new ListBox
        {
            Height = 76,
            ItemsPanel = new Avalonia.Controls.Templates.FuncTemplate<Panel?>(() =>
                new StackPanel { Orientation = Orientation.Horizontal })
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(frameList, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
        var addFrame = new Button { Content = "+ Frame" };
        var duplicateFrame = new Button { Content = "Duplicate" };
        var deleteFrame = new Button { Content = "Delete frame" };
        var play = new Button { Content = "Play" };
        var fps = new NumericUpDown { Minimum = 1, Maximum = 60, Value = 12, Increment = 1, Width = 90 };
        var onion = new CheckBox { Content = "Onion skin", IsChecked = true };
        var clock = new System.Diagnostics.Stopwatch();
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        var playbackStart = 0;
        void StopPlayback()
        {
            timer.Stop();
            clock.Stop();
            canvas.IsPlaying = false;
            play.Content = "Play";
            canvas.InvalidateVisual();
            UpdateStatus();
        }
        void TogglePlayback()
        {
            if (canvas.IsPlaying) { StopPlayback(); return; }
            canvas.CompleteStroke();
            playbackStart = canvas.SelectedFrame;
            canvas.IsPlaying = true;
            play.Content = "Stop";
            clock.Restart();
            timer.Start();
            canvas.InvalidateVisual();
            UpdateStatus();
        }
        timer.Tick += (_, _) =>
        {
            var index = PlaybackTiming.FrameAt(clock.Elapsed.TotalSeconds, (double)(fps.Value ?? 12), playbackStart, canvas.FrameCount);
            if (index != canvas.SelectedFrame) canvas.SelectFrame(index);
        };
        Closed += (_, _) => timer.Stop();
        play.Click += (_, _) => TogglePlayback();
        addFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); };
        duplicateFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(true); };
        deleteFrame.Click += (_, _) => { StopPlayback(); canvas.DeleteFrame(); };
        onion.IsCheckedChanged += (_, _) => { canvas.OnionSkin = onion.IsChecked == true; canvas.InvalidateVisual(); };
        frameList.SelectionChanged += (_, _) =>
        {
            if (updatingHistory || frameList.SelectedIndex < 0) return;
            var index = frameList.SelectedIndex;
            StopPlayback();
            canvas.SelectFrame(index);
        };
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
            {
                var position = historyList.SelectedIndex;
                StopPlayback();
                canvas.GoToHistory(position);
            }
        };
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var shortcutName = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
        ToolTip.SetTip(undo, $"{shortcutName}+Z");
        ToolTip.SetTip(redo, $"{shortcutName}+Shift+Z / {shortcutName}+Y");
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers == primary && e.Key == Key.Z)
            {
                StopPlayback(); canvas.Undo();
                e.Handled = true;
            }
            else if ((e.KeyModifiers == (primary | KeyModifiers.Shift) && e.Key == Key.Z) ||
                     (e.KeyModifiers == primary && e.Key == Key.Y))
            {
                StopPlayback(); canvas.Redo();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        void UpdateStatus()
        {
            updatingHistory = true;
            historyList.ItemsSource = canvas.HistoryLabels;
            historyList.SelectedIndex = canvas.HistoryPosition;
            if (frameList.ItemCount != canvas.FrameCount)
                frameList.ItemsSource = Enumerable.Range(1, canvas.FrameCount).Select(i => $"Frame {i}").ToArray();
            frameList.SelectedIndex = canvas.SelectedFrame;
            updatingHistory = false;
            deleteFrame.IsEnabled = canvas.FrameCount > 1 && !canvas.IsPlaying;
            addFrame.IsEnabled = duplicateFrame.IsEnabled = historyList.IsEnabled = fps.IsEnabled = !canvas.IsPlaying;
            undo.IsEnabled = canvas.CanUndo && !canvas.IsPlaying;
            redo.IsEnabled = canvas.CanRedo && !canvas.IsPlaying;
            clear.IsEnabled = canvas.HasDrawing && !canvas.IsPlaying;
            status.Text = $"1280 × 720 • Frame {canvas.SelectedFrame + 1}/{canvas.FrameCount} • {canvas.StrokeCount} strokes • Unsaved session";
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
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") };
        layout.Children.Add(toolbar);
        canvas.Margin = new Thickness(24, 0);
        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions("*,220") };
        workspace.Children.Add(canvas);
        Grid.SetColumn(historyPanel, 1);
        workspace.Children.Add(historyPanel);
        Grid.SetRow(workspace, 1);
        layout.Children.Add(workspace);
        var timeline = new StackPanel { Margin = new Thickness(20, 10), Spacing = 8 };
        timeline.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10,
            Children =
            {
                addFrame, duplicateFrame, deleteFrame, play,
                new TextBlock { Text = "FPS", VerticalAlignment = VerticalAlignment.Center }, fps, onion
            }
        });
        timeline.Children.Add(new TextBlock { Text = "Onion skin: previous = red · next = blue. One drawing per frame." });
        timeline.Children.Add(frameList);
        Grid.SetRow(timeline, 2);
        layout.Children.Add(timeline);
        Grid.SetRow(status, 3);
        layout.Children.Add(status);
        Content = layout;
        UpdateStatus();
    }
}
