using Inklapse.Core.Model;

namespace Inklapse.Core.Tools;

/// <summary>
/// Bezier paths for <see cref="ObjectKinds.Shape"/> objects: flattening a path to points, finding its bounds, lifting a drawn path into an object, and
/// the node edits (insert, remove, smooth or corner) behind the Pen and node tools.
/// </summary>
public static class BezierShapes
{
    private static (double X, double Y) Out(PathNode n) => (n.X + n.OutX, n.Y + n.OutY);
    private static (double X, double Y) In(PathNode n) => (n.X + n.InX, n.Y + n.InY);

    /// <summary>How many curve segments a path has: one between each pair of neighbours, plus one closing it.</summary>
    public static int SegmentCount(PathNode[] nodes, bool closed) => nodes.Length < 2 ? 0 : closed ? nodes.Length : nodes.Length - 1;

    private static (double X, double Y) Cubic((double X, double Y) p0, (double X, double Y) p1, (double X, double Y) p2, (double X, double Y) p3, double t)
    {
        var u = 1 - t;
        var a = u * u * u;
        var b = 3 * u * u * t;
        var c = 3 * u * t * t;
        var d = t * t * t;
        return (a * p0.X + b * p1.X + c * p2.X + d * p3.X, a * p0.Y + b * p1.Y + c * p2.Y + d * p3.Y);
    }

    /// <summary>The path as a polyline (closed paths end where they began), fine enough to look smooth at any size up to the page.</summary>
    public static List<(double X, double Y)> Flatten(PathNode[] nodes, bool closed)
    {
        var points = new List<(double X, double Y)>();
        var segments = SegmentCount(nodes, closed);
        if (segments == 0) return points;
        points.Add((nodes[0].X, nodes[0].Y));
        for (var s = 0; s < segments; s++)
        {
            var a = nodes[s];
            var b = nodes[(s + 1) % nodes.Length];
            var p1 = Out(a);
            var p2 = In(b);
            var length = Dist((a.X, a.Y), p1) + Dist(p1, p2) + Dist(p2, (b.X, b.Y));
            var steps = a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0 ? 1 : (int)Math.Clamp(Math.Ceiling(length / 6), 6, 80);
            for (var i = 1; i <= steps; i++) points.Add(steps == 1 ? (b.X, b.Y) : Cubic((a.X, a.Y), p1, p2, (b.X, b.Y), i / (double)steps));
        }
        return points;
    }

    private static double Dist((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>The box around the drawn path, grown by half the line width (and a pixel for the edge).</summary>
    public static (double Left, double Top, double Right, double Bottom) Bounds(PathNode[] nodes, bool closed, double strokeWidth)
    {
        var points = Flatten(nodes, closed);
        var pad = strokeWidth / 2 + 1;
        return (points.Min(p => p.X) - pad, points.Min(p => p.Y) - pad, points.Max(p => p.X) + pad, points.Max(p => p.Y) + pad);
    }

    /// <summary>
    /// Makes a shape object from a path drawn in page space: the box is the path's bounds clamped to the page, and the nodes are kept in the box's own space.
    /// Returns null when the path is too short to draw or has nothing to paint.
    /// </summary>
    public static CanvasObject? Lift(PathNode[] nodes, bool closed, string? fill, string? stroke, double strokeWidth, Guid id, double pageWidth, double pageHeight, string? name = null)
    {
        if (nodes.Length < 2 || (fill == null && stroke == null)) return null;
        var width = stroke == null ? 0 : Math.Max(0.5, strokeWidth);
        var (left, top, right, bottom) = Bounds(nodes, closed, width);
        left = Math.Max(0, left); top = Math.Max(0, top);
        right = Math.Min(pageWidth, right); bottom = Math.Min(pageHeight, bottom);
        var boxWidth = Math.Max(10, right - left);
        var boxHeight = Math.Max(10, bottom - top);
        left = Math.Min(left, pageWidth - boxWidth);
        top = Math.Min(top, pageHeight - boxHeight);
        return new CanvasObject(id, ObjectKinds.Shape, left, top, boxWidth, boxHeight, Name: name,
            Nodes: nodes.Select(n => n with { X = n.X - left, Y = n.Y - top }).ToArray(), PathClosed: closed,
            FillColor: fill, StrokeColor: stroke, StrokeWidth: stroke == null ? 0 : width, SourceWidth: boxWidth, SourceHeight: boxHeight);
    }

    /// <summary>The nearest point on the path to (<paramref name="x"/>, <paramref name="y"/>): which segment, how far along it (0..1) and the distance.</summary>
    public static (int Segment, double T, double Distance) Nearest(PathNode[] nodes, bool closed, double x, double y)
    {
        var best = (Segment: -1, T: 0.0, Distance: double.MaxValue);
        var segments = SegmentCount(nodes, closed);
        for (var s = 0; s < segments; s++)
        {
            var a = nodes[s];
            var b = nodes[(s + 1) % nodes.Length];
            const int Samples = 40;
            for (var i = 0; i <= Samples; i++)
            {
                var t = i / (double)Samples;
                var p = Cubic((a.X, a.Y), Out(a), In(b), (b.X, b.Y), t);
                var d = Dist(p, (x, y));
                if (d < best.Distance) best = (s, t, d);
            }
        }
        return best;
    }

    /// <summary>Adds a node on <paramref name="segment"/> at <paramref name="t"/> without changing the curve (de Casteljau split).</summary>
    public static PathNode[] InsertNode(PathNode[] nodes, bool closed, int segment, double t)
    {
        var a = nodes[segment];
        var bIndex = (segment + 1) % nodes.Length;
        var b = nodes[bIndex];
        (double X, double Y) Lerp((double X, double Y) p, (double X, double Y) q) => (p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t);
        var p0 = (a.X, a.Y);
        var p1 = Out(a);
        var p2 = In(b);
        var p3 = (b.X, b.Y);
        var q0 = Lerp(p0, p1); var q1 = Lerp(p1, p2); var q2 = Lerp(p2, p3);
        var r0 = Lerp(q0, q1); var r1 = Lerp(q1, q2);
        var mid = Lerp(r0, r1);
        var list = nodes.ToList();
        var newA = a with { OutX = q0.X - a.X, OutY = q0.Y - a.Y };
        var newB = b with { InX = q2.X - b.X, InY = q2.Y - b.Y };
        var inserted = new PathNode(mid.X, mid.Y, r0.X - mid.X, r0.Y - mid.Y, r1.X - mid.X, r1.Y - mid.Y);
        list[segment] = newA;
        list[bIndex] = newB;
        // The new node goes between a and b: at the end when the closing segment was split.
        if (bIndex == 0) list.Add(inserted); else list.Insert(segment + 1, inserted);
        return list.ToArray();
    }

    /// <summary>Removes a node (keeping at least two, or three on a closed path).</summary>
    public static PathNode[] RemoveNode(PathNode[] nodes, bool closed, int index)
    {
        if (nodes.Length <= (closed ? 3 : 2) || index < 0 || index >= nodes.Length) return nodes;
        return nodes.Where((_, i) => i != index).ToArray();
    }

    /// <summary>Gives a node smooth handles along the line between its neighbours (a corner node has none).</summary>
    public static PathNode[] SetSmooth(PathNode[] nodes, bool closed, int index, bool smooth)
    {
        var node = nodes[index];
        if (!smooth) return Replace(nodes, index, node with { InX = 0, InY = 0, OutX = 0, OutY = 0 });
        var prev = index > 0 ? nodes[index - 1] : closed ? nodes[^1] : null;
        var next = index < nodes.Length - 1 ? nodes[index + 1] : closed ? nodes[0] : null;
        if (prev == null && next == null) return nodes;
        var (dx, dy) = ((next ?? node).X - (prev ?? node).X, (next ?? node).Y - (prev ?? node).Y);
        var length = Math.Max(1e-9, Math.Sqrt(dx * dx + dy * dy));
        (dx, dy) = (dx / length, dy / length);
        var back = prev == null ? 0 : Dist((prev.X, prev.Y), (node.X, node.Y)) / 3;
        var forward = next == null ? 0 : Dist((next.X, next.Y), (node.X, node.Y)) / 3;
        return Replace(nodes, index, node with { InX = -dx * back, InY = -dy * back, OutX = dx * forward, OutY = dy * forward });
    }

    private static PathNode[] Replace(PathNode[] nodes, int index, PathNode node)
    {
        var copy = (PathNode[])nodes.Clone();
        copy[index] = node;
        return copy;
    }

    /// <summary>True when (<paramref name="x"/>, <paramref name="y"/>) is inside the filled area of a closed shape (even-odd).</summary>
    public static bool Contains(PathNode[] nodes, double x, double y)
    {
        var points = Flatten(nodes, closed: true);
        var inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            if ((points[i].Y > y) != (points[j].Y > y) && x < (points[j].X - points[i].X) * (y - points[i].Y) / (points[j].Y - points[i].Y) + points[i].X) inside = !inside;
        return inside;
    }
}
