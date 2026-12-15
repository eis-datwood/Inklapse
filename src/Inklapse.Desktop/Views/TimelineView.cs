using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Inklapse.Desktop.Views;

public sealed class TimelineView : Grid
{
    private const double LabelWidth = 96;
    private readonly StackPanel rows = new() { Spacing = 3 };
    private readonly ScrollViewer viewport = new();
    private readonly ScrollBar horizontal = new() { Orientation = Orientation.Horizontal, Height = 16, Background = Brush.Parse("#343B4B"), AllowAutoHide = false };
    private readonly ScrollBar vertical = new() { Orientation = Orientation.Vertical, Width = 16, Background = Brush.Parse("#343B4B"), AllowAutoHide = false };
    private readonly List<Border> playheadMarkers = new();
    private int? playheadTick;
    private double tickWidth = 56;
    private const double RowHeight = 42;
    private const double RowPitch = 45;
    private readonly record struct ClipItem(int Id, FrameExposure Exposure);
    private ClipItem[] clips = Array.Empty<ClipItem>();
    private int frameCount;
    private ProjectFile? project;
    private int contentRevision = -1;
    private int selected = -1;
    private int selectedExposure;
    private bool backgroundSelected;
    private double frameRate = 12;
    public Action<int>? SelectFrame { get; set; }
    /// <summary>Called with the tick under the pointer while the ruler is pressed or dragged: moves the playhead.</summary>
    public Action<int>? Scrub { get; set; }
    private (int Tick, bool Selected)[] keyTicks = Array.Empty<(int, bool)>();
    private bool scrubbing;
    private IReadOnlyList<KeyLane> lanes = Array.Empty<KeyLane>();
    private const double LaneHeight = 22;

    /// <summary>Called when a key diamond in a part's lane is clicked: select that part and move the playhead to the key.</summary>
    public Action<Guid, int>? KeyLaneClicked { get; set; }

    private static bool SameLanes(IReadOnlyList<KeyLane> a, IReadOnlyList<KeyLane> b) =>
        a.Count == b.Count && a.Zip(b).All(pair => pair.First.Id == pair.Second.Id && pair.First.Name == pair.Second.Name && pair.First.Selected == pair.Second.Selected && pair.First.Ticks.SequenceEqual(pair.Second.Ticks) && (pair.First.Labels ?? Array.Empty<string>()).SequenceEqual(pair.Second.Labels ?? Array.Empty<string>()));

    /// <summary>One row per animated part under the ruler, with a diamond at each of its keys.</summary>
    private DrawingCanvas? laneSource;

    private void ShowDrawingMenu(Control anchor, KeyLane lane, Func<string, string> header, Action<string> pick)
    {
        var menu = new ContextMenu();
        foreach (var drawing in laneSource?.LaneDrawings(lane.Id) ?? Array.Empty<string>())
        {
            var captured = drawing;
            var item = new MenuItem { Header = header(drawing) };
            item.Click += (_, _) => pick(captured);
            menu.Items.Add(item);
        }
        menu.Open(anchor);
    }

    private Control MakeLane(KeyLane lane, double trackWidth)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = LaneHeight };
        var label = new TextBlock { Text = lane.Name, FontSize = 13, Margin = new Thickness(18, 2, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brush.Parse(lane.Selected ? "#FFC65C" : "#9FA8BC") };
        row.Children.Add(label);
        var track = new Canvas { Width = trackWidth, Height = LaneHeight, Background = Brush.Parse(lane.Selected ? "#2A2733" : "#1B1E25") };
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        var isFaceLane = lane.Labels != null;
        if (isFaceLane)
        {
            ToolTip.SetTip(label, "Double-click the row to add a key. Drag a key to move it. Right-click a key to change or delete it.");
            track.PointerPressed += (_, e) =>
            {
                if (e.ClickCount < 2 || !e.GetCurrentPoint(track).Properties.IsLeftButtonPressed) return;
                var tick = (int)Math.Floor(e.GetPosition(track).X / tickWidth);
                if (tick < 0) return;
                ShowDrawingMenu(track, lane, drawing => $"Show {drawing} at tick {tick}", drawing => laneSource?.LaneSetKey(lane.Id, tick, drawing));
                e.Handled = true;
            };
        }
        for (var i = 0; i < lane.Ticks.Length; i++)
        {
            var tick = lane.Ticks[i];
            var keyLabel = lane.Labels != null && i < lane.Labels.Length ? lane.Labels[i] : null;
            if (!string.IsNullOrEmpty(keyLabel))
            {
                var text = new TextBlock { Text = keyLabel, FontSize = 11, Foreground = Brush.Parse(lane.Selected ? "#FFC65C" : "#8C7C58"), IsHitTestVisible = false };
                Canvas.SetLeft(text, tick * tickWidth + tickWidth / 2 + 8);
                Canvas.SetTop(text, 4);
                track.Children.Add(text);
            }
            var diamond = new Border
            {
                Width = 10, Height = 10, Background = Brush.Parse(lane.Selected ? "#FFC65C" : "#8C7C58"), BorderBrush = Brush.Parse("#1B1E25"), BorderThickness = new Thickness(1),
                RenderTransform = new RotateTransform(45), Cursor = new Cursor(StandardCursorType.Hand)
            };
            ToolTip.SetTip(diamond, string.IsNullOrEmpty(keyLabel) ? $"{lane.Name}: key at tick {tick}" : $"{lane.Name}: {keyLabel} from tick {tick}");
            Canvas.SetLeft(diamond, tick * tickWidth + tickWidth / 2 - 5);
            Canvas.SetTop(diamond, 6);
            var captured = tick;
            if (!isFaceLane)
                diamond.PointerPressed += (_, e) => { if (e.GetCurrentPoint(diamond).Properties.IsLeftButtonPressed) { KeyLaneClicked?.Invoke(lane.Id, captured); e.Handled = true; } };
            else
            {
                // Click selects and jumps to the key; dragging it sideways moves it; right-click changes or deletes it.
                double pressX = 0;
                var dragging = false;
                var pressed = false;
                diamond.PointerPressed += (_, e) =>
                {
                    var point = e.GetCurrentPoint(track);
                    if (point.Properties.IsRightButtonPressed)
                    {
                        var menu = new ContextMenu();
                        var change = new MenuItem { Header = "Change drawing" };
                        foreach (var drawing in laneSource?.LaneDrawings(lane.Id) ?? Array.Empty<string>())
                        {
                            var name = drawing;
                            var option = new MenuItem { Header = name };
                            option.Click += (_, _) => laneSource?.LaneSetKey(lane.Id, captured, name);
                            change.Items.Add(option);
                        }
                        var delete = new MenuItem { Header = "Delete key" };
                        delete.Click += (_, _) => laneSource?.LaneDeleteKey(lane.Id, captured);
                        menu.Items.Add(change);
                        menu.Items.Add(delete);
                        menu.Open(diamond);
                        e.Handled = true;
                        return;
                    }
                    if (!point.Properties.IsLeftButtonPressed) return;
                    pressed = true; dragging = false; pressX = point.Position.X;
                    e.Pointer.Capture(diamond);
                    e.Handled = true;
                };
                diamond.PointerMoved += (_, e) =>
                {
                    if (!pressed) return;
                    var dx = e.GetPosition(track).X - pressX;
                    if (!dragging && Math.Abs(dx) < 4) return;
                    dragging = true;
                    Canvas.SetLeft(diamond, captured * tickWidth + tickWidth / 2 - 5 + Math.Round(dx / tickWidth) * tickWidth);
                };
                diamond.PointerReleased += (_, e) =>
                {
                    if (!pressed) return;
                    pressed = false;
                    e.Pointer.Capture(null);
                    if (!dragging) { KeyLaneClicked?.Invoke(lane.Id, captured); return; }
                    var target = captured + (int)Math.Round((e.GetPosition(track).X - pressX) / tickWidth);
                    if (target != captured && target >= 0) laneSource?.LaneMoveKey(lane.Id, captured, target);
                    else Canvas.SetLeft(diamond, captured * tickWidth + tickWidth / 2 - 5);
                };
            }
            track.Children.Add(diamond);
        }
        AddPlayhead(track, LaneHeight);
        return row;
    }

    private void ScrubAt(PointerEventArgs e) => Scrub?.Invoke((int)Math.Floor(Math.Max(0, e.GetPosition(rows).X - LabelWidth) / tickWidth));

    /// <summary>The ticks to mark with diamonds on the ruler (the selected object's keyframes).</summary>
    public void SetKeyTicks(IReadOnlyList<(int Tick, bool Selected)> ticks)
    {
        if (keyTicks.AsSpan().SequenceEqual(ticks.ToArray())) return;
        keyTicks = ticks.ToArray();
        contentRevision = -1;
    }
    public Action<int, int>? ChangeDuration { get; set; }
    public Action<int, int>? ShiftBoundary { get; set; }
    public Action<int, int>? ReorderFrame { get; set; }
    public Action<int, int>? MoveStart { get; set; }
    public Action<int>? SelectExposure { get; set; }
    public Action<int, int>? CopyExposure { get; set; }
    public Action? SelectBackground { get; set; }
    public Func<int, bool>? RowExtendsToEnd { get; set; }
    public Action<int, bool>? SetRowExtendsToEnd { get; set; }

    public TimelineView()
    {
        MinHeight = 100;
        Focusable = true;
        Background = Brush.Parse("#101216");
        RowDefinitions = new RowDefinitions("*,16");
        ColumnDefinitions = new ColumnDefinitions("*,16");
        viewport.Content = rows;
        viewport.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        viewport.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        Children.Add(viewport);
        Grid.SetRow(horizontal, 1);
        Children.Add(horizontal);
        Grid.SetColumn(vertical, 1);
        Children.Add(vertical);
        var corner = new Border { Background = Brush.Parse("#343B4B") };
        Grid.SetRow(corner, 1);
        Grid.SetColumn(corner, 1);
        Children.Add(corner);
        viewport.ScrollChanged += (_, _) => SyncBars();
        PointerMoved += (_, e) => { if (scrubbing) ScrubAt(e); };
        PointerReleased += (_, e) => { if (scrubbing) { scrubbing = false; e.Pointer.Capture(null); } };
        PointerCaptureLost += (_, _) => scrubbing = false;
        viewport.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ExtentProperty || e.Property == ScrollViewer.ViewportProperty)
                SyncBars();
        };
        horizontal.ValueChanged += (_, _) => { if (Math.Abs(viewport.Offset.X - horizontal.Value) > 0.1) viewport.Offset = new Vector(horizontal.Value, viewport.Offset.Y); };
        vertical.ValueChanged += (_, _) => { if (Math.Abs(viewport.Offset.Y - vertical.Value) > 0.1) viewport.Offset = new Vector(viewport.Offset.X, vertical.Value); };
        AddHandler(PointerWheelChangedEvent, ZoomWheel, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void SyncBars()
    {
        horizontal.Maximum = Math.Max(0, viewport.Extent.Width - viewport.Viewport.Width);
        horizontal.ViewportSize = Math.Max(0, viewport.Viewport.Width);
        horizontal.Value = Math.Clamp(viewport.Offset.X, 0, horizontal.Maximum);
        vertical.Maximum = Math.Max(0, viewport.Extent.Height - viewport.Viewport.Height);
        vertical.ViewportSize = Math.Max(0, viewport.Viewport.Height);
        vertical.Value = Math.Clamp(viewport.Offset.Y, 0, vertical.Maximum);
    }

    public void SetPlayheadTick(int? tick)
    {
        playheadTick = tick;
        foreach (var marker in playheadMarkers)
        {
            marker.Opacity = tick.HasValue ? 1 : 0;
            if (tick.HasValue) Canvas.SetLeft(marker, tick.Value * tickWidth);
        }
        if (tick.HasValue)
        {
            var x = LabelWidth + tick.Value * tickWidth;
            if (x < viewport.Offset.X || x > viewport.Offset.X + viewport.Viewport.Width - 24)
                viewport.Offset = new Vector(Math.Max(0, x - viewport.Viewport.Width / 3), viewport.Offset.Y);
        }
    }

    private void AddPlayhead(Canvas track, double height)
    {
        var marker = new Border { Width = 2, Height = height, Background = Brush.Parse("#FF776C"), IsHitTestVisible = false, Opacity = playheadTick.HasValue ? 1 : 0 };
        if (playheadTick.HasValue) Canvas.SetLeft(marker, playheadTick.Value * tickWidth);
        track.Children.Add(marker);
        playheadMarkers.Add(marker);
    }

    private void ZoomWheel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Delta.Y == 0)
            return;
        e.Handled = true;
        var mouseX = e.GetPosition(viewport).X;
        var anchor = (viewport.Offset.X + mouseX - LabelWidth) / tickWidth;
        var next = Math.Clamp(tickWidth * Math.Pow(1.15, e.Delta.Y), 16, 160);
        if (Math.Abs(next - tickWidth) < 0.01) return;
        tickWidth = next;
        BuildRows();
        Dispatcher.UIThread.Post(() => viewport.Offset = new Vector(Math.Max(0, LabelWidth + anchor * tickWidth - mouseX), viewport.Offset.Y));
    }

    /// <summary>Forces the next <see cref="Update"/> to rebuild every row.</summary>
    public void Invalidate() => contentRevision = -1;

    public void Update(DrawingCanvas source, double fps)
    {
        // ExportProject completes an active stroke; refresh thumbnails only after pointer release.
        if (source.HasActiveStroke) return;
        laneSource = source;
        SetKeyTicks(source.KeyMarkers);
        var nowLanes = source.KeyLanes;
        if (!SameLanes(lanes, nowLanes)) { lanes = nowLanes; contentRevision = -1; }
        if (!source.IsPlaying && source.CurrentTick != playheadTick) SetPlayheadTick(source.CurrentTick);
        if (frameRate == fps && contentRevision == source.TimelineRevision && backgroundSelected == source.EditBackground) return;
        var selectionChanged = source.SelectedExposure != selectedExposure || source.SelectedFrame != selected || backgroundSelected != source.EditBackground;
        backgroundSelected = source.EditBackground;
        selected = source.SelectedFrame;
        selectedExposure = source.SelectedExposure;
        frameRate = fps;
        frameCount = source.FrameCount;
        clips = Enumerable.Range(0, source.ExposureCount).Select(id => new ClipItem(id, source.ExposureAt(id))).OrderBy(item => item.Exposure.Frame).ToArray();
        contentRevision = source.TimelineRevision;
        project = source.ExportProject(fps);
        BuildRows();
        if (selectionChanged)
            Dispatcher.UIThread.Post(ScrollSelectionIntoView);
    }

    /// <summary>Scrolls the viewport minimally so the selected row (and clip, unless the background row is selected) is visible.</summary>
    private void ScrollSelectionIntoView()
    {
        if (selected < 0 || selected >= frameCount || viewport.Viewport.Height < 1) return;
        var top = (backgroundSelected ? 26 : 74 + selected * RowPitch) + lanes.Count * (LaneHeight + 3);
        var y = viewport.Offset.Y;
        if (top < y) y = top;
        else if (top + RowHeight > y + viewport.Viewport.Height) y = top + RowHeight - viewport.Viewport.Height;
        if (backgroundSelected) { viewport.Offset = new Vector(viewport.Offset.X, Math.Max(0, y)); return; }
        var selectedClip = clips.FirstOrDefault(item => item.Id == selectedExposure).Exposure;
        var left = LabelWidth + selectedClip.Start * tickWidth;
        var x = viewport.Offset.X;
        if (left < x) x = left;
        else if (left + tickWidth > x + viewport.Viewport.Width) x = left + tickWidth - viewport.Viewport.Width;
        viewport.Offset = new Vector(Math.Max(0, x), Math.Max(0, y));
    }

    private void BuildRows()
    {
        rows.Children.Clear();
        playheadMarkers.Clear();
        var totalTicks = PlaybackTiming.TotalTicks(clips.Select(item => item.Exposure).ToArray());
        var trackWidth = (totalTicks + 40) * tickWidth;
        rows.Children.Add(MakeRuler(trackWidth, totalTicks));
        foreach (var lane in lanes) rows.Children.Add(MakeLane(lane, trackWidth));
        rows.Children.Add(MakeBackgroundRow(trackWidth, totalTicks));
        for (var i = 0; i < frameCount; i++)
            rows.Children.Add(MakeFrameRow(i, trackWidth));
        Dispatcher.UIThread.Post(SyncBars);
    }

    private Control MakeRuler(double trackWidth, int totalTicks)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 26 };
        row.Children.Add(new TextBlock { Text = "TICKS", Margin = new Thickness(8, 7, 0, 0), FontSize = 14, Foreground = Brush.Parse("#9FA8BC") });
        var ruler = new Canvas { Width = trackWidth, Height = 26, Background = Brush.Parse("#252A35") };
        Grid.SetColumn(ruler, 1);
        row.Children.Add(ruler);
        var labelStep = tickWidth < 28 ? 10 : 5;
        for (var tick = 0; tick <= Math.Min(totalTicks + 40, 10000); tick += labelStep)
        {
            var marker = new Border { Width = 1, Height = 8, Background = Brush.Parse("#8B93A5") };
            Canvas.SetLeft(marker, tick * tickWidth);
            Canvas.SetTop(marker, 18);
            ruler.Children.Add(marker);
            var label = new TextBlock { Text = tick.ToString(), FontSize = 14, Foreground = Brush.Parse("#B9C0CE") };
            Canvas.SetLeft(label, tick * tickWidth + 3);
            Canvas.SetTop(label, 2);
            ruler.Children.Add(label);
        }
        foreach (var (key, isSelected) in keyTicks)
        {
            var diamond = new Border { Width = 9, Height = 9, Background = Brush.Parse(isSelected ? "#FFC65C" : "#8C7C58"), BorderBrush = Brush.Parse("#1B1E25"), BorderThickness = new Thickness(1), RenderTransform = new RotateTransform(45), IsHitTestVisible = false };
            Canvas.SetLeft(diamond, key * tickWidth + tickWidth / 2 - 4.5);
            Canvas.SetTop(diamond, 15);
            ruler.Children.Add(diamond);
        }
        // Press or drag along the ruler to move the playhead to that tick.
        ruler.Cursor = new Cursor(StandardCursorType.Hand);
        ToolTip.SetTip(ruler, "Click or drag to move the playhead");
        ruler.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(ruler).Properties.IsLeftButtonPressed) return;
            // The view itself holds the pointer: the rows are rebuilt as the playhead crosses frames, which would drop a capture held by the ruler.
            scrubbing = true;
            e.Pointer.Capture(this);
            ScrubAt(e);
            e.Handled = true;
        };
        AddPlayhead(ruler, 26);
        return row;
    }

    private enum DragMode { None, Move, TrimStart, TrimEnd }

    private Control MakeBackgroundRow(double trackWidth, int totalTicks)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = RowHeight, Background = Brush.Parse(backgroundSelected ? "#36315F" : "#252C39") };
        row.PointerPressed += (_, e) => { if (e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) { SelectBackground?.Invoke(); e.Handled = true; } };
        row.Children.Add(new TextBlock { Text = "BACKGROUND", Margin = new Thickness(8, 13, 0, 0), FontSize = 14, Foreground = Brushes.White, IsHitTestVisible = false });
        var track = new Canvas { Width = trackWidth, Height = 40, Background = Brush.Parse("#1B1E25") };
        track.Children.Add(new TickGrid { Width = trackWidth, Height = 40, TickWidth = tickWidth, IsHitTestVisible = false });
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        var bar = new Border { Width = totalTicks * tickWidth, Height = 36, Background = Brush.Parse("#36655F"), CornerRadius = new CornerRadius(3) };
        Canvas.SetTop(bar, 2);
        track.Children.Add(bar);
        var title = new TextBlock { Text = "Visible on every frame", FontSize = 14, Foreground = Brushes.White, IsHitTestVisible = false };
        Canvas.SetLeft(title, 12);
        Canvas.SetTop(title, 12);
        track.Children.Add(title);
        AddPlayhead(track, 40);
        return row;
    }

    private Control MakeFrameRow(int frameIndex, double trackWidth)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = RowHeight };
        var track = new Canvas { Width = trackWidth, Height = 40, Background = Brush.Parse("#1B1E25") };
        track.Children.Add(new TickGrid { Width = trackWidth, Height = 40, TickWidth = tickWidth, IsHitTestVisible = false });
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        var rowHandle = new Border { Background = Brush.Parse(frameIndex == selected ? "#36315F" : "#252C39"), Cursor = new Cursor(StandardCursorType.SizeNorthSouth) };
        ToolTip.SetTip(track, "Select a clip, then Ctrl+click empty space on this row to repeat it here");
        ToolTip.SetTip(rowHandle, "Drag to reorder this frame row");
        row.Children.Add(rowHandle);
        row.Children.Add(new TextBlock { Text = $"F {frameIndex + 1:000}", Margin = new Thickness(8, 13, 0, 0), FontSize = 14, IsHitTestVisible = false, Foreground = Brush.Parse(frameIndex == selected ? "#D1CAFF" : "#9FA8BC") });
        row.Children.Add(MakeKeepVisibleBox(frameIndex));
        AttachCopyExposure(track, frameIndex);
        AttachRowDrag(row, rowHandle, frameIndex);
        foreach (var item in clips.Where(item => item.Exposure.Frame == frameIndex))
            AddClip(row, track, item);
        AddPlayhead(track, 40);
        return row;
    }

    /// <summary>The "∞" checkbox that keeps the row's last block visible to the end of the timeline.</summary>
    private CheckBox MakeKeepVisibleBox(int frameIndex)
    {
        var keepVisible = new CheckBox { Content = "∞", IsChecked = RowExtendsToEnd?.Invoke(frameIndex) == true, Margin = new Thickness(54, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, FontSize = 16 };
        ToolTip.SetTip(keepVisible, "Keep this row's last block visible until the end as the timeline grows");
        keepVisible.IsCheckedChanged += (_, _) => SetRowExtendsToEnd?.Invoke(frameIndex, keepVisible.IsChecked == true);
        return keepVisible;
    }

    /// <summary>Ctrl+click on empty track space repeats the selected clip (if it belongs to this row) at that tick.</summary>
    private void AttachCopyExposure(Canvas track, int frameIndex)
    {
        track.PointerPressed += (_, e) =>
        {
            if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || !e.GetCurrentPoint(track).Properties.IsLeftButtonPressed) return;
            var source = clips.FirstOrDefault(item => item.Id == selectedExposure);
            if (source.Exposure == null || source.Exposure.Frame != frameIndex) return;
            var tick = Math.Clamp((int)Math.Round(e.GetPosition(track).X / tickWidth), 0, 1000000);
            CopyExposure?.Invoke(selectedExposure, tick);
            e.Handled = true;
        };
    }

    private static void ResetRowDragVisuals(Grid row)
    {
        row.RenderTransform = null;
        row.ZIndex = 0;
        row.Opacity = 1;
    }

    /// <summary>Dragging the row handle vertically reorders the frame row; a click without movement just selects it.</summary>
    private void AttachRowDrag(Grid row, Border rowHandle, int frameIndex)
    {
        Point rowPress = default;
        var rowDragging = false;
        var targetRow = frameIndex;
        rowHandle.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(rowHandle).Properties.IsLeftButtonPressed) return;
            rowPress = e.GetPosition(this);
            targetRow = frameIndex;
            rowDragging = true;
            e.Pointer.Capture(rowHandle);
            e.Handled = true;
        };
        rowHandle.PointerMoved += (_, e) =>
        {
            if (!rowDragging) return;
            var delta = e.GetPosition(this).Y - rowPress.Y;
            targetRow = Math.Clamp(frameIndex + (int)Math.Round(delta / RowPitch), 0, frameCount - 1);
            row.RenderTransform = new TranslateTransform(0, delta);
            row.ZIndex = 10;
            row.Opacity = 0.8;
            e.Handled = true;
        };
        rowHandle.PointerReleased += (_, e) =>
        {
            if (!rowDragging) return;
            rowDragging = false;
            e.Pointer.Capture(null);
            ResetRowDragVisuals(row);
            if (targetRow == frameIndex) SelectFrame?.Invoke(frameIndex);
            else ReorderFrame?.Invoke(frameIndex, targetRow);
            e.Handled = true;
        };
        rowHandle.PointerCaptureLost += (_, _) =>
        {
            rowDragging = false;
            ResetRowDragVisuals(row);
        };
    }

    private static string DurationText(int duration) => duration == 1 ? "1 tick" : $"{duration} ticks";

    /// <summary>The visual pieces of a clip that the drag logic needs to update while previewing.</summary>
    private sealed record ClipVisuals(Canvas Clip, Border Outline, TextBlock DurationLabel, Border RightGrip);

    private void AddClip(Grid row, Canvas track, ClipItem item)
    {
        var visuals = BuildClipVisuals(item);
        track.Children.Add(visuals.Clip);
        new ClipDrag(this, row, track, item, visuals).Attach();
    }

    /// <summary>Builds the clip block: thumbnail, duration label, selection outline and the two trim grips.</summary>
    private ClipVisuals BuildClipVisuals(ClipItem item)
    {
        var frameIndex = item.Exposure.Frame;
        var start = item.Exposure.Start;
        var duration = item.Exposure.Duration;
        var width = duration * tickWidth;
        var isSelected = item.Id == selectedExposure;
        var clip = new Canvas { Width = width, Height = 36, Background = Brush.Parse(isSelected ? "#6554D9" : "#3E607F"), ClipToBounds = true };
        ToolTip.SetTip(clip, $"Frame {frameIndex + 1} · tick {start} · {duration} tick(s){(RowExtendsToEnd?.Invoke(frameIndex) == true ? " · row extends to end" : "")}. Drag the middle to move; drag either bright edge to trim.");
        var thumbnail = new FrameThumbnail(project!, frameIndex, SettingsService.Current.ShowBackgroundInTimelinePreviews) { Width = 34, Height = 30, IsHitTestVisible = false };
        Canvas.SetLeft(thumbnail, 12);
        Canvas.SetTop(thumbnail, 3);
        clip.Children.Add(thumbnail);
        var durationLabel = new TextBlock { Text = DurationText(duration), FontSize = 14, Foreground = Brushes.White, IsHitTestVisible = false };
        Canvas.SetLeft(durationLabel, 52);
        Canvas.SetTop(durationLabel, 11);
        clip.Children.Add(durationLabel);
        var outline = new Border { Width = width, Height = 36, BorderThickness = new Thickness(2), BorderBrush = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = isSelected ? 1 : 0 };
        clip.Children.Add(outline);
        clip.Children.Add(new Border { Width = 10, Height = 36, Background = Brush.Parse("#D9E3F5"), IsHitTestVisible = false });
        var rightGrip = new Border { Width = 10, Height = 36, Background = Brush.Parse("#D9E3F5"), IsHitTestVisible = false };
        Canvas.SetLeft(rightGrip, width - 10);
        clip.Children.Add(rightGrip);
        Canvas.SetLeft(clip, start * tickWidth);
        Canvas.SetTop(clip, 2);
        return new ClipVisuals(clip, outline, durationLabel, rightGrip);
    }

    /// <summary>Pointer handling for one clip: move, trim either edge, or drag vertically to reorder its row.</summary>
    private sealed class ClipDrag
    {
        private readonly TimelineView owner;
        private readonly Grid row;
        private readonly ClipVisuals visuals;
        private readonly Border guide;
        private readonly TextBlock guideLabel;
        private readonly int id;
        private readonly int frameIndex;
        private readonly int start;
        private readonly int duration;
        private readonly double left;
        private readonly double width;
        private readonly bool isSelected;
        private DragMode mode = DragMode.None;
        private Point pressedAt;
        private int newStart;
        private int newDuration;
        private int newRow;

        private Canvas Clip => visuals.Clip;

        public ClipDrag(TimelineView owner, Grid row, Canvas track, ClipItem item, ClipVisuals visuals)
        {
            this.owner = owner;
            this.row = row;
            this.visuals = visuals;
            id = item.Id;
            frameIndex = item.Exposure.Frame;
            start = item.Exposure.Start;
            duration = item.Exposure.Duration;
            left = start * owner.tickWidth;
            width = duration * owner.tickWidth;
            isSelected = id == owner.selectedExposure;
            newStart = start;
            newDuration = duration;
            newRow = frameIndex;
            guide = new Border { Width = 2, Height = 40, Background = Brush.Parse("#F4D46A"), Opacity = 0, IsHitTestVisible = false };
            track.Children.Add(guide);
            guideLabel = new TextBlock { FontSize = 14, Foreground = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = 0 };
            track.Children.Add(guideLabel);
        }

        public void Attach()
        {
            Clip.PointerPressed += OnPressed;
            Clip.PointerMoved += OnMoved;
            Clip.PointerReleased += OnReleased;
            Clip.PointerCaptureLost += (_, _) =>
            {
                if (mode == DragMode.None) return;
                mode = DragMode.None;
                ResetPreview();
            };
        }

        private void ShowGuide(int tick)
        {
            Canvas.SetLeft(guide, tick * owner.tickWidth);
            Canvas.SetLeft(guideLabel, tick * owner.tickWidth + 3);
            guideLabel.Text = tick.ToString();
            guide.Opacity = 1;
            guideLabel.Opacity = 1;
        }

        private void HideGuide()
        {
            guide.Opacity = 0;
            guideLabel.Opacity = 0;
        }

        /// <summary>Moves/resizes the clip visuals to show where the drag would land.</summary>
        private void Preview(double x, double visualWidth)
        {
            Canvas.SetLeft(Clip, x);
            Clip.Width = visualWidth;
            visuals.Outline.Width = visualWidth;
            Canvas.SetLeft(visuals.RightGrip, visualWidth - 10);
            visuals.DurationLabel.Text = DurationText(newDuration);
            visuals.Outline.Opacity = 1;
        }

        private void ResetPreview()
        {
            ResetRowDragVisuals(row);
            Clip.ZIndex = 0;
            HideGuide();
            Preview(left, width);
            visuals.Outline.Opacity = isSelected ? 1 : 0;
        }

        private void OnPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(Clip).Properties.IsLeftButtonPressed) return;
            owner.Focus();
            pressedAt = e.GetPosition(owner);
            newStart = start;
            newDuration = duration;
            newRow = frameIndex;
            var localX = e.GetPosition(Clip).X;
            mode = localX <= 12 ? DragMode.TrimStart : localX >= Clip.Width - 12 ? DragMode.TrimEnd : DragMode.Move;
            Clip.ZIndex = 20;
            e.Pointer.Capture(Clip);
            e.Handled = true;
        }

        private void OnMoved(object? sender, PointerEventArgs e)
        {
            if (mode == DragMode.None)
            {
                var x = e.GetPosition(Clip).X;
                Clip.Cursor = new Cursor(x <= 12 || x >= Clip.Width - 12 ? StandardCursorType.SizeWestEast : StandardCursorType.Hand);
                return;
            }
            var delta = e.GetPosition(owner) - pressedAt;
            var tickDelta = (int)Math.Round(delta.X / owner.tickWidth);
            switch (mode)
            {
                case DragMode.TrimStart: DragTrimStart(tickDelta); break;
                case DragMode.TrimEnd: DragTrimEnd(tickDelta); break;
                case DragMode.Move: DragMove(delta, tickDelta); break;
            }
            e.Handled = true;
        }

        private void DragTrimStart(int tickDelta)
        {
            var min = Math.Max(-start, duration - 1001000);
            var max = Math.Min(1000000 - start, duration - 1);
            var shift = Math.Clamp(tickDelta, min, max);
            newStart = start + shift;
            newDuration = duration - shift;
            Preview(newStart * owner.tickWidth, newDuration * owner.tickWidth);
            ShowGuide(newStart);
        }

        private void DragTrimEnd(int tickDelta)
        {
            newDuration = Math.Clamp(duration + tickDelta, 1, 1001000);
            Preview(left, newDuration * owner.tickWidth);
            ShowGuide(start + newDuration);
        }

        /// <summary>Mostly-horizontal drags move the clip in time; mostly-vertical drags lift the whole row to reorder it.</summary>
        private void DragMove(Vector delta, int tickDelta)
        {
            newStart = Math.Clamp(start + tickDelta, 0, 1000000);
            newRow = Math.Clamp(frameIndex + (int)Math.Round(delta.Y / RowPitch), 0, owner.frameCount - 1);
            if (Math.Abs(delta.X) >= Math.Abs(delta.Y))
            {
                Preview(newStart * owner.tickWidth, width);
                row.RenderTransform = null;
                ShowGuide(newStart);
            }
            else
            {
                Preview(left, width);
                row.RenderTransform = new TranslateTransform(0, delta.Y);
                HideGuide();
            }
            row.ZIndex = 10;
            row.Opacity = 0.8;
        }

        private void OnReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (mode == DragMode.None) return;
            var completed = mode;
            mode = DragMode.None;
            e.Pointer.Capture(null);
            ResetPreview();
            var horizontal = Math.Abs(e.GetPosition(owner).X - pressedAt.X) >= Math.Abs(e.GetPosition(owner).Y - pressedAt.Y);
            if (completed == DragMode.TrimStart && newStart != start) owner.ShiftBoundary?.Invoke(id, newStart - start);
            else if (completed == DragMode.TrimEnd && newDuration != duration) owner.ChangeDuration?.Invoke(id, newDuration);
            else if (completed == DragMode.Move && newStart != start && horizontal) owner.MoveStart?.Invoke(id, newStart);
            else if (newRow != frameIndex) owner.ReorderFrame?.Invoke(frameIndex, newRow);
            else owner.SelectExposure?.Invoke(id);
            e.Handled = true;
        }
    }

    private sealed class FrameThumbnail(ProjectFile project, int frameIndex, bool showBackground) : Control
    {
        private readonly Dictionary<Guid, Avalonia.Media.Imaging.Bitmap> images = new();

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            foreach (var image in images.Values) image.Dispose();
            images.Clear();
            base.OnDetachedFromVisualTree(e);
        }

        private readonly LayerRasters rasters = new();

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            context.FillRectangle(Brushes.White, Bounds);
            var number = 0;
            foreach (var layer in ProjectLayers.Of(project))
            {
                number++;
                if (!layer.Visible || (layer.Shared && !showBackground)) continue;
                if (LayerRasters.Needed(layer, new[] { frameIndex }))
                {
                    var width = (int)Math.Clamp(Math.Ceiling(Bounds.Width * 2), 32, 640);
                    var picture = rasters.Get(number.ToString(), 0, width, width * 9 / 16, () => layer, new[] { frameIndex }, false);
                    using (context.PushRenderOptions(new RenderOptions { BitmapBlendingMode = BlendMapping.ToAvalonia(layer.BlendMode) }))
                        context.DrawImage(picture, new Rect(picture.Size), new Rect(Bounds.Size));
                    continue;
                }
                var content = ProjectLayers.ContentAt(layer, frameIndex);
                using (EraseMasks.FadeGroup(context, layer.Opacity, new Rect(Bounds.Size))) DrawLayer(context, content.Strokes, content.Styles, content.Objects);
            }
        }

        private void DrawItemsAt(DrawingContext context, List<CanvasObject> items, int strokeCount, int position)
        {
            foreach (var item in items.Where(item => ObjectKinds.StackPosition(item, strokeCount) == position)) DrawItem(context, item);
        }

        /// <summary>Draws one object scaled from the 1280x720 project space into the thumbnail.</summary>
        private void DrawItem(DrawingContext context, CanvasObject item)
        {
            if (item.Hidden) return;
            var rect = new Rect(item.X * Bounds.Width / 1280, item.Y * Bounds.Height / 720,
                item.Width * Bounds.Width / 1280, item.Height * Bounds.Height / 720);
            using var transform = context.PushTransform(Matrix.CreateTranslation(-rect.Center.X, -rect.Center.Y) *
                Matrix.CreateRotation(item.Rotation * Math.PI / 180) * Matrix.CreateTranslation(rect.Center.X, rect.Center.Y));
            if (item.Kind is ObjectKinds.Image or ObjectKinds.Fill && item.PngBase64 != null) DrawImageItem(context, item, rect);
            else if (item.Kind == "Text") DrawTextItem(context, item, rect);
            else if (item.Kind == "Gradient") context.FillRectangle(GradientBrushes.For(item), rect);
            else if (item.Kind == ObjectKinds.Shape && item.Nodes != null && item.SourceWidth > 0 && item.SourceHeight > 0)
            {
                var kx = rect.Width / item.SourceWidth;
                var ky = rect.Height / item.SourceHeight;
                var points = BezierShapes.Flatten(item.Nodes, item.PathClosed);
                var geometry = new StreamGeometry();
                using (var path = geometry.Open())
                {
                    path.BeginFigure(new Point(rect.X + points[0].X * kx, rect.Y + points[0].Y * ky), item.FillColor != null);
                    foreach (var p in points.Skip(1)) path.LineTo(new Point(rect.X + p.X * kx, rect.Y + p.Y * ky));
                    path.EndFigure(item.PathClosed);
                }
                var pen = item.StrokeColor != null ? new Pen(Brush.Parse(item.StrokeColor), Math.Max(0.6, item.StrokeWidth * Math.Sqrt(kx * ky)), lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Round) : null;
                context.DrawGeometry(item.FillColor != null ? Brush.Parse(item.FillColor) : null, pen, geometry);
                if (item.Layers != null)
                    foreach (var layer in item.Layers)
                    {
                        var layerPoints = BezierShapes.Flatten(layer.Nodes, layer.Closed);
                        if (layerPoints.Count < 2) continue;
                        var layerGeometry = new StreamGeometry();
                        using (var path = layerGeometry.Open())
                        {
                            path.BeginFigure(new Point(rect.X + layerPoints[0].X * kx, rect.Y + layerPoints[0].Y * ky), layer.Fill != null);
                            foreach (var p in layerPoints.Skip(1)) path.LineTo(new Point(rect.X + p.X * kx, rect.Y + p.Y * ky));
                            path.EndFigure(layer.Closed);
                        }
                        var layerPen = layer.Stroke != null ? new Pen(Brush.Parse(layer.Stroke), Math.Max(0.6, layer.StrokeWidth * Math.Sqrt(kx * ky)), lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Round) : null;
                        using (context.PushOpacity(layer.Opacity))
                            context.DrawGeometry(layer.Fill != null ? Brush.Parse(layer.Fill) : null, layerPen, layerGeometry);
                    }
            }
            else if (item.Kind == ObjectKinds.Drawing && item.Strokes != null && item.Styles != null && item.SourceWidth > 0 && item.SourceHeight > 0)
            {
                var kx = rect.Width / item.SourceWidth;
                var ky = rect.Height / item.SourceHeight;
                for (var i = 0; i < item.Strokes.Length; i++)
                {
                    var stroke = item.Strokes[i];
                    var color = Color.Parse(item.Styles[i].Color);
                    var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * item.Styles[i].Opacity), color.R, color.G, color.B));
                    var pen = new Pen(brush, Math.Max(1, item.Styles[i].Width * Math.Sqrt(kx * ky)), lineCap: PenLineCap.Round);
                    Point At(InkPoint p) => new(rect.X + p.X * kx, rect.Y + p.Y * ky);
                    if (stroke.Length == 1) context.DrawEllipse(brush, null, At(stroke[0]), 1, 1);
                    for (var j = 1; j < stroke.Length; j++) context.DrawLine(pen, At(stroke[j - 1]), At(stroke[j]));
                }
            }
        }

        /// <summary>Draws an embedded PNG, decoding it once and caching it by object id.</summary>
        private void DrawImageItem(DrawingContext context, CanvasObject item, Rect rect)
        {
            if (!images.TryGetValue(item.Id, out var image))
            {
                using var stream = new MemoryStream(Convert.FromBase64String(item.PngBase64!));
                image = new Avalonia.Media.Imaging.Bitmap(stream);
                images[item.Id] = image;
            }
            context.DrawImage(image, rect);
        }

        private void DrawTextItem(DrawingContext context, CanvasObject item, Rect rect)
        {
            var typeface = new Typeface(new FontFamily(item.FontFamily));
            var size = Math.Max(5, item.FontSize * Bounds.Height / 720);
            var brush = Brush.Parse(item.Color);
            if (!item.Vertical)
            {
                var text = new FormattedText(item.Text ?? "", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, brush);
                context.DrawText(text, rect.TopLeft);
                return;
            }
            var scale = Bounds.Height / 720;
            foreach (var (glyph, centre, top) in TextLayout.VerticalGlyphs(item.Text, item.X + item.Width, item.Y, item.FontSize))
            {
                var letter = new FormattedText(glyph, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, brush);
                context.DrawText(letter, new Point(centre * scale - letter.Width / 2, top * scale));
            }
        }

        /// <summary>Draws strokes as simple round-capped line segments (no brush engine, for speed).</summary>
        private void DrawLayer(DrawingContext context, InkPoint[][] strokes, InkStyle[] styles, IEnumerable<CanvasObject>? items)
        {
            var all = (items ?? Array.Empty<CanvasObject>()).ToList();
            var objects = all.Where(item => !ObjectKinds.IsMark(item.Kind)).ToList();
            var positions = ObjectStacking.Positions(objects, strokes.Length);
            DrawItemsAt(context, objects, strokes.Length, 0);
            EraseMasks.DrawLayer(context, all, strokes.Length, new Rect(Bounds.Size), 160, (start, end) =>
                ObjectStacking.DrawRange(positions, start, end, (from, to) => DrawStrokes(context, strokes, styles, from, to), at => DrawItemsAt(context, objects, strokes.Length, at)));
        }

        private void DrawStrokes(DrawingContext context, InkPoint[][] strokes, InkStyle[] styles, int start, int end)
        {
            for (var strokeIndex = start; strokeIndex < end; strokeIndex++)
            {
                var stroke = strokes[strokeIndex];
                var style = styles[strokeIndex];
                var color = Color.Parse(style.Color);
                var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * style.Opacity), color.R, color.G, color.B));
                var pen = new Pen(brush, Math.Max(1, style.Width * Bounds.Width / 1280), lineCap: PenLineCap.Round);
                if (stroke.Length == 1) context.DrawEllipse(brush, null, ToThumbnail(stroke[0]), 1, 1);
                for (var i = 1; i < stroke.Length; i++) context.DrawLine(pen, ToThumbnail(stroke[i - 1]), ToThumbnail(stroke[i]));
            }
        }

        private Point ToThumbnail(InkPoint p) => new(p.X * Bounds.Width / 1280, p.Y * Bounds.Height / 720);
    }
    private sealed class TickGrid : Control
    {
        public double TickWidth { get; set; }
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var fine = new Pen(Brush.Parse("#2D323F"), 1);
            var major = new Pen(Brush.Parse("#454C5D"), 1);
            for (var tick = 0; tick <= Math.Min(Bounds.Width / TickWidth, 10000); tick++)
            {
                var x = tick * TickWidth;
                context.DrawLine(tick % 5 == 0 ? major : fine, new Point(x, 0), new Point(x, Bounds.Height));
            }
        }
    }
}
