using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop;

public sealed class TimelineView : ScrollViewer
{
    private const double TickWidth = 24;
    private const double LabelWidth = 96;
    private readonly StackPanel rows = new() { Spacing = 3 };
    private int[] starts = Array.Empty<int>();
    private int[] durations = Array.Empty<int>();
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
        Height = 210;
        Background = Brush.Parse("#101216");
        HorizontalScrollBarVisibility = ScrollBarVisibility.Visible;
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
        AllowAutoHide = false;
        Content = rows;
    }

    public void Update(int[] frameStarts, int[] frameDurations, int selectedFrame, double fps)
    {
        if (selectedFrame == selected && frameRate == fps && durations.SequenceEqual(frameDurations) && starts.SequenceEqual(frameStarts)) return;
        selected = selectedFrame;
        frameRate = fps;
        durations = frameDurations;
        starts = frameStarts;
        rows.Children.Clear();
        var totalTicks = PlaybackTiming.TotalTicks(starts, durations);
        var trackWidth = (totalTicks + 20) * TickWidth;
        rows.Children.Add(MakeRuler(trackWidth, totalTicks));
        rows.Children.Add(MakeRow("BACKGROUND", trackWidth, 0, totalTicks * TickWidth, false, -1));
        for (var i = 0; i < durations.Length; i++)
            rows.Children.Add(MakeRow($"FRAME {i + 1:000}", trackWidth, starts[i] * TickWidth, durations[i] * TickWidth, i == selected, i));
    }

    private Control MakeRuler(double trackWidth, int totalTicks)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 26 };
        row.Children.Add(new TextBlock { Text = "TICKS", Margin = new Thickness(8, 7, 0, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        var ruler = new Canvas { Width = trackWidth, Height = 26, Background = Brush.Parse("#252A35") };
        Grid.SetColumn(ruler, 1);
        row.Children.Add(ruler);
        for (var tick = 0; tick <= Math.Min(totalTicks + 20, 10000); tick += 5)
        {
            var marker = new Border { Width = 1, Height = 8, Background = Brush.Parse("#8B93A5") };
            Canvas.SetLeft(marker, tick * TickWidth);
            Canvas.SetTop(marker, 18);
            ruler.Children.Add(marker);
            var label = new TextBlock { Text = tick.ToString(), FontSize = 10, Foreground = Brush.Parse("#B9C0CE") };
            Canvas.SetLeft(label, tick * TickWidth + 3);
            Canvas.SetTop(label, 2);
            ruler.Children.Add(label);
        }
        return row;
    }

    private Control MakeRow(string label, double trackWidth, double left, double width, bool selectedRow, int index)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 34 };
        var track = new Canvas { Width = trackWidth, Height = 32, Background = Brush.Parse("#1B1E25") };
        track.Children.Add(new TickGrid { Width = trackWidth, Height = 32, IsHitTestVisible = false });
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        if (index < 0)
        {
            row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(8, 9, 0, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
            var background = new Button { Content = "Visible throughout", Width = width, Height = 28, Background = Brush.Parse("#36655F"), CornerRadius = new CornerRadius(4) };
            background.Click += (_, _) => SelectBackground?.Invoke();
            Canvas.SetLeft(background, 0);
            Canvas.SetTop(background, 2);
            track.Children.Add(background);
            return row;
        }

        var rowHandle = new Thumb { Background = Brush.Parse(selectedRow ? "#36315F" : "#252C39") };
        ToolTip.SetTip(rowHandle, "Drag vertically to reorder this frame");
        row.Children.Add(rowHandle);
        row.Children.Add(new TextBlock { Text = label, Margin = new Thickness(8, 9, 0, 0), FontSize = 10, IsHitTestVisible = false, Foreground = Brush.Parse(selectedRow ? "#D1CAFF" : "#9FA8BC") });

        var block = new Thumb { Width = width, Height = 28, Background = Brush.Parse(selectedRow ? "#6258DC" : "#36435C") };
        ToolTip.SetTip(block, $"Starts at {left / TickWidth / frameRate:0.##}s · holds {durations[index] / frameRate:0.##}s. Drag vertically to reorder.");
        var caption = new TextBlock { Text = $"{durations[index]} ticks", FontSize = 11, Foreground = Brushes.White, IsHitTestVisible = false };
        Canvas.SetLeft(block, left);
        Canvas.SetTop(block, 2);
        Canvas.SetLeft(caption, left + 11);
        Canvas.SetTop(caption, 8);
        track.Children.Add(block);
        track.Children.Add(caption);
        var snapGuide = new Border { Width = 2, Height = 32, Background = Brush.Parse("#F4D46A"), Opacity = 0, IsHitTestVisible = false };
        track.Children.Add(snapGuide);
        var snapLabel = new TextBlock { FontSize = 10, Foreground = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = 0 };
        Canvas.SetTop(snapLabel, 0);
        track.Children.Add(snapLabel);
        var selection = new Border { Width = width, Height = 28, BorderThickness = new Thickness(2), BorderBrush = Brush.Parse("#F4D46A"), IsHitTestVisible = false, Opacity = selectedRow ? 1 : 0 };
        Canvas.SetLeft(selection, left);
        Canvas.SetTop(selection, 2);
        track.Children.Add(selection);

        var verticalPixels = 0.0;
        var horizontalPixels = 0.0;
        Thumb? leftEdge = null;
        Thumb? rightEdge = null;
        void DragRow(double x, double y, bool blockDrag)
        {
            verticalPixels += y;
            if (blockDrag) horizontalPixels += x;
            row.Opacity = 0.8;
            selection.Opacity = 1;
            row.RenderTransform = new TranslateTransform(0, verticalPixels);
            row.ZIndex = 10;
            if (blockDrag && Math.Abs(horizontalPixels) >= Math.Abs(verticalPixels))
            {
                var tick = Math.Clamp(starts[index] + (int)Math.Round(horizontalPixels / TickWidth), 0, 1000000);
                var snapped = tick * TickWidth;
                Canvas.SetLeft(block, snapped);
                Canvas.SetLeft(caption, snapped + 11);
                Canvas.SetLeft(selection, snapped);
                if (leftEdge != null) Canvas.SetLeft(leftEdge, snapped);
                if (rightEdge != null) Canvas.SetLeft(rightEdge, snapped + width - 9);
                Canvas.SetLeft(snapGuide, snapped);
                snapGuide.Opacity = 1;
                snapLabel.Text = $"{tick}";
                Canvas.SetLeft(snapLabel, snapped + 3);
                snapLabel.Opacity = 1;
            }
        }
        void FinishRow(bool blockDrag)
        {
            row.Opacity = 1;
            row.RenderTransform = null;
            row.ZIndex = 0;
            snapGuide.Opacity = 0;
            snapLabel.Opacity = 0;
            var targetTick = Math.Clamp(starts[index] + (int)Math.Round(horizontalPixels / TickWidth), 0, 1000000);
            var targetRow = Math.Clamp(index + (int)Math.Round(verticalPixels / 37), 0, durations.Length - 1);
            if (blockDrag && Math.Abs(horizontalPixels) >= Math.Abs(verticalPixels) && targetTick != starts[index]) MoveStart?.Invoke(index, targetTick);
            else if (targetRow != index) ReorderFrame?.Invoke(index, targetRow);
            else SelectFrame?.Invoke(index);
            horizontalPixels = 0;
            verticalPixels = 0;
        }
        rowHandle.DragDelta += (_, e) => DragRow(0, e.Vector.Y, false);
        block.DragDelta += (_, e) => DragRow(e.Vector.X, e.Vector.Y, true);
        rowHandle.DragCompleted += (_, _) => FinishRow(false);
        block.DragCompleted += (_, _) => FinishRow(true);
        rowHandle.Tapped += (_, _) => SelectFrame?.Invoke(index);
        block.Tapped += (_, _) => SelectFrame?.Invoke(index);

        rightEdge = MakeEdge(left + width - 9);
        var rightPixels = 0.0;
        var rightTicks = durations[index];
        rightEdge.DragDelta += (_, e) =>
        {
            rightPixels += e.Vector.X;
            rightTicks = Math.Clamp(durations[index] + (int)Math.Round(rightPixels / TickWidth), 1, 1000);
            block.Width = rightTicks * TickWidth;
            selection.Width = block.Width;
            caption.Text = $"{rightTicks} ticks";
            Canvas.SetLeft(rightEdge, left + block.Width - 9);
            Canvas.SetLeft(snapGuide, left + block.Width);
            snapGuide.Opacity = 1;
            snapLabel.Text = $"{starts[index] + rightTicks}";
            Canvas.SetLeft(snapLabel, left + block.Width + 3);
            snapLabel.Opacity = 1;
        };
        rightEdge.DragCompleted += (_, _) => { snapGuide.Opacity = 0; snapLabel.Opacity = 0; if (rightTicks != durations[index]) ChangeDuration?.Invoke(index, rightTicks); };

        {
            leftEdge = MakeEdge(left);
            var leftPixels = 0.0;
            var shift = 0;
            leftEdge.DragDelta += (_, e) =>
            {
                leftPixels += e.Vector.X;
                var min = Math.Max(-starts[index], durations[index] - 1000);
                var max = Math.Min(1000000 - starts[index], durations[index] - 1);
                shift = Math.Clamp((int)Math.Round(leftPixels / TickWidth), min, max);
                var previewLeft = left + shift * TickWidth;
                Canvas.SetLeft(block, previewLeft);
                block.Width = (durations[index] - shift) * TickWidth;
                selection.Width = block.Width;
                Canvas.SetLeft(selection, previewLeft);
                caption.Text = $"{durations[index] - shift} ticks";
                Canvas.SetLeft(caption, previewLeft + 11);
                Canvas.SetLeft(leftEdge, previewLeft);
                Canvas.SetLeft(snapGuide, previewLeft);
                snapGuide.Opacity = 1;
                snapLabel.Text = $"{starts[index] + shift}";
                Canvas.SetLeft(snapLabel, previewLeft + 3);
                snapLabel.Opacity = 1;
            };
            leftEdge.DragCompleted += (_, _) => { snapGuide.Opacity = 0; snapLabel.Opacity = 0; if (shift != 0) ShiftBoundary?.Invoke(index, shift); };
        }
        return row;

        Thumb MakeEdge(double position)
        {
            var edge = new Thumb { Width = 9, Height = 24, Background = Brush.Parse("#CDC9F8"), Cursor = new Cursor(StandardCursorType.SizeWestEast) };
            ToolTip.SetTip(edge, "Drag to a frame tick to adjust the hold");
            Canvas.SetLeft(edge, position);
            Canvas.SetTop(edge, 4);
            track.Children.Add(edge);
            return edge;
        }
    }

    private sealed class TickGrid : Control
    {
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
