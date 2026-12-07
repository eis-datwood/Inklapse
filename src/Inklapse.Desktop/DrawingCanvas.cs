using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop;

public enum DrawingTool { Pencil, Line, Rectangle, Ellipse }

/// <summary>A fixed-size drawing surface fitted to the available viewport.</summary>
public sealed class DrawingCanvas : Control
{
    private const double DocumentWidth = 1280;
    private const double DocumentHeight = 720;
    private const double PencilWidth = 3;
    private sealed record Snapshot(List<List<List<Point>>> Frames, List<List<InkStyle>> Styles, List<int> Durations, List<int> Starts, int Selected, List<List<Point>> Background, List<InkStyle> BackgroundStyles);
    private List<List<List<Point>>> frames = new() { new() };
    private List<List<InkStyle>> styles = new() { new() };
    private List<int> durations = new() { 1 };
    private List<int> starts = new() { 0 };
    private List<List<Point>> background = new();
    private List<InkStyle> backgroundStyles = new();
    public bool EditBackground { get; set; }
    private List<List<Point>> strokes { get => EditBackground ? background : frames[SelectedFrame]; set { if (EditBackground) background = value; else frames[SelectedFrame] = value; } }
    private List<InkStyle> currentStyles { get => EditBackground ? backgroundStyles : styles[SelectedFrame]; set { if (EditBackground) backgroundStyles = value; else styles[SelectedFrame] = value; } }
    public int SelectedFrame { get; private set; }
    public int FrameCount => frames.Count;
    public int SelectedFrameDuration => durations[SelectedFrame];
    public int[] FrameDurations => durations.ToArray();
    public int[] FrameStarts => starts.ToArray();
    public int TimelineRevision { get; private set; }
    public int PlaybackFrameIndex { get; set; } = 0;
    public int PlaybackTick { get; set; }
    public bool OnionSkin { get; set; } = true;
    public bool IsPlaying { get; set; }
    public InkStyle CurrentStyle { get; set; } = new("#161923", 3);
    public DrawingTool Tool { get; set; } = DrawingTool.Pencil;
    private Point shapeStart;
    private Snapshot Capture() => new(frames.Select(f => new List<List<Point>>(f)).ToList(), styles.Select(s => new List<InkStyle>(s)).ToList(), new List<int>(durations), new List<int>(starts), SelectedFrame, new List<List<Point>>(background), new List<InkStyle>(backgroundStyles));
    private EditHistory<Snapshot> history = new(new(new() { new() }, new() { new() }, new() { 1 }, new() { 0 }, 0, new(), new()));

    private List<Point>? activeStroke;
    private IPointer? activePointer;

    public event Action? DrawingChanged;
    public bool CanUndo => activeStroke != null || history.CanUndo;
    public bool CanRedo => activeStroke == null && history.CanRedo;
    public string[] HistoryLabels => history.Labels;
    public int HistoryPosition => history.Position;
    public bool HasDrawing => strokes.Count > 0;
    public int StrokeCount => strokes.Count;

    public DrawingCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    private double Scale => Math.Max(0.0001, Math.Min(Bounds.Width / DocumentWidth, Bounds.Height / DocumentHeight));
    private Rect Page => new(
        (Bounds.Width - DocumentWidth * Scale) / 2,
        (Bounds.Height - DocumentHeight * Scale) / 2,
        DocumentWidth * Scale, DocumentHeight * Scale);

    private Point DocumentPoint(Point position) => new(
        Math.Clamp((position.X - Page.X) / Scale, 0, DocumentWidth),
        Math.Clamp((position.Y - Page.Y) / Scale, 0, DocumentHeight));

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, Bounds.WithX(0).WithY(0));
        var page = Page;
        context.FillRectangle(Brushes.White, page);
        using (context.PushClip(page))
        {
            DrawStrokes(context, background, backgroundStyles, page);
            if (OnionSkin && !IsPlaying)
            {
                if (SelectedFrame > 0)
                    DrawStrokes(context, frames[SelectedFrame - 1], styles[SelectedFrame - 1], page, new SolidColorBrush(Color.FromArgb(70, 220, 50, 70)));
                if (SelectedFrame + 1 < frames.Count)
                    DrawStrokes(context, frames[SelectedFrame + 1], styles[SelectedFrame + 1], page, new SolidColorBrush(Color.FromArgb(70, 40, 110, 230)));
            }
            if (IsPlaying)
            {
                foreach (var frame in PlaybackTiming.ActiveFramesAt(PlaybackTick, starts, durations))
                    DrawStrokes(context, frames[frame], styles[frame], page);
            }
            else DrawStrokes(context, frames[SelectedFrame], styles[SelectedFrame], page);
        }
    }

    private void DrawStrokes(DrawingContext context, List<List<Point>> content, List<InkStyle> strokeStyles, Rect page, IBrush? overrideBrush = null)
    {
            for (var strokeIndex = 0; strokeIndex < content.Count; strokeIndex++)
            {
                var stroke = content[strokeIndex];
                var style = strokeStyles[strokeIndex];
                var color = Color.Parse(style.Color);
                var brush = overrideBrush ?? new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * style.Opacity), color.R, color.G, color.B));
                var pen = new Pen(brush, style.Width * Scale, lineCap: PenLineCap.Round);
                Point View(Point p) => new(page.X + p.X * Scale, page.Y + p.Y * Scale);
                if (stroke.Count == 1)
                    context.DrawEllipse(brush, null, View(stroke[0]), style.Width * Scale / 2, style.Width * Scale / 2);
                for (var i = 1; i < stroke.Count; i++)
                    context.DrawLine(pen, View(stroke[i - 1]), View(stroke[i]));
            }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var position = e.GetPosition(this);
        if (IsPlaying || activePointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !Page.Contains(position))
            return;
        Focus();

        shapeStart = DocumentPoint(position);
        activeStroke = new List<Point> { shapeStart };
        strokes.Add(activeStroke);
        currentStyles.Add(CurrentStyle);
        activePointer = e.Pointer;
        e.Pointer.Capture(this);
        Changed();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (activeStroke == null || e.Pointer != activePointer)
            return;
        var point = DocumentPoint(e.GetPosition(this));
        if (Tool == DrawingTool.Pencil)
        {
            if (activeStroke[^1] != point) activeStroke.Add(point);
        }
        else ReplaceShape(activeStroke, shapeStart, point);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer != activePointer || e.InitialPressMouseButton != MouseButton.Left)
            return;
        var point = DocumentPoint(e.GetPosition(this));
        if (activeStroke != null)
        {
            if (Tool == DrawingTool.Pencil && activeStroke[^1] != point) activeStroke.Add(point);
            else if (Tool != DrawingTool.Pencil) ReplaceShape(activeStroke, shapeStart, point);
        }
        FinishStroke();
        Changed();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        FinishStroke();
        Changed();
    }

    private void FinishStroke()
    {
        var pointer = activePointer;
        var hadStroke = activeStroke != null;
        activePointer = null;
        activeStroke = null;
        if (hadStroke)
            history.Record($"Pencil stroke · Frame {SelectedFrame + 1}", Capture());
        pointer?.Capture(null);
    }

    private void ReplaceShape(List<Point> stroke, Point start, Point end)
    {
        stroke.Clear();
        if (Tool == DrawingTool.Line) { stroke.Add(start); stroke.Add(end); return; }
        if (Tool == DrawingTool.Rectangle)
        {
            stroke.Add(start);
            stroke.Add(new Point(end.X, start.Y));
            stroke.Add(end);
            stroke.Add(new Point(start.X, end.Y));
            stroke.Add(start);
            return;
        }
        var center = new Point((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        for (var i = 0; i <= 64; i++)
        {
            var angle = i * Math.Tau / 64;
            stroke.Add(new Point(center.X + (end.X - start.X) / 2 * Math.Cos(angle),
                center.Y + (end.Y - start.Y) / 2 * Math.Sin(angle)));
        }
    }

    public void Undo()
    {
        FinishStroke();
        if (history.CanUndo)
            GoToHistory(history.Position - 1);
    }

    public void Redo()
    {
        FinishStroke();
        if (history.CanRedo)
            GoToHistory(history.Position + 1);
    }

    public void GoToHistory(int position)
    {
        FinishStroke();
        history.MoveTo(position);
        frames = history.Current.Frames.Select(f => new List<List<Point>>(f)).ToList();
        styles = history.Current.Styles.Select(s => new List<InkStyle>(s)).ToList();
        background = new List<List<Point>>(history.Current.Background);
        backgroundStyles = new List<InkStyle>(history.Current.BackgroundStyles);
        durations = new List<int>(history.Current.Durations);
        starts = new List<int>(history.Current.Starts);
        SelectedFrame = history.Current.Selected;
        Changed();
    }

    public void ClearDrawing()
    {
        FinishStroke();
        if (!HasDrawing)
            return;
        strokes = new();
        currentStyles = new();
        history.Record($"Clear · Frame {SelectedFrame + 1}", Capture());
        Changed();
    }
    public void SelectFrame(int index)
    {
        if (index < 0 || index >= FrameCount) return;
        FinishStroke();
        SelectedFrame = index;
        PlaybackFrameIndex = index;
        Changed();
    }

    public void AddFrame(bool duplicate)
    {
        FinishStroke();
        var content = duplicate ? new List<List<Point>>(strokes) : new();
        frames.Insert(SelectedFrame + 1, content);
        styles.Insert(SelectedFrame + 1, duplicate ? new List<InkStyle>(styles[SelectedFrame]) : new());
        durations.Insert(SelectedFrame + 1, duplicate ? SelectedFrameDuration : 1);
        starts.Insert(SelectedFrame + 1, starts[SelectedFrame] + durations[SelectedFrame]);
        SelectedFrame++;
        history.Record(duplicate ? "Duplicate frame" : "Add frame", Capture());
        Changed();
    }

    public void DeleteFrame()
    {
        FinishStroke();
        if (FrameCount == 1) return;
        frames.RemoveAt(SelectedFrame);
        styles.RemoveAt(SelectedFrame);
        durations.RemoveAt(SelectedFrame);
        starts.RemoveAt(SelectedFrame);
        SelectedFrame = Math.Min(SelectedFrame, FrameCount - 1);
        history.Record("Delete frame", Capture());
        Changed();
    }

    public object DocumentState => history.Current;
    public bool HasActiveStroke => activeStroke != null;

    public void SetSelectedFrameDuration(int duration)
    {
        if (duration is < 1 or > 1000 || duration == SelectedFrameDuration) return;
        FinishStroke();
        durations[SelectedFrame] = duration;
        history.Record($"Hold frame {SelectedFrame + 1} for {duration} ticks", Capture());
        Changed();
    }

    public void ShiftFrameBoundary(int rightFrame, int ticks)
    {
        if (rightFrame < 0 || rightFrame >= FrameCount || ticks == 0) return;
        var current = durations[rightFrame] - ticks;
        var start = starts[rightFrame] + ticks;
        if (current is < 1 or > 1000 || start is < 0 or > 1000000) return;
        FinishStroke();
        durations[rightFrame] = current;
        starts[rightFrame] = start;
        SelectedFrame = rightFrame;
        history.Record($"Move boundary before frame {rightFrame + 1}", Capture());
        Changed();
    }

    public void MoveFrame(int from, int to)
    {
        if (from < 0 || from >= FrameCount || to < 0 || to >= FrameCount || from == to) return;
        FinishStroke();
        var frame = frames[from];
        var frameStyles = styles[from];
        var duration = durations[from];
        var start = starts[from];
        frames.RemoveAt(from);
        styles.RemoveAt(from);
        durations.RemoveAt(from);
        starts.RemoveAt(from);
        frames.Insert(to, frame);
        styles.Insert(to, frameStyles);
        durations.Insert(to, duration);
        starts.Insert(to, start);
        SelectedFrame = to;
        history.Record($"Move frame {from + 1} to {to + 1}", Capture());
        Changed();
    }

    public void MoveFrameStart(int index, int start)
    {
        if (index < 0 || index >= FrameCount || start is < 0 or > 1000000 || starts[index] == start) return;
        FinishStroke();
        starts[index] = start;
        SelectedFrame = index;
        history.Record($"Move frame {index + 1} to tick {start}", Capture());
        Changed();
    }

    public ProjectFile ExportProject(double fps)
    {
        FinishStroke();
        return new ProjectFile(1, 1280, 720, fps,
            frames.Select(f => f.Select(s => s.Select(p => new InkPoint(p.X, p.Y)).ToArray()).ToArray()).ToArray(), FrameDurations,
            styles.Select(s => s.ToArray()).ToArray(),
            background.Select(s => s.Select(p => new InkPoint(p.X, p.Y)).ToArray()).ToArray(), backgroundStyles.ToArray(), FrameStarts);
    }

    public void LoadProject(ProjectFile project)
    {
        ProjectStorage.Validate(project);
        var loaded = project.Frames.Select(f => f.Select(s => s.Select(p => new Point(p.X, p.Y)).ToList()).ToList()).ToList();
        FinishStroke();
        frames = loaded;
        styles = project.StrokeStyles?.Select(s => s.ToList()).ToList() ?? loaded.Select(f => f.Select(_ => new InkStyle("#161923", 3)).ToList()).ToList();
        background = project.Background?.Select(s => s.Select(p => new Point(p.X, p.Y)).ToList()).ToList() ?? new();
        backgroundStyles = project.BackgroundStyles?.ToList() ?? new();
        EditBackground = false;
        durations = project.FrameDurations?.ToList() ?? Enumerable.Repeat(1, loaded.Count).ToList();
        starts = project.FrameStarts?.ToList() ?? PlaybackTiming.SequentialStarts(durations).ToList();
        SelectedFrame = 0;
        PlaybackFrameIndex = 0;
        history = new EditHistory<Snapshot>(Capture());
        Changed();
    }

    public void CompleteStroke() => FinishStroke();

    private void Changed()
    {
        TimelineRevision++;
        InvalidateVisual();
        DrawingChanged?.Invoke();
    }
}
