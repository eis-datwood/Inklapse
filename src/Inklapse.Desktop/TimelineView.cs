using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    public Action? SelectBackground { get; set; }

    public TimelineView()
    {
        Height = 210;
        Background = Brush.Parse("#101216");
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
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
        row.Children.Add(new TextBlock
        {
            Text = label, Margin = new Thickness(8, 9, 0, 0), FontSize = 10,
            Foreground = Brush.Parse(selectedRow ? "#D1CAFF" : "#9FA8BC")
        });
        var track = new Canvas { Width = trackWidth, Height = 32, Background = Brush.Parse("#1B1E25") };
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        var block = new Button
        {
            Content = index < 0 ? "Visible throughout" : $"{durations[index]} ticks",
            Width = Math.Max(TickWidth, width), Height = 28, Padding = new Thickness(8, 2),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Brush.Parse(index < 0 ? "#36655F" : selectedRow ? "#6258DC" : "#36435C"),
            CornerRadius = new CornerRadius(4)
        };
        if (index >= 0)
            ToolTip.SetTip(block, $"Starts at {left / TickWidth / frameRate:0.##}s · holds {durations[index] / frameRate:0.##}s. Drag the right handle to resize.");
        block.Click += (_, _) =>
        {
            if (index < 0) SelectBackground?.Invoke();
            else SelectFrame?.Invoke(index);
        };
        Canvas.SetLeft(block, left);
        Canvas.SetTop(block, 2);
        track.Children.Add(block);
        if (index >= 0)
        {
            var handle = new Thumb
            {
                Width = 9, Height = 24, Background = Brush.Parse("#CDC9F8"),
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.SizeWestEast)
            };
            Canvas.SetLeft(handle, left + width - 9);
            Canvas.SetTop(handle, 4);
            track.Children.Add(handle);
            var original = durations[index];
            var proposed = original;
            var dragPixels = 0.0;
            handle.DragDelta += (_, e) =>
            {
                dragPixels += e.Vector.X;
                proposed = Math.Clamp(original + (int)Math.Round(dragPixels / TickWidth), 1, 1000);
                var previewWidth = proposed * TickWidth;
                block.Width = previewWidth;
                block.Content = $"{proposed} ticks";
                Canvas.SetLeft(handle, left + previewWidth - 9);
            };
            handle.DragCompleted += (_, _) => ChangeDuration?.Invoke(index, proposed);
        }
        return row;
    }
}
