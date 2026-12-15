using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Inklapse.Core.Model;
using Inklapse.Core.Tools;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Bezier shapes. The Pen tool draws a path (click for a corner, click and drag for a smooth curve, click the first point to close it, Enter or a
/// double-click to finish an open one) and makes it a shape object with a fill and an outline. The Direct Selection tool edits a selected shape's
/// nodes and handles.
/// </summary>
public sealed partial class DrawingCanvas
{
    /// <summary>Whether a Pen path gets an outline in the foreground colour (a closed path is also filled when the shape options say so).</summary>
    public bool PenOutline { get; set; } = true;

    private readonly List<PathNode> penNodes = new();
    private IPointer? penPointer;
    private Point penHover;

    /// <summary>True while a Pen path is being drawn, so Enter, Backspace and Escape belong to it.</summary>
    public bool PenActive => Tool == DrawingTool.Pen && penNodes.Count > 0;

    private double HitRadius => 9 / Scale;

    private Point Clamped(Point point) => new(Math.Clamp(point.X, PasteboardMinX, PasteboardMaxX), Math.Clamp(point.Y, PasteboardMinY, PasteboardMaxY));

    // ---- Pen ----

    private bool PressPen(PointerPressedEventArgs e, Point documentPoint)
    {
        var point = Clamped(documentPoint);
        if (e.ClickCount >= 2 && penNodes.Count >= 1) { FinishPen(closed: false); return true; }
        if (penNodes.Count >= 3 && Math.Abs(penNodes[0].X - point.X) <= HitRadius && Math.Abs(penNodes[0].Y - point.Y) <= HitRadius)
        {
            FinishPen(closed: true);
            return true;
        }
        penNodes.Add(new PathNode(point.X, point.Y));
        penPointer = e.Pointer;
        e.Pointer.Capture(this);
        InvalidateVisual();
        return true;
    }

    /// <summary>Dragging after placing a node pulls out its handles, making the curve through it smooth.</summary>
    private bool MovePen(PointerEventArgs e)
    {
        if (e.Pointer != penPointer || penNodes.Count == 0) return false;
        var point = DocumentPoint(e.GetPosition(this));
        var last = penNodes[^1];
        var (dx, dy) = (point.X - last.X, point.Y - last.Y);
        if (Math.Sqrt(dx * dx + dy * dy) * Scale > 3) penNodes[^1] = last with { OutX = dx, OutY = dy, InX = -dx, InY = -dy };
        penHover = point;
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool ReleasePen(PointerReleasedEventArgs e)
    {
        if (e.Pointer != penPointer) return false;
        penPointer = null;
        e.Pointer.Capture(null);
        return true;
    }

    private void UpdatePenHover(PointerEventArgs e)
    {
        if (Tool != DrawingTool.Pen || penNodes.Count == 0 || penPointer != null) return;
        penHover = DocumentPoint(e.GetPosition(this));
        InvalidateVisual();
    }

    /// <summary>Removes the last node placed (Backspace), dropping the path when none is left.</summary>
    public void PenBackspace()
    {
        if (penNodes.Count == 0) return;
        penNodes.RemoveAt(penNodes.Count - 1);
        InvalidateVisual();
    }

    /// <summary>Ends the Pen path: it becomes a shape object (an open path with fewer than two nodes is discarded).</summary>
    public void FinishPen(bool closed)
    {
        penPointer?.Capture(null);
        penPointer = null;
        var nodes = penNodes.ToArray();
        penNodes.Clear();
        if (nodes.Length < 2 || LayerBlocksEditing()) { InvalidateVisual(); return; }
        var fill = closed ? ShapeFill : null;
        var stroke = PenOutline || fill == null ? CurrentStyle.Color : null;
        var made = BezierShapes.Lift(nodes, closed, fill, stroke, Math.Max(0.5, CurrentStyle.Width), Guid.NewGuid(), DocumentWidth, DocumentHeight, "Shape");
        if (made == null) { InvalidateVisual(); return; }
        made = made with { PathClosed = closed, StackAfter = ObjectKinds.InFront };
        FinishStroke();
        currentObjects.Add(made);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        selectedObjects.Add(made.Id);
        SelectedObjectId = made.Id;
        history.Record("Draw shape", Capture());
        Changed();
    }

    private void DrawPenPreview(DrawingContext context, Rect page)
    {
        if (Tool != DrawingTool.Pen || penNodes.Count == 0) return;
        Point Screen(double x, double y) => new(page.X + x * Scale, page.Y + y * Scale);
        var accent = Brush.Parse("#6258DC");
        var path = new StreamGeometry();
        using (var ctx = path.Open())
        {
            ctx.BeginFigure(Screen(penNodes[0].X, penNodes[0].Y), false);
            for (var i = 1; i < penNodes.Count; i++) Segment(ctx, penNodes[i - 1], penNodes[i]);
            if (penPointer == null)
            {
                var hover = Clamped(penHover);
                Segment(ctx, penNodes[^1], new PathNode(hover.X, hover.Y));
            }
            ctx.EndFigure(false);
        }
        void Segment(StreamGeometryContext ctx, PathNode a, PathNode b)
        {
            if (a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0) ctx.LineTo(Screen(b.X, b.Y));
            else ctx.CubicBezierTo(Screen(a.X + a.OutX, a.Y + a.OutY), Screen(b.X + b.InX, b.Y + b.InY), Screen(b.X, b.Y));
        }
        context.DrawGeometry(null, new Pen(Brushes.White, 3.5), path);
        context.DrawGeometry(null, new Pen(accent, 1.75), path);
        foreach (var (node, index) in penNodes.Select((node, index) => (node, index)))
        {
            var at = Screen(node.X, node.Y);
            if (node.OutX != 0 || node.OutY != 0)
            {
                foreach (var (hx, hy) in new[] { (node.OutX, node.OutY), (node.InX, node.InY) })
                {
                    var handle = Screen(node.X + hx, node.Y + hy);
                    context.DrawLine(new Pen(accent, 1), at, handle);
                    context.DrawEllipse(Brushes.White, new Pen(accent, 1.25), handle, 3.5, 3.5);
                }
            }
            context.DrawRectangle(index == 0 ? accent : Brushes.White, new Pen(accent, 1.5), new Rect(at.X - 4.5, at.Y - 4.5, 9, 9));
        }
    }

    // ---- Direct selection (node editing) ----

    private enum NodePart { None, Node, InHandle, OutHandle }

    private int selectedNode = -1;
    private NodePart nodeDragPart;
    private IPointer? nodePointer;
    private bool nodeDragMoved;

    public bool NodeEditActive => Tool == DrawingTool.NodeEdit && SelectedObject is { Kind: ObjectKinds.Shape };
    public bool CanDeleteNode => NodeEditActive && selectedNode >= 0;

    private CanvasObject? EditedShape => SelectedObject is { Kind: ObjectKinds.Shape, Nodes: not null } shape ? shape : null;

    private Point NodeToScreen(CanvasObject shape, double x, double y)
    {
        var (px, py) = DrawingObjects.ToPage(shape, x, y);
        return new Point(Page.X + px * Scale, Page.Y + py * Scale);
    }

    private (NodePart Part, int Index) HitNodeAt(CanvasObject shape, Point screen)
    {
        var nodes = shape.Nodes!;
        if (selectedNode >= 0 && selectedNode < nodes.Length)
        {
            var node = nodes[selectedNode];
            if ((node.OutX != 0 || node.OutY != 0) && Near(NodeToScreen(shape, node.X + node.OutX, node.Y + node.OutY), screen)) return (NodePart.OutHandle, selectedNode);
            if ((node.InX != 0 || node.InY != 0) && Near(NodeToScreen(shape, node.X + node.InX, node.Y + node.InY), screen)) return (NodePart.InHandle, selectedNode);
        }
        for (var i = nodes.Length - 1; i >= 0; i--)
            if (Near(NodeToScreen(shape, nodes[i].X, nodes[i].Y), screen)) return (NodePart.Node, i);
        return (NodePart.None, -1);
    }

    private static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) <= 8 && Math.Abs(a.Y - b.Y) <= 8;

    private bool PressNodeEdit(PointerPressedEventArgs e, Point screen, Point documentPoint)
    {
        if (EditedShape is { } shape)
        {
            var (part, index) = HitNodeAt(shape, screen);
            if (part != NodePart.None)
            {
                selectedNode = index;
                if (part == NodePart.Node && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
                {
                    // Alt+click turns a node between smooth and corner.
                    var node = shape.Nodes![index];
                    var smooth = node.OutX == 0 && node.OutY == 0 && node.InX == 0 && node.InY == 0;
                    ReplaceObject(shape with { Nodes = BezierShapes.SetSmooth(shape.Nodes, shape.PathClosed, index, smooth) }, keyEdits: false);
                    history.Record(smooth ? "Smooth node" : "Corner node", Capture());
                    Changed();
                    return true;
                }
                // Double-click a node to remove it.
                if (part == NodePart.Node && e.ClickCount >= 2 && shape.Nodes!.Length > (shape.PathClosed ? 3 : 2))
                {
                    DeleteSelectedNode();
                    return true;
                }
                StartNodeDrag(e, part);
                return true;
            }
            // Double-clicking the outline adds a node there (a single click would add them by accident).
            var (lx, ly) = DrawingObjects.ToLocal(shape, documentPoint.X, documentPoint.Y);
            var nearest = BezierShapes.Nearest(shape.Nodes!, shape.PathClosed, lx, ly);
            var localTolerance = 8 / Scale * shape.SourceWidth / Math.Max(1, shape.Width);
            if (e.ClickCount >= 2 && nearest.Segment >= 0 && nearest.Distance <= localTolerance)
            {
                var nodes = BezierShapes.InsertNode(shape.Nodes!, shape.PathClosed, nearest.Segment, nearest.T);
                var closingSplit = shape.PathClosed && nearest.Segment == shape.Nodes!.Length - 1;
                selectedNode = closingSplit ? nodes.Length - 1 : nearest.Segment + 1;
                ReplaceObject(shape with { Nodes = nodes }, keyEdits: false);
                StartNodeDrag(e, NodePart.Node);
                return true;
            }
        }
        // Otherwise it picks another shape, or nothing.
        var hit = currentObjects.LastOrDefault(item => item.Kind == ObjectKinds.Shape && ShapeUnder(item, documentPoint));
        selectedNode = -1;
        if (hit == null) { SelectedObjectId = null; selectedObjects.Clear(); }
        else { SelectedObjectId = hit.Id; selectedObjects.Clear(); selectedObjects.Add(hit.Id); }
        Changed();
        return true;
    }

    /// <summary>True when a page point is on the shape's fill or close to its outline.</summary>
    private bool ShapeUnder(CanvasObject shape, Point point)
    {
        if (shape.Nodes == null) return false;
        var (lx, ly) = DrawingObjects.ToLocal(shape, point.X, point.Y);
        if (shape.FillColor != null && shape.PathClosed && BezierShapes.Contains(shape.Nodes, lx, ly)) return true;
        var reach = Math.Max(shape.StrokeWidth / 2, 4 / Scale) * shape.SourceWidth / Math.Max(1, shape.Width);
        return BezierShapes.Nearest(shape.Nodes, shape.PathClosed, lx, ly).Distance <= reach;
    }

    private void StartNodeDrag(PointerPressedEventArgs e, NodePart part)
    {
        nodeDragPart = part;
        nodePointer = e.Pointer;
        nodeDragMoved = false;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    private bool MoveNodeEdit(PointerEventArgs e)
    {
        if (e.Pointer != nodePointer || EditedShape is not { } shape || selectedNode < 0 || selectedNode >= shape.Nodes!.Length) return false;
        var point = Clamped(DocumentPoint(e.GetPosition(this)));
        var (lx, ly) = DrawingObjects.ToLocal(shape, point.X, point.Y);
        var nodes = (PathNode[])shape.Nodes.Clone();
        var node = nodes[selectedNode];
        switch (nodeDragPart)
        {
            case NodePart.Node:
                nodes[selectedNode] = node with { X = lx, Y = ly };
                break;
            case NodePart.OutHandle:
            {
                var (hx, hy) = (lx - node.X, ly - node.Y);
                node = node with { OutX = hx, OutY = hy };
                // A smooth node keeps its two handles in line; Alt breaks the pair.
                if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt) && (node.InX != 0 || node.InY != 0))
                {
                    var inLength = Math.Sqrt(node.InX * node.InX + node.InY * node.InY);
                    var outLength = Math.Max(1e-9, Math.Sqrt(hx * hx + hy * hy));
                    node = node with { InX = -hx / outLength * inLength, InY = -hy / outLength * inLength };
                }
                nodes[selectedNode] = node;
                break;
            }
            case NodePart.InHandle:
            {
                var (hx, hy) = (lx - node.X, ly - node.Y);
                node = node with { InX = hx, InY = hy };
                if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt) && (node.OutX != 0 || node.OutY != 0))
                {
                    var outLength = Math.Sqrt(node.OutX * node.OutX + node.OutY * node.OutY);
                    var inLength = Math.Max(1e-9, Math.Sqrt(hx * hx + hy * hy));
                    node = node with { OutX = -hx / inLength * outLength, OutY = -hy / inLength * outLength };
                }
                nodes[selectedNode] = node;
                break;
            }
        }
        ReplaceObject(shape with { Nodes = nodes }, keyEdits: false);
        nodeDragMoved = true;
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool ReleaseNodeEdit(PointerReleasedEventArgs e)
    {
        if (e.Pointer != nodePointer) return false;
        nodePointer = null;
        e.Pointer.Capture(null);
        if (EditedShape is { } shape) RefitShape(shape);
        history.Record("Edit shape", Capture());
        Changed();
        return true;
    }

    /// <summary>
    /// Re-boxes a shape around its path after an edit so its selection box and handles fit it. A turned or animated shape keeps its box (its
    /// nodes may then sit outside it, which is fine).
    /// </summary>
    private void RefitShape(CanvasObject shape)
    {
        if (shape.Rotation != 0 || shape.Tweens != null || shape.Nodes == null) return;
        var pagePoints = shape.Nodes.Select(n =>
        {
            var (x, y) = DrawingObjects.ToPage(shape, n.X, n.Y);
            var (sx, sy) = (shape.Width / Math.Max(1e-9, shape.SourceWidth), shape.Height / Math.Max(1e-9, shape.SourceHeight));
            return n with { X = x, Y = y, InX = n.InX * sx, InY = n.InY * sy, OutX = n.OutX * sx, OutY = n.OutY * sy };
        }).ToArray();
        var scale = Math.Sqrt(shape.Width / Math.Max(1e-9, shape.SourceWidth) * (shape.Height / Math.Max(1e-9, shape.SourceHeight)));
        var refit = BezierShapes.Lift(pagePoints, shape.PathClosed, shape.FillColor, shape.StrokeColor, Math.Max(0.5, shape.StrokeWidth * scale), shape.Id, PasteboardMaxX, PasteboardMaxY, shape.Name, PasteboardMinX, PasteboardMinY);
        if (refit == null) return;
        ReplaceObject(shape with
        {
            X = refit.X, Y = refit.Y, Width = refit.Width, Height = refit.Height, SourceWidth = refit.SourceWidth, SourceHeight = refit.SourceHeight,
            Nodes = refit.Nodes, StrokeWidth = refit.StrokeWidth
        }, keyEdits: false);
    }

    /// <summary>Right-click on a node of the shape being edited removes it. Returns true when it did.</summary>
    private bool TryDeleteNodeAtPointer(Point screen)
    {
        if (Tool != DrawingTool.NodeEdit || IsPlaying || EditedShape is not { } shape) return false;
        var (part, index) = HitNodeAt(shape, screen);
        if (part != NodePart.Node) return false;
        selectedNode = index;
        DeleteSelectedNode();
        return true;
    }

    /// <summary>Deletes the selected node of the shape being edited (Delete or Backspace).</summary>
    public void DeleteSelectedNode()
    {
        if (EditedShape is not { } shape || selectedNode < 0) return;
        var nodes = BezierShapes.RemoveNode(shape.Nodes!, shape.PathClosed, selectedNode);
        if (nodes.Length == shape.Nodes!.Length) return;
        ReplaceObject(shape with { Nodes = nodes }, keyEdits: false);
        selectedNode = -1;
        RefitShape(EditedShape!);
        history.Record("Delete node", Capture());
        Changed();
    }

    /// <summary>The cursor over the shape being edited: a hand over nodes and handles.</summary>
    private Cursor? NodeEditCursor(Point pointerPosition)
    {
        if (Tool != DrawingTool.NodeEdit || EditedShape is not { } shape) return null;
        return HitNodeAt(shape, pointerPosition).Part != NodePart.None ? CursorOfType(StandardCursorType.Hand) : null;
    }

    private void DrawNodeEdit(DrawingContext context, Rect page)
    {
        if (Tool != DrawingTool.NodeEdit || EditedShape is not { } shape || IsPlaying) return;
        var accent = Brush.Parse("#6258DC");
        var nodes = shape.Nodes!;
        var outline = new StreamGeometry();
        using (var ctx = outline.Open())
        {
            ctx.BeginFigure(NodeToScreen(shape, nodes[0].X, nodes[0].Y), false);
            for (var s = 0; s < BezierShapes.SegmentCount(nodes, shape.PathClosed); s++)
            {
                var a = nodes[s];
                var b = nodes[(s + 1) % nodes.Length];
                if (a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0) ctx.LineTo(NodeToScreen(shape, b.X, b.Y));
                else ctx.CubicBezierTo(NodeToScreen(shape, a.X + a.OutX, a.Y + a.OutY), NodeToScreen(shape, b.X + b.InX, b.Y + b.InY), NodeToScreen(shape, b.X, b.Y));
            }
            ctx.EndFigure(shape.PathClosed);
        }
        context.DrawGeometry(null, new Pen(Brushes.White, 3.5), outline);
        context.DrawGeometry(null, new Pen(accent, 1.5), outline);
        for (var i = 0; i < nodes.Length; i++)
        {
            var at = NodeToScreen(shape, nodes[i].X, nodes[i].Y);
            var selected = i == selectedNode;
            if (selected)
                foreach (var (hx, hy) in new[] { (nodes[i].OutX, nodes[i].OutY), (nodes[i].InX, nodes[i].InY) })
                {
                    if (hx == 0 && hy == 0) continue;
                    var handle = NodeToScreen(shape, nodes[i].X + hx, nodes[i].Y + hy);
                    context.DrawLine(new Pen(accent, 1), at, handle);
                    context.DrawEllipse(Brushes.White, new Pen(accent, 1.25), handle, 4, 4);
                }
            context.DrawRectangle(selected ? accent : Brushes.White, new Pen(accent, 1.5), new Rect(at.X - 4.5, at.Y - 4.5, 9, 9));
        }
    }
}
