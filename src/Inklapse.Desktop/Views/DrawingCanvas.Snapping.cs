using Avalonia;
using Avalonia.Media;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Smart guides while dragging: edges and centres snap to nearby strokes and objects (and the page centre), resizing snaps to their edges and
/// sizes, and thin guide lines show what lines up. Hold Alt to drag without snapping.
/// </summary>
public sealed partial class DrawingCanvas
{
    private const double SnapDistance = 6; // screen pixels
    private const int MaxSnapTargets = 3000;

    private List<Rect> snapTargets = new();
    private readonly List<(Point From, Point To)> guideLines = new();
    private readonly List<Rect> guideBoxes = new();

    private void ClearGuides()
    {
        guideLines.Clear();
        guideBoxes.Clear();
    }

    /// <summary>The boxes of everything on this drawing that is not being dragged, plus the page centre.</summary>
    private void BuildSnapTargets(ISet<List<Point>> movingStrokes, ISet<Guid> movingObjects)
    {
        snapTargets = new List<Rect> { new(DocumentWidth / 2, DocumentHeight / 2, 0, 0) };
        foreach (var item in currentObjects)
            if (IsListable(item) && !movingObjects.Contains(item.Id)) snapTargets.Add(new Rect(item.X, item.Y, item.Width, item.Height));
        for (var i = 0; i < strokes.Count && snapTargets.Count < MaxSnapTargets; i++)
        {
            var stroke = strokes[i];
            if (movingStrokes.Contains(stroke) || stroke.Count == 0) continue;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var point in stroke)
            {
                minX = Math.Min(minX, point.X); maxX = Math.Max(maxX, point.X);
                minY = Math.Min(minY, point.Y); maxY = Math.Max(maxY, point.Y);
            }
            snapTargets.Add(new Rect(minX, minY, maxX - minX, maxY - minY));
        }
    }

    private static double[] Marks(double low, double high) => new[] { low, (low + high) / 2, high };

    /// <summary>How far to shift a dragged box so one of its edges or centres lines up with a target, per axis (0 when nothing is close).</summary>
    private (double Dx, double Dy) SnapOffset(Rect box)
    {
        var tolerance = SnapDistance / Scale;
        double Best(double[] mine, bool horizontal)
        {
            double best = 0, bestAbs = tolerance;
            foreach (var target in snapTargets)
                foreach (var theirs in horizontal ? Marks(target.Left, target.Right) : Marks(target.Top, target.Bottom))
                    foreach (var own in mine)
                        if (Math.Abs(theirs - own) < bestAbs) { bestAbs = Math.Abs(theirs - own); best = theirs - own; }
            return best;
        }
        return (Best(Marks(box.Left, box.Right), true), Best(Marks(box.Top, box.Bottom), false));
    }

    /// <summary>Guide lines through every edge or centre of the box that lines up with a target.</summary>
    private void AddAlignmentGuides(Rect box)
    {
        const double match = 0.6;
        foreach (var target in snapTargets)
        {
            foreach (var own in Marks(box.Left, box.Right))
                foreach (var theirs in Marks(target.Left, target.Right))
                    if (Math.Abs(own - theirs) < match)
                        guideLines.Add((new Point(theirs, Math.Min(box.Top, target.Top)), new Point(theirs, Math.Max(box.Bottom, target.Bottom))));
            foreach (var own in Marks(box.Top, box.Bottom))
                foreach (var theirs in Marks(target.Top, target.Bottom))
                    if (Math.Abs(own - theirs) < match)
                        guideLines.Add((new Point(Math.Min(box.Left, target.Left), theirs), new Point(Math.Max(box.Right, target.Right), theirs)));
        }
    }

    /// <summary>A dragged box moved by <paramref name="offset"/> from <paramref name="box"/>, snapped; returns the extra shift to apply.</summary>
    private (double Dx, double Dy) SnapMove(Rect box, bool enabled)
    {
        ClearGuides();
        if (!enabled) return (0, 0);
        var (dx, dy) = SnapOffset(box);
        AddAlignmentGuides(new Rect(box.X + dx, box.Y + dy, box.Width, box.Height));
        return (dx, dy);
    }

    private CanvasObject SnapMoved(CanvasObject proposed, bool enabled)
    {
        var (dx, dy) = SnapMove(new Rect(proposed.X, proposed.Y, proposed.Width, proposed.Height), enabled);
        return proposed with
        {
            X = Math.Clamp(proposed.X + dx, PasteboardMinX, PasteboardMaxX - proposed.Width),
            Y = Math.Clamp(proposed.Y + dy, PasteboardMinY, PasteboardMaxY - proposed.Height)
        };
    }

    /// <summary>Snaps the edges being dragged to nearby edges, centres and sizes. Skipped for rotated objects.</summary>
    private CanvasObject SnapResized(CanvasObject original, CanvasObject result, bool enabled)
    {
        ClearGuides();
        if (!enabled || original.Rotation != 0 || resizeCorner < 0) return result;
        var (x, width) = SnapAxis(result.X, result.Width, resizeCorner is 1 or 2, horizontal: true);
        var (y, height) = SnapAxis(result.Y, result.Height, resizeCorner is 2 or 3, horizontal: false);
        var snapped = result with { X = x, Y = y, Width = width, Height = height };
        AddAlignmentGuides(new Rect(x, y, width, height));
        return snapped;
    }

    private (double Pos, double Size) SnapAxis(double pos, double size, bool movesEnd, bool horizontal)
    {
        var tolerance = SnapDistance / Scale;
        var limit = horizontal ? DocumentWidth : DocumentHeight;
        var anchor = movesEnd ? pos : pos + size;
        var edge = movesEnd ? pos + size : pos;
        var best = tolerance;
        var chosen = edge;
        Rect? sameSize = null;
        foreach (var target in snapTargets)
        {
            var low = horizontal ? target.Left : target.Top;
            var high = horizontal ? target.Right : target.Bottom;
            foreach (var value in Marks(low, high))
                if (Math.Abs(value - edge) < best) { best = Math.Abs(value - edge); chosen = value; sameSize = null; }
            if (high - low <= 10) continue;
            var matching = movesEnd ? anchor + (high - low) : anchor - (high - low);
            if (Math.Abs(matching - edge) < best) { best = Math.Abs(matching - edge); chosen = matching; sameSize = target; }
        }
        chosen = Math.Clamp(chosen, 0, limit);
        var newSize = movesEnd ? chosen - anchor : anchor - chosen;
        if (newSize < 10) return (pos, size);
        if (sameSize is { } match) guideBoxes.Add(match);
        return (movesEnd ? anchor : chosen, newSize);
    }

    private void DrawGuides(DrawingContext context, Rect page)
    {
        if (guideLines.Count == 0 && guideBoxes.Count == 0) return;
        var colour = Brush.Parse("#FF3B6B");
        var pen = new Pen(colour, 1.5);
        foreach (var box in guideBoxes)
            context.DrawRectangle(null, new Pen(colour, 1.5, DashStyle.Dash), new Rect(page.X + box.X * Scale, page.Y + box.Y * Scale, box.Width * Scale, box.Height * Scale));
        foreach (var (from, to) in guideLines)
        {
            var a = new Point(page.X + from.X * Scale, page.Y + from.Y * Scale);
            var b = new Point(page.X + to.X * Scale, page.Y + to.Y * Scale);
            context.DrawLine(pen, a, b);
            foreach (var end in new[] { a, b }) context.DrawEllipse(colour, null, end, 3, 3);
        }
    }
}
