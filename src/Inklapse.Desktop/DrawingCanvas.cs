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
    private List<List<Point>> strokes = new();
    private readonly EditHistory<List<List<Point>>> history = new(new());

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
            var pen = new Pen(Brushes.Black, PencilWidth * Scale, lineCap: PenLineCap.Round);
            foreach (var stroke in strokes)
            {
                Point View(Point p) => new(page.X + p.X * Scale, page.Y + p.Y * Scale);
                if (stroke.Count == 1)
                    context.DrawEllipse(Brushes.Black, null, View(stroke[0]), PencilWidth * Scale / 2, PencilWidth * Scale / 2);
                for (var i = 1; i < stroke.Count; i++)
                    context.DrawLine(pen, View(stroke[i - 1]), View(stroke[i]));
            }
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var position = e.GetPosition(this);
        if (activePointer != null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !Page.Contains(position))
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
            history.Record("Pencil stroke", new List<List<Point>>(strokes));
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
        strokes = new List<List<Point>>(history.Current);
        Changed();
    }

    public void ClearDrawing()
    {
        FinishStroke();
        if (!HasDrawing)
            return;
        strokes = new();
        history.Record("Clear drawing", new List<List<Point>>(strokes));
        Changed();
    }
    private void Changed()
    {
        InvalidateVisual();
        DrawingChanged?.Invoke();
    }
}
