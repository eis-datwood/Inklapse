using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Inklapse.Desktop;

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
    private int[] starts = Array.Empty<int>();
    private int[] durations = Array.Empty<int>();
    private ProjectFile? project;
    private int contentRevision = -1;
    private int selected = -1;
    private double frameRate = 12;
    public Action<int>? SelectFrame { get; set; }
    public Action<int, int>? ChangeDuration { get; set; }
    public Action<int, int>? ShiftBoundary { get; set; }
    public Action<int, int>? ReorderFrame { get; set; }
    public Action<int, int>? MoveStart { get; set; }
    public Action? SelectBackground { get; set; }

    public TimelineView()
    {
        MinHeight = 100;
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

    public void Update(int[] frameStarts, int[] frameDurations, int selectedFrame, double fps, DrawingCanvas source)
    {
        // ExportProject completes an active stroke; refresh thumbnails only after pointer release.
        if (source.HasActiveStroke) return;
        if (selectedFrame == selected && frameRate == fps && durations.SequenceEqual(frameDurations) && starts.SequenceEqual(frameStarts) && contentRevision == source.TimelineRevision) return;
        var selectionChanged = selectedFrame != selected;
        selected = selectedFrame;
        frameRate = fps;
        durations = frameDurations;
        starts = frameStarts;
        contentRevision = source.TimelineRevision;
        project = source.ExportProject(fps);
        BuildRows();
        if (selectionChanged)
            Dispatcher.UIThread.Post(() =>
            {
                if (selectedFrame < 0 || selectedFrame >= starts.Length || viewport.Viewport.Height < 1) return;
                var top = 66 + selectedFrame * 37;
                var y = viewport.Offset.Y;
                if (top < y) y = top;
                else if (top + 34 > y + viewport.Viewport.Height) y = top + 34 - viewport.Viewport.Height;
                var left = LabelWidth + starts[selectedFrame] * tickWidth;
                var x = viewport.Offset.X;
                if (left < x) x = left;
                else if (left + tickWidth > x + viewport.Viewport.Width) x = left + tickWidth - viewport.Viewport.Width;
                viewport.Offset = new Vector(Math.Max(0, x), Math.Max(0, y));
            });
    }

    private void BuildRows()
    {
        rows.Children.Clear();
        playheadMarkers.Clear();
        var totalTicks = PlaybackTiming.TotalTicks(starts, durations);
        var trackWidth = (totalTicks + 40) * tickWidth;
        rows.Children.Add(MakeRuler(trackWidth, totalTicks));
        rows.Children.Add(MakeRow("BACKGROUND", trackWidth, 0, totalTicks * tickWidth, false, -1));
        for (var i = 0; i < durations.Length; i++)
            rows.Children.Add(MakeRow($"FRAME {i + 1:000}", trackWidth, starts[i] * tickWidth, durations[i] * tickWidth, i == selected, i));
        Dispatcher.UIThread.Post(SyncBars);
    }

    private Control MakeRuler(double trackWidth, int totalTicks)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 26 };
        row.Children.Add(new TextBlock { Text = "TICKS", Margin = new Thickness(8, 7, 0, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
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
            var label = new TextBlock { Text = tick.ToString(), FontSize = 10, Foreground = Brush.Parse("#B9C0CE") };
            Canvas.SetLeft(label, tick * tickWidth + 3);
            Canvas.SetTop(label, 2);
            ruler.Children.Add(label);
        }
        AddPlayhead(ruler, 26);
        return row;
    }

    private enum DragMode { None, Move, TrimStart, TrimEnd, Reorder }

    private Control MakeRow(string label, double trackWidth, double left, double width, bool selectedRow, int index)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 34 };
        var track = new Canvas { Width = trackWidth, Height = 32, Background = Brush.Parse("#1B1E25") };
        track.Children.Add(new TickGrid { Width = trackWidth, Height = 32, TickWidth = tickWidth, IsHitTestVisible = false });
        Grid.SetColumn(track, 1);
        row.Children.Add(track);

        if (index < 0)
        {
            row.Children.Add(new TextBlock { Text = "BACKGROUND", Margin = new Thickness(8, 9, 0, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
            var bar = new Border { Width = width, Height = 28, Background = Brush.Parse("#36655F"), CornerRadius = new CornerRadius(3) };
            bar.PointerPressed += (_, e) => { if (e.GetCurrentPoint(bar).Properties.IsLeftButtonPressed) SelectBackground?.Invoke(); };
            Canvas.SetLeft(bar, 0);
            Canvas.SetTop(bar, 2);
            track.Children.Add(bar);
            var title = new TextBlock { Text = "Visible on every frame", FontSize = 11, Foreground = Brushes.White, IsHitTestVisible = false };
            Canvas.SetLeft(title, 12);
            Canvas.SetTop(title, 8);
            track.Children.Add(title);
            AddPlayhead(track, 32);
            return row;
        }

        var rowHandle = new Border { Background = Brush.Parse(selectedRow ? "#36315F" : "#252C39"), Cursor = new Cursor(StandardCursorType.SizeNorthSouth) };
        ToolTip.SetTip(rowHandle, "Drag to reorder this frame");
        row.Children.Add(rowHandle);
        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(8, 9, 0, 0), FontSize = 10, IsHitTestVisible = false, Foreground = Brush.Parse(selectedRow ? "#D1CAFF" : "#9FA8BC") });

        var clip = new Canvas { Width = width, Height = 28, Background = Brush.Parse(selectedRow ? "#6554D9" : "#3E607F"), ClipToBounds = true };
        ToolTip.SetTip(clip, $"Frame {index + 1} · starts at tick {starts[index]} · holds {durations[index]} tick(s). Drag the middle to move; drag either bright edge to trim.");
        var thumbnail = new FrameThumbnail(project!, index) { Width = 34, Height = 22, IsHitTestVisible = false };
        Canvas.SetLeft(thumbnail, 12);
        Canvas.SetTop(thumbnail, 3);
        clip.Children.Add(thumbnail);
        var durationLabel = new TextBlock { Text = $"{durations[index]} ticks", FontSize = 11, Foreground = Brushes.White, IsHitTestVisible = false };
        Canvas.SetLeft(durationLabel, 52);
        Canvas.SetTop(durationLabel, 7);
        clip.Children.Add(durationLabel);
        var outline = new Border { Width = width, Height = 28, BorderThickness = new Thickness(2), BorderBrush = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = selectedRow ? 1 : 0 };
        clip.Children.Add(outline);
        var leftGrip = new Border { Width = 10, Height = 28, Background = Brush.Parse("#D9E3F5"), IsHitTestVisible = false };
        clip.Children.Add(leftGrip);
        var rightGrip = new Border { Width = 10, Height = 28, Background = Brush.Parse("#D9E3F5"), IsHitTestVisible = false };
        Canvas.SetLeft(rightGrip, width - 10);
        clip.Children.Add(rightGrip);
        Canvas.SetLeft(clip, left);
        Canvas.SetTop(clip, 2);
        track.Children.Add(clip);

        var guide = new Border { Width = 2, Height = 32, Background = Brush.Parse("#F4D46A"), Opacity = 0, IsHitTestVisible = false };
        track.Children.Add(guide);
        var guideLabel = new TextBlock { FontSize = 10, Foreground = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = 0 };
        track.Children.Add(guideLabel);
        DragMode mode = DragMode.None;
        Point pressedAt = default;
        int newStart = starts[index];
        int newDuration = durations[index];
        int newRow = index;

        void ShowGuide(int tick)
        {
            Canvas.SetLeft(guide, tick * tickWidth);
            Canvas.SetLeft(guideLabel, tick * tickWidth + 3);
            guideLabel.Text = tick.ToString();
            guide.Opacity = 1;
            guideLabel.Opacity = 1;
        }
        void Preview(double x, double visualWidth)
        {
            Canvas.SetLeft(clip, x);
            clip.Width = visualWidth;
            outline.Width = visualWidth;
            Canvas.SetLeft(rightGrip, visualWidth - 10);
            durationLabel.Text = newDuration == 1 ? "1 tick" : $"{newDuration} ticks";
            outline.Opacity = 1;
        }
        void ResetPreview()
        {
            row.RenderTransform = null;
            row.ZIndex = 0;
            row.Opacity = 1;
            guide.Opacity = 0;
            guideLabel.Opacity = 0;
            Preview(left, width);
            outline.Opacity = selectedRow ? 1 : 0;
        }
        void Press(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint((Control)sender!).Properties.IsLeftButtonPressed) return;
            pressedAt = e.GetPosition(this);
            newStart = starts[index];
            newDuration = durations[index];
            newRow = index;
            if (ReferenceEquals(sender, rowHandle)) mode = DragMode.Reorder;
            else
            {
                var localX = e.GetPosition(clip).X;
                mode = localX <= 12 ? DragMode.TrimStart : localX >= clip.Width - 12 ? DragMode.TrimEnd : DragMode.Move;
            }
            e.Pointer.Capture((Control)sender!);
            e.Handled = true;
        }
        void Move(object? sender, PointerEventArgs e)
        {
            if (mode == DragMode.None)
            {
                if (ReferenceEquals(sender, clip))
                {
                    var x = e.GetPosition(clip).X;
                    clip.Cursor = new Cursor(x <= 12 || x >= clip.Width - 12 ? StandardCursorType.SizeWestEast : StandardCursorType.Hand);
                }
                return;
            }
            var delta = e.GetPosition(this) - pressedAt;
            var tickDelta = (int)Math.Round(delta.X / tickWidth);
            switch (mode)
            {
                case DragMode.TrimStart:
                    var min = Math.Max(-starts[index], durations[index] - 1000);
                    var max = Math.Min(1000000 - starts[index], durations[index] - 1);
                    var shift = Math.Clamp(tickDelta, min, max);
                    newStart = starts[index] + shift;
                    newDuration = durations[index] - shift;
                    Preview(newStart * tickWidth, newDuration * tickWidth);
                    ShowGuide(newStart);
                    break;
                case DragMode.TrimEnd:
                    newDuration = Math.Clamp(durations[index] + tickDelta, 1, 1000);
                    Preview(left, newDuration * tickWidth);
                    ShowGuide(starts[index] + newDuration);
                    break;
                case DragMode.Move:
                    newStart = Math.Clamp(starts[index] + tickDelta, 0, 1000000);
                    newRow = Math.Clamp(index + (int)Math.Round(delta.Y / 37), 0, durations.Length - 1);
                    if (Math.Abs(delta.X) >= Math.Abs(delta.Y))
                    {
                        Preview(newStart * tickWidth, width);
                        row.RenderTransform = null;
                        ShowGuide(newStart);
                    }
                    else
                    {
                        Preview(left, width);
                        row.RenderTransform = new TranslateTransform(0, delta.Y);
                        guide.Opacity = 0;
                        guideLabel.Opacity = 0;
                    }
                    row.ZIndex = 10;
                    row.Opacity = 0.8;
                    break;
                case DragMode.Reorder:
                    newRow = Math.Clamp(index + (int)Math.Round(delta.Y / 37), 0, durations.Length - 1);
                    row.RenderTransform = new TranslateTransform(0, delta.Y);
                    row.ZIndex = 10;
                    row.Opacity = 0.8;
                    break;
            }
            e.Handled = true;
        }
        void Release(object? sender, PointerReleasedEventArgs e)
        {
            if (mode == DragMode.None) return;
            var completed = mode;
            mode = DragMode.None;
            e.Pointer.Capture(null);
            ResetPreview();
            if (completed == DragMode.TrimStart && newStart != starts[index]) ShiftBoundary?.Invoke(index, newStart - starts[index]);
            else if (completed == DragMode.TrimEnd && newDuration != durations[index]) ChangeDuration?.Invoke(index, newDuration);
            else if (completed == DragMode.Move && newStart != starts[index] && Math.Abs(e.GetPosition(this).X - pressedAt.X) >= Math.Abs(e.GetPosition(this).Y - pressedAt.Y)) MoveStart?.Invoke(index, newStart);
            else if (newRow != index) ReorderFrame?.Invoke(index, newRow);
            else SelectFrame?.Invoke(index);
            e.Handled = true;
        }
        void CaptureLost(object? sender, PointerCaptureLostEventArgs e)
        {
            if (mode == DragMode.None) return;
            mode = DragMode.None;
            ResetPreview();
        }
        foreach (Control target in new Control[] { clip, rowHandle })
        {
            target.PointerPressed += Press;
            target.PointerMoved += Move;
            target.PointerReleased += Release;
            target.PointerCaptureLost += CaptureLost;
        }
        AddPlayhead(track, 32);
        return row;
    }

    private sealed class FrameThumbnail(ProjectFile project, int frameIndex) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            context.FillRectangle(Brushes.White, Bounds);
            Draw(project.Background ?? Array.Empty<InkPoint[]>(), project.BackgroundStyles ?? Array.Empty<InkStyle>());
            Draw(project.Frames[frameIndex], project.StrokeStyles![frameIndex]);

            void Draw(InkPoint[][] strokes, InkStyle[] styles)
            {
                for (var strokeIndex = 0; strokeIndex < strokes.Length; strokeIndex++)
                {
                    var stroke = strokes[strokeIndex];
                    var style = styles[strokeIndex];
                    var color = Color.Parse(style.Color);
                    var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * style.Opacity), color.R, color.G, color.B));
                    var pen = new Pen(brush, Math.Max(1, style.Width * Bounds.Width / 1280), lineCap: PenLineCap.Round);
                    Point At(InkPoint p) => new(p.X * Bounds.Width / 1280, p.Y * Bounds.Height / 720);
                    if (stroke.Length == 1) context.DrawEllipse(brush, null, At(stroke[0]), 1, 1);
                    for (var i = 1; i < stroke.Length; i++) context.DrawLine(pen, At(stroke[i - 1]), At(stroke[i]));
                }
            }
        }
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
