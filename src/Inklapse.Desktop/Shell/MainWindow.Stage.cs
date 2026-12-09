using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Shell;

/// <summary>The central stage (canvas, zoom badge, inline text editor) and the focused full-screen editing mode.</summary>
public sealed partial class MainWindow
{
    private const int StageColumn = 4;
    private const int FocusNavColumn = 2;
    private const int FocusGapColumn = 3;

    private readonly Grid workspace = new() { ColumnDefinitions = new ColumnDefinitions("0,0,0,0,*,0,0") };
    private readonly TextBlock stageHeader = new() { Margin = new Thickness(20, 14), FontSize = 14, Foreground = Brush.Parse("#9098AB") };
    private readonly Button focusPreviousFrame = FocusNavButton("←  Previous", 72, 19, "Previous frame");
    private readonly Button focusNextFrame = FocusNavButton("Next  →", 72, 19, "Next frame");
    private readonly TextBlock focusFrameCounter = new() { Text = "FRAME 1 / 1", FontSize = 16, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, Foreground = Brush.Parse("#E4E0FF") };
    private Border focusNavPanel = null!;
    private bool focused;
    private WindowState stateBeforeFullScreen = WindowState.Normal;
    private bool menuRevealed;
    private GridLength[] savedColumns = Array.Empty<GridLength>();
    private double[] savedColumnMinimums = Array.Empty<double>();
    private Thickness savedCanvasMargin;

    private void BuildStage()
    {
        canvas.Margin = new Thickness(30);
        workspace.ColumnDefinitions[StageColumn].MinWidth = 300;
        focusNavPanel = BuildFocusNavPanel();
        Grid.SetColumn(focusNavPanel, FocusNavColumn);
        workspace.Children.Add(focusNavPanel);

        var stage = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Background = Brush.Parse("#101216") };
        stage.Children.Add(stageHeader);
        stage.Children.Add(InRow(canvas, 1));
        stage.Children.Add(InRow(BuildZoomBadge(), 1));
        stage.Children.Add(InRow(inlineEditor, 1));
        Grid.SetColumn(stage, StageColumn);
        workspace.Children.Add(stage);
        UpdateStageHeader();
        focusButton.Click += (_, _) => ToggleFocus();
    }

    private static T InRow<T>(T control, int row) where T : Control
    {
        Grid.SetRow(control, row);
        return control;
    }

    private Control BuildZoomBadge()
    {
        var text = new TextBlock { FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
        var badge = new Border
        {
            IsVisible = false, IsHitTestVisible = false, Background = Brush.Parse("#B92B2F3A"), CornerRadius = new CornerRadius(5),
            Padding = new Thickness(9, 5), Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Child = text
        };
        canvas.ZoomChanged += () =>
        {
            UpdateStageHeader();
            text.Text = $"{canvas.ZoomFactor * 100:0}% of fit";
            badge.IsVisible = canvas.ZoomFactor > 1;
        };
        return badge;
    }

    private void UpdateStageHeader() =>
        stageHeader.Text = $"STAGE   /   {(canvas.ZoomFactor == 1 ? "Fit" : $"{canvas.ZoomFactor * 100:0}% of fit")} · Ctrl+wheel zoom · Middle-drag pan";

    private static Button FocusNavButton(string text, double height, double fontSize, string tip)
    {
        var button = new Button
        {
            Content = text, Height = height, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, FontSize = fontSize
        };
        ToolTip.SetTip(button, tip);
        return button;
    }

    /// <summary>The sidebar shown in focused editing: previous/next frame, a new-frame button and the colour button.</summary>
    private Border BuildFocusNavPanel()
    {
        var newFrame = FocusNavButton("+  New frame", 64, 17, "New blank frame");
        newFrame.Background = Brush.Parse("#6258DC");
        newFrame.Bind(IsEnabledProperty, addFrame.GetObservable(IsEnabledProperty));
        newFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); canvas.Focus(); };
        return new Border
        {
            IsVisible = false, Background = Brush.Parse("#20242D"),
            Child = new StackPanel
            {
                Margin = new Thickness(12, 18), Spacing = 18,
                Children =
                {
                    new TextBlock { Text = "FRAMES", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#A8AFBF") },
                    focusPreviousFrame, focusFrameCounter, focusNextFrame, newFrame, colors.FocusModeButton
                }
            }
        };
    }

    private void ToggleFocus()
    {
        canvas.CompleteStroke();
        focused = !focused;
        if (focused) EnterFocus();
        else LeaveFocus();
        canvas.Focus();
    }

    private bool IsFullScreen => WindowState == WindowState.FullScreen;

    /// <summary>Like a browser's F11: the window covers the whole screen, taskbar included, and the menu bar hides.</summary>
    private void ToggleFullScreen()
    {
        if (IsFullScreen)
        {
            ExitFullScreen();
            return;
        }
        stateBeforeFullScreen = WindowState;
        WindowState = WindowState.FullScreen;
    }

    private void ExitFullScreen()
    {
        if (IsFullScreen) WindowState = stateBeforeFullScreen;
    }

    /// <summary>In full screen the menu bar hides, and reappears while the pointer rests at the top edge of the screen.</summary>
    private void WireFullScreenMenu()
    {
        PropertyChanged += (_, e) =>
        {
            if (e.Property != WindowStateProperty) return;
            menuRevealed = false;
            UpdateMenuVisibility();
        };
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (!IsFullScreen || focused) return;
            var y = e.GetPosition(this).Y;
            if (!menuRevealed && y <= 3) menuRevealed = true;
            else if (menuRevealed && y > menu.Bounds.Height + 12) menuRevealed = false;
            else return;
            UpdateMenuVisibility();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void UpdateMenuVisibility() => menu.IsVisible = !focused && (!IsFullScreen || menuRevealed);

    private void ExitFocus()
    {
        if (focused) ToggleFocus();
    }

    private void EnterFocus()
    {
        savedColumns = workspace.ColumnDefinitions.Select(column => column.Width).ToArray();
        savedColumnMinimums = workspace.ColumnDefinitions.Select(column => column.MinWidth).ToArray();
        savedCanvasMargin = canvas.Margin;
        dock.HidePanelsForFocus();
        SetChromeVisible(false);
        for (var i = 1; i < workspace.ColumnDefinitions.Count; i++)
        {
            workspace.ColumnDefinitions[i].MinWidth = 0;
            workspace.ColumnDefinitions[i].Width = i == StageColumn ? new GridLength(1, GridUnitType.Star) :
                i == FocusNavColumn ? new GridLength(200) : i == FocusGapColumn ? new GridLength(6) : new GridLength(0);
        }
        canvas.Margin = new Thickness(10);
        focusButton.Content = "▣";
        focusAddFrame.IsVisible = false;
        focusNavPanel.IsVisible = true;
    }

    private void LeaveFocus()
    {
        for (var i = 1; i < workspace.ColumnDefinitions.Count; i++)
        {
            workspace.ColumnDefinitions[i].MinWidth = savedColumnMinimums[i];
            workspace.ColumnDefinitions[i].Width = savedColumns[i];
        }
        SetChromeVisible(true);
        dock.RestorePanelsAfterFocus();
        canvas.Margin = savedCanvasMargin;
        focusButton.Content = "⛶";
        focusAddFrame.IsVisible = true;
        focusNavPanel.IsVisible = false;
    }

    /// <summary>Shows or hides everything around the stage: title bar, menu, status line and the stage header.</summary>
    private void SetChromeVisible(bool visible)
    {
        topBar.IsVisible = status.IsVisible = stageHeader.IsVisible = visible;
        UpdateMenuVisibility();
    }
}
