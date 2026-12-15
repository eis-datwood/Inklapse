using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Scaling and rotating a multi-item selection (a group, or several strokes and objects) from handles on its box: drag a corner to scale
/// (Shift stretches freely instead of keeping the proportions), drag the round handle to rotate (Shift steps by 15 degrees). Strokes are
/// moved point by point and their widths follow the scale; objects scale and turn about their own centres.
/// </summary>
public sealed partial class DrawingCanvas
{
    private enum ItemTransform { None, Scale, Rotate }

    private const int ItemRotateHandle = 4;
    private ItemTransform itemTransform;
    private int itemHandle = -1;
    private List<InkStyle> itemDragStyles = new();

    private bool HasBoxSelection => selectedStrokes.Count > 0 || selectedObjects.Count > 1;

    /// <summary>The box corners (top-left, top-right, bottom-right, bottom-left) and the rotate handle above the top edge, in page units.</summary>
    private IEnumerable<(int Index, Point At)> ItemHandlePoints()
    {
        if (!HasBoxSelection || SelectionBounds() is not { } box) yield break;
        yield return (0, box.TopLeft);
        yield return (1, box.TopRight);
        yield return (2, box.BottomRight);
        yield return (3, box.BottomLeft);
        yield return (ItemRotateHandle, new Point(box.Center.X, box.Top - 26 / Scale));
    }

    private int ItemHandleAt(Point documentPoint)
    {
        foreach (var (index, at) in ItemHandlePoints())
            if (Math.Abs(at.X - documentPoint.X) * Scale <= HandleHit && Math.Abs(at.Y - documentPoint.Y) * Scale <= HandleHit) return index;
        return -1;
    }

    /// <summary>Pressing a handle on the selection box starts a scale or rotate. Returns false when the press is not on a handle.</summary>
    private bool TryStartItemTransform(PointerPressedEventArgs e, Point documentPoint)
    {
        if (IsPlaying || LayerBlocksEditing() || ItemHandleAt(documentPoint) is not (>= 0 and var handle)) return false;
        BeginItemDrag(e, documentPoint);
        itemHandle = handle;
        itemTransform = handle == ItemRotateHandle ? ItemTransform.Rotate : ItemTransform.Scale;
        return true;
    }

    /// <summary>Resize or rotate arrows over the handles of the selection box.</summary>
    private Cursor? ItemHandleCursor(Point pointerPosition)
    {
        if (ItemHandleAt(DocumentPoint(pointerPosition)) is not (>= 0 and var handle)) return null;
        if (handle == ItemRotateHandle) return CursorFactory.Rotate;
        return CursorOfType(handle switch
        {
            0 or 2 => StandardCursorType.TopLeftCorner,
            _ => StandardCursorType.TopRightCorner
        });
    }

    /// <summary>True when scaling by (<paramref name="sx"/>, <paramref name="sy"/>) and turning by <paramref name="angle"/> about <paramref name="pivot"/> keeps every dragged stroke point on the page.</summary>
    private bool StrokesFit(Point pivot, double sx, double sy, double angle)
    {
        var radians = angle * Math.PI / 180;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        foreach (var (_, original) in itemDragStrokes)
            foreach (var p in original)
            {
                var dx = (p.X - pivot.X) * sx;
                var dy = (p.Y - pivot.Y) * sy;
                var x = pivot.X + dx * cos - dy * sin;
                var y = pivot.Y + dx * sin + dy * cos;
                if (x < -0.01 || y < -0.01 || x > DocumentWidth + 0.01 || y > DocumentHeight + 0.01) return false;
            }
        return true;
    }

    private void ApplyItemTransform(Point point, KeyModifiers modifiers)
    {
        var box = itemDragBounds;
        double sx = 1, sy = 1, angle = 0;
        Point pivot = box.Center;
        if (itemTransform == ItemTransform.Rotate)
        {
            var from = Math.Atan2(itemDragStart.Y - pivot.Y, itemDragStart.X - pivot.X);
            var to = Math.Atan2(point.Y - pivot.Y, point.X - pivot.X);
            angle = (to - from) * 180 / Math.PI;
            if (modifiers.HasFlag(KeyModifiers.Shift)) angle = Math.Round(angle / 15) * 15;
        }
        else
        {
            var corners = new[] { box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft };
            var handle = corners[itemHandle];
            pivot = corners[(itemHandle + 2) % 4];
            sx = Math.Abs(handle.X - pivot.X) < 1e-6 ? 1 : (point.X - pivot.X) / (handle.X - pivot.X);
            sy = Math.Abs(handle.Y - pivot.Y) < 1e-6 ? 1 : (point.Y - pivot.Y) / (handle.Y - pivot.Y);
            sx = Math.Clamp(Math.Abs(sx), 0.05, 20);
            sy = Math.Clamp(Math.Abs(sy), 0.05, 20);
            if (!modifiers.HasFlag(KeyModifiers.Shift)) sx = sy = Math.Max(sx, sy);
        }
        // Strokes must stay on the page while objects (a shape's fill) may not be clamped the same way, so a selection with strokes is only scaled or turned as far
        // as every stroke point stays on the page. Otherwise the outline would be squashed against the edge while its fill carried on past it.
        if (itemDragStrokes.Count > 0 && !StrokesFit(pivot, sx, sy, angle))
        {
            double lo = 0, hi = 1;
            for (var i = 0; i < 16; i++)
            {
                var mid = (lo + hi) / 2;
                if (StrokesFit(pivot, 1 + (sx - 1) * mid, 1 + (sy - 1) * mid, angle * mid)) lo = mid; else hi = mid;
            }
            sx = 1 + (sx - 1) * lo; sy = 1 + (sy - 1) * lo; angle *= lo;
        }
        var radians = angle * Math.PI / 180;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        Point Map(double x, double y)
        {
            var dx = (x - pivot.X) * sx;
            var dy = (y - pivot.Y) * sy;
            return new Point(pivot.X + dx * cos - dy * sin, pivot.Y + dx * sin + dy * cos);
        }
        var widthScale = Math.Sqrt(sx * sy);

        selectedStrokes.Clear();
        for (var n = 0; n < itemDragStrokes.Count; n++)
        {
            var (index, original) = itemDragStrokes[n];
            if (index >= strokes.Count) continue;
            // Finished strokes are shared with history snapshots, so a changed stroke is a new list.
            var changed = original.Select(p => { var m = Map(p.X, p.Y); return new Point(Math.Clamp(m.X, 0, DocumentWidth), Math.Clamp(m.Y, 0, DocumentHeight)); }).ToList();
            strokes[index] = changed;
            currentStyles[index] = itemDragStyles[n] with { Width = Math.Clamp(itemDragStyles[n].Width * widthScale, 0.5, 100) };
            selectedStrokes.Add(changed);
        }
        foreach (var original in itemDragObjects)
        {
            var centre = Map(original.X + original.Width / 2, original.Y + original.Height / 2);
            var width = Math.Clamp(original.Width * sx, 10, PasteboardMaxX - PasteboardMinX);
            var height = Math.Clamp(original.Height * sy, 10, PasteboardMaxY - PasteboardMinY);
            var updated = original with
            {
                Width = width, Height = height,
                X = Math.Clamp(centre.X - width / 2, PasteboardMinX, PasteboardMaxX - width), Y = Math.Clamp(centre.Y - height / 2, PasteboardMinY, PasteboardMaxY - height),
                Rotation = original.Rotation + angle
            };
            if (original.Kind == ObjectKinds.Text) updated = updated with { FontSize = Math.Clamp(original.FontSize * widthScale, 6, 300) };
            ReplaceObject(updated);
        }
        strokeGeometryCache.Clear(); stampCache.Clear();
        itemDragMoved = true;
    }

    private void DrawItemHandles(DrawingContext context, Rect page)
    {
        if (itemDragPointer != null && itemTransform == ItemTransform.None) return; // moving: keep the box clean
        var handles = ItemHandlePoints().ToList();
        if (handles.Count == 0) return;
        Point Screen(Point at) => new(Math.Round(page.X + at.X * Scale), Math.Round(page.Y + at.Y * Scale));
        var accent = Brush.Parse("#6258DC");
        var pen = new Pen(accent, 1.5);
        var top = handles.First(h => h.Index == 1).At;
        var topLeft = handles.First(h => h.Index == 0).At;
        var rotate = handles.First(h => h.Index == ItemRotateHandle);
        context.DrawLine(pen, Screen(new Point((topLeft.X + top.X) / 2, topLeft.Y)), Screen(rotate.At));
        foreach (var (index, at) in handles)
        {
            var centre = Screen(at);
            if (index == ItemRotateHandle) context.DrawEllipse(Brushes.White, pen, centre, 6, 6);
            else context.DrawRectangle(Brushes.White, pen, new Rect(centre.X - 5, centre.Y - 5, 10, 10));
        }
    }
}
