using Avalonia.Layout;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Inklapse.Desktop.Shell;

/// <summary>The timeline panel, frame commands, history list and the status line.</summary>
public sealed partial class MainWindow
{
    private readonly Button undo = new() { Content = "Undo", IsEnabled = false };
    private readonly Button redo = new() { Content = "Redo", IsEnabled = false };
    private readonly Button clear = new() { Content = "Clear", IsEnabled = false };
    private readonly Button addFrame = new() { Content = "+ Frame" };
    private readonly Button duplicateFrame = new() { Content = "Duplicate" };
    private readonly Button deleteFrame = new() { Content = "Delete frame" };
    private readonly Button deleteClip = new() { Content = "Delete block", IsEnabled = false };
    private readonly Button play;
    private readonly NumericUpDown fps = new() { Minimum = 1, Maximum = 60, Value = DefaultFps, Increment = 1, Width = 120, FormatString = "0.##" };
    private readonly NumericUpDown hold = new() { Minimum = 1, Maximum = 1001000, Value = 1, Increment = 1, Width = 92, FormatString = "0" };
    private readonly CheckBox onion = new() { Content = "Onion skin", IsChecked = true };
    private readonly CheckBox backgroundMode = new() { Content = "Edit background", Margin = new Thickness(6) };
    private readonly ListBox historyList = new();
    private readonly TextBlock status = new() { Margin = new Thickness(20, 10), FontSize = 14, Foreground = Brush.Parse("#9098AB") };
    private readonly TextBlock documentName = new()
    {
        MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 14, Foreground = Brush.Parse("#A8AFBF"), VerticalAlignment = VerticalAlignment.Center
    };
    private Grid historyPanel = null!;
    private Grid timelinePanel = null!;
    private bool updatingHistory;
    private bool updatingHold;

    private void StopPlayback() => playback.Stop();

    private void BuildHistoryPanel()
    {
        var hint = new TextBlock
        {
            Text = "Select an edit to restore it. A new edit replaces redo history.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8)
        };
        Grid.SetRow(hint, 1);
        historyPanel = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(12, 0, 12, 0), Background = Brush.Parse("#1D2028") };
        historyPanel.Children.Add(historyList);
        historyPanel.Children.Add(hint);
        historyList.SelectionChanged += (_, _) =>
        {
            if (updatingHistory || historyList.SelectedIndex < 0) return;
            StopPlayback();
            canvas.GoToHistory(historyList.SelectedIndex);
        };
    }

    private void BuildTimelinePanel()
    {
        var holdLabel = new TextBlock { Text = "Hold (ticks)", VerticalAlignment = VerticalAlignment.Center };
        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10,
            Children =
            {
                addFrame, duplicateFrame, deleteFrame, deleteClip, play,
                new TextBlock { Text = "FPS", VerticalAlignment = VerticalAlignment.Center }, fps,
                holdLabel, hold, onion
            }
        };
        var hint = new TextBlock
        {
            Text = "Select a clip, then Ctrl+click an empty tick in its row to repeat it. Drag clips or edges to edit. Ctrl+wheel zooms.",
            Foreground = Brush.Parse("#9098AB")
        };
        advancedTimelineControls.AddRange(new Control[] { deleteClip, holdLabel, hold, hint });
        Grid.SetRow(hint, 1);
        Grid.SetRow(timelineView, 2);
        timelinePanel = new Grid { Margin = new Thickness(20, 10), RowDefinitions = new RowDefinitions("Auto,Auto,*"), RowSpacing = 8 };
        timelinePanel.Children.Add(controls);
        timelinePanel.Children.Add(hint);
        timelinePanel.Children.Add(timelineView);
    }

    /// <summary>Hooks up the buttons and fields that edit frames. Every edit first stops playback.</summary>
    private void WireFrameButtons()
    {
        ToolTip.SetTip(undo, $"{PrimaryName}+Z");
        ToolTip.SetTip(redo, $"{PrimaryName}+Shift+Z / {PrimaryName}+Y");
        ToolTip.SetTip(backgroundMode, "Edit strokes, images, and text visible on every frame");
        undo.Click += (_, _) => canvas.Undo();
        redo.Click += (_, _) => canvas.Redo();
        clear.Click += (_, _) => canvas.ClearDrawing();
        addFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); };
        duplicateFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(true); };
        deleteFrame.Click += (_, _) => { StopPlayback(); canvas.DeleteFrame(); };
        deleteClip.Click += (_, _) => { StopPlayback(); canvas.DeleteSelectedExposure(); };
        focusAddFrame.Bind(IsEnabledProperty, addFrame.GetObservable(IsEnabledProperty));
        focusAddFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); canvas.Focus(); };
        focusPreviousFrame.Click += (_, _) => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame - 1); canvas.Focus(); };
        focusNextFrame.Click += (_, _) => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame + 1); canvas.Focus(); };
        onion.IsCheckedChanged += (_, _) => { canvas.OnionSkin = onion.IsChecked == true; canvas.InvalidateVisual(); };
        fps.ValueChanged += (_, _) => { if (canvas.IsPlaying) StopPlayback(); UpdateStatus(); };
        hold.ValueChanged += (_, _) =>
        {
            if (updatingHold || hold.Value is not { } value) return;
            if (canvas.IsPlaying) StopPlayback();
            canvas.SetSelectedFrameDuration((int)value);
        };
        backgroundMode.IsCheckedChanged += (_, _) =>
        {
            canvas.CompleteStroke();
            canvas.EditBackground = backgroundMode.IsChecked == true;
            canvas.InvalidateVisual();
            UpdateStatus();
        };
    }

    /// <summary>Connects the timeline view's gestures to canvas edits.</summary>
    private void WireTimelineView()
    {
        timelineView.SelectFrame = index => EditFrames(() => canvas.SelectFrame(index));
        timelineView.KeyLaneClicked = (id, tick) => { StopPlayback(); canvas.SelectParts(new List<Guid> { id }); canvas.ScrubTo(tick); UpdateStatus(); };
        timelineView.Scrub = tick => { StopPlayback(); canvas.ScrubTo(tick); UpdateStatus(); };
        timelineView.SelectBackground = () => { StopPlayback(); backgroundMode.IsChecked = true; };
        timelineView.RowExtendsToEnd = canvas.RowExtendsToEnd;
        timelineView.SetRowExtendsToEnd = (frame, enabled) => { StopPlayback(); canvas.SetRowExtendsToEnd(frame, enabled); };
        timelineView.ChangeDuration = (index, duration) => EditFrames(() => canvas.SetExposureDuration(index, duration));
        timelineView.ShiftBoundary = (index, ticks) => EditFrames(() => canvas.TrimExposureStart(index, ticks));
        timelineView.ReorderFrame = (from, to) => EditFrames(() => canvas.MoveFrame(from, to));
        timelineView.MoveStart = (index, start) => EditFrames(() => canvas.MoveExposureStart(index, start));
        timelineView.SelectExposure = id => EditFrames(() => canvas.SelectExposure(id));
        timelineView.CopyExposure = (id, start) => EditFrames(() => canvas.CopyExposure(id, start));
    }

    /// <summary>Stops playback and leaves background editing, then runs a frame edit.</summary>
    private void EditFrames(Action edit)
    {
        StopPlayback();
        backgroundMode.IsChecked = false;
        edit();
    }

    /// <summary>Redraws the timeline when a setting that affects it (such as frame-preview contents) changes.</summary>
    private void WireTimelineSettings() => SettingsService.Changed += () => { timelineView.Invalidate(); UpdateStatus(); RefreshMenuGestures(); RefreshToolTips(); };

    private void UpdateStatus()
    {
        documentName.Text = (currentPath == null ? "Untitled animation" : Path.GetFileName(currentPath)) + (IsDirty() ? "  •" : "");
        Title = documentName.Text + " — Inklapse" + BuildLabel;
        RefreshHistoryList();
        if (backgroundMode.IsChecked != canvas.EditBackground) backgroundMode.IsChecked = canvas.EditBackground;
        timelineView.Update(canvas, CurrentFps);
        RefreshHold();
        RefreshCommandStates();
        focusFrameCounter.Text = $"FRAME {canvas.SelectedFrame + 1} / {canvas.FrameCount}";
        status.Text = $"1280 × 720 • {canvas.Layers[canvas.ActiveLayer].Name}{(canvas.Layers[canvas.ActiveLayer].Locked ? " (locked)" : canvas.Layers[canvas.ActiveLayer].Visible ? "" : " (hidden)")} · {(canvas.EditBackground ? "on every frame" : $"Frame {canvas.SelectedFrame + 1}/{canvas.FrameCount}")} • " +
            $"{canvas.ExposureCount} clips • {canvas.StrokeCount} strokes • {(IsDirty() ? "Modified" : currentPath == null ? "New project" : "Saved")}";
    }

    private void RefreshHistoryList()
    {
        updatingHistory = true;
        historyList.ItemsSource = canvas.HistoryLabels;
        historyList.SelectedIndex = canvas.HistoryPosition;
        updatingHistory = false;
    }

    private void RefreshHold()
    {
        updatingHold = true;
        hold.Value = canvas.SelectedFrameDuration;
        updatingHold = false;
        hold.IsEnabled = !canvas.EditBackground && !canvas.IsPlaying;
    }

    private void RefreshCommandStates()
    {
        var idle = !canvas.IsPlaying;
        deleteFrame.IsEnabled = canvas.FrameCount > 1 && idle;
        deleteClip.IsEnabled = canvas.CanDeleteSelectedExposure && idle;
        addFrame.IsEnabled = duplicateFrame.IsEnabled = historyList.IsEnabled = idle;
        focusPreviousFrame.IsEnabled = canvas.SelectedFrame > 0 && idle;
        focusNextFrame.IsEnabled = canvas.SelectedFrame + 1 < canvas.FrameCount && idle;
        undo.IsEnabled = canvas.CanUndo && idle;
        redo.IsEnabled = canvas.CanRedo && idle;
        clear.IsEnabled = canvas.HasDrawing && idle;
        propertiesItem.IsEnabled = canvas.SelectedObject != null;
    }
}
