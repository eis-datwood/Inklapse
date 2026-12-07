using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop;

/// <summary>A fixed-size drawing surface fitted to the available viewport.</summary>
public sealed class DrawingCanvas : Control
{
    private const double DocumentWidth = 1280;
    private const double DocumentHeight = 720;
    private const double PencilWidth = 3;
    private sealed record Snapshot(List<List<List<Point>>> Frames, List<int> Durations, int Selected);
    private List<List<List<Point>>> frames = new() { new() };
    private List<int> durations = new() { 1 };
    private List<List<Point>> strokes { get => frames[SelectedFrame]; set => frames[SelectedFrame] = value; }
    public int SelectedFrame { get; private set; }
    public int FrameCount => frames.Count;
    public int SelectedFrameDuration => durations[SelectedFrame];
    public int[] FrameDurations => durations.ToArray();
    public bool OnionSkin { get; set; } = true;
    public bool IsPlaying { get; set; }
    private Snapshot Capture() => new(frames.Select(f => new List<List<Point>>(f)).ToList(), new List<int>(durations), SelectedFrame);
    private EditHistory<Snapshot> history = new(new(new() { new() }, new() { 1 }, 0));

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
            if (OnionSkin && !IsPlaying)
            {
                if (SelectedFrame > 0)
                    DrawStrokes(context, frames[SelectedFrame - 1], new SolidColorBrush(Color.FromArgb(70, 220, 50, 70)), page);
                if (SelectedFrame + 1 < frames.Count)
                    DrawStrokes(context, frames[SelectedFrame + 1], new SolidColorBrush(Color.FromArgb(70, 40, 110, 230)), page);
            }
            DrawStrokes(context, strokes, Brushes.Black, page);
        }
    }

    private void DrawStrokes(DrawingContext context, List<List<Point>> content, IBrush brush, Rect page)
    {
            var pen = new Pen(brush, PencilWidth * Scale, lineCap: PenLineCap.Round);
            foreach (var stroke in content)
            {
                Point View(Point p) => new(page.X + p.X * Scale, page.Y + p.Y * Scale);
                if (stroke.Count == 1)
                    context.DrawEllipse(brush, null, View(stroke[0]), PencilWidth * Scale / 2, PencilWidth * Scale / 2);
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

        activeStroke = new List<Point> { DocumentPoint(position) };
        strokes.Add(activeStroke);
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
        if (activeStroke[^1] != point)
            activeStroke.Add(point);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer != activePointer || e.InitialPressMouseButton != MouseButton.Left)
            return;
        var point = DocumentPoint(e.GetPosition(this));
        if (activeStroke != null && activeStroke[^1] != point)
            activeStroke.Add(point);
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
        durations = new List<int>(history.Current.Durations);
        SelectedFrame = history.Current.Selected;
        Changed();
    }

    public void ClearDrawing()
    {
        FinishStroke();
        if (!HasDrawing)
            return;
        strokes = new();
        history.Record($"Clear · Frame {SelectedFrame + 1}", Capture());
        Changed();
    }
    public void SelectFrame(int index)
    {
        if (index < 0 || index >= FrameCount) return;
        FinishStroke();
        SelectedFrame = index;
        Changed();
    }

    public void AddFrame(bool duplicate)
    {
        FinishStroke();
        var content = duplicate ? new List<List<Point>>(strokes) : new();
        frames.Insert(SelectedFrame + 1, content);
        durations.Insert(SelectedFrame + 1, duplicate ? SelectedFrameDuration : 1);
        SelectedFrame++;
        history.Record(duplicate ? "Duplicate frame" : "Add frame", Capture());
        Changed();
    }

    public void DeleteFrame()
    {
        FinishStroke();
        if (FrameCount == 1) return;
        frames.RemoveAt(SelectedFrame);
        durations.RemoveAt(SelectedFrame);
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

    public ProjectFile ExportProject(double fps)
    {
        FinishStroke();
        return new ProjectFile(1, 1280, 720, fps,
            frames.Select(f => f.Select(s => s.Select(p => new InkPoint(p.X, p.Y)).ToArray()).ToArray()).ToArray(), FrameDurations);
    }

    public void LoadProject(ProjectFile project)
    {
        ProjectStorage.Validate(project);
        var loaded = project.Frames.Select(f => f.Select(s => s.Select(p => new Point(p.X, p.Y)).ToList()).ToList()).ToList();
        FinishStroke();
        frames = loaded;
        durations = project.FrameDurations?.ToList() ?? Enumerable.Repeat(1, loaded.Count).ToList();
        SelectedFrame = 0;
        history = new EditHistory<Snapshot>(Capture());
        Changed();
    }

    public void CompleteStroke() => FinishStroke();

    private void Changed()
    {
        InvalidateVisual();
        DrawingChanged?.Invoke();
    }
}
