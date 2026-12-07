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
    private int[] durations = Array.Empty<int>();
    private int selected = -1;
    private double frameRate = 12;
    public Action<int>? SelectFrame { get; set; }
    public Action<int, int>? ChangeDuration { get; set; }
    public Action<int, int>? ShiftBoundary { get; set; }
    public Action<int, int>? ReorderFrame { get; set; }
    public Action? SelectBackground { get; set; }

    public TimelineView()
    {
        Height = 210;
        Background = Brush.Parse("#101216");
        HorizontalScrollBarVisibility = ScrollBarVisibility.Visible;
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
        Content = rows;
    }

    public void Update(int[] frameDurations, int selectedFrame, double fps)
    {
        if (selectedFrame == selected && frameRate == fps && durations.SequenceEqual(frameDurations)) return;
        selected = selectedFrame;
        frameRate = fps;
        durations = frameDurations;
        rows.Children.Clear();
        var totalTicks = Math.Max(1, durations.Sum());
        var trackWidth = totalTicks * TickWidth;
        rows.Children.Add(MakeRow("BACKGROUND", trackWidth, 0, trackWidth, false, -1));
        var start = 0;
        for (var i = 0; i < durations.Length; i++)
        {
            rows.Children.Add(MakeRow($"FRAME {i + 1:000}", trackWidth, start * TickWidth, durations[i] * TickWidth, i == selected, i));
            start += durations[i];
        }
    }

    private Control MakeRow(string label, double trackWidth, double left, double width, bool selectedRow, int index)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions($"{LabelWidth},Auto"), Height = 34 };
        var track = new Canvas { Width = trackWidth, Height = 32, Background = Brush.Parse("#1B1E25") };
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

        var verticalPixels = 0.0;
        void DragRow(double y) { verticalPixels += y; row.Opacity = 0.7; }
        void FinishRow()
        {
            row.Opacity = 1;
            var target = Math.Clamp(index + (int)Math.Round(verticalPixels / 37), 0, durations.Length - 1);
            if (target == index) SelectFrame?.Invoke(index);
            else ReorderFrame?.Invoke(index, target);
            verticalPixels = 0;
        }
        rowHandle.DragDelta += (_, e) => DragRow(e.Vector.Y);
        block.DragDelta += (_, e) => DragRow(e.Vector.Y);
        rowHandle.DragCompleted += (_, _) => FinishRow();
        block.DragCompleted += (_, _) => FinishRow();
        rowHandle.Tapped += (_, _) => SelectFrame?.Invoke(index);
        block.Tapped += (_, _) => SelectFrame?.Invoke(index);

        var right = MakeEdge(left + width - 9);
        var rightPixels = 0.0;
        var rightTicks = durations[index];
        right.DragDelta += (_, e) =>
        {
            rightPixels += e.Vector.X;
            rightTicks = Math.Clamp(durations[index] + (int)Math.Round(rightPixels / TickWidth), 1, 1000);
            block.Width = rightTicks * TickWidth;
            caption.Text = $"{rightTicks} ticks";
            Canvas.SetLeft(right, left + block.Width - 9);
        };
        right.DragCompleted += (_, _) => { if (rightTicks != durations[index]) ChangeDuration?.Invoke(index, rightTicks); };

        if (index > 0)
        {
            var leftEdge = MakeEdge(left);
            var leftPixels = 0.0;
            var shift = 0;
            leftEdge.DragDelta += (_, e) =>
            {
                leftPixels += e.Vector.X;
                var min = Math.Max(1 - durations[index - 1], durations[index] - 1000);
                var max = Math.Min(1000 - durations[index - 1], durations[index] - 1);
                shift = Math.Clamp((int)Math.Round(leftPixels / TickWidth), min, max);
                var previewLeft = left + shift * TickWidth;
                Canvas.SetLeft(block, previewLeft);
                block.Width = (durations[index] - shift) * TickWidth;
                caption.Text = $"{durations[index] - shift} ticks";
                Canvas.SetLeft(caption, previewLeft + 11);
                Canvas.SetLeft(leftEdge, previewLeft);
            };
            leftEdge.DragCompleted += (_, _) => { if (shift != 0) ShiftBoundary?.Invoke(index, shift); };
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
}
