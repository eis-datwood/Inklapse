using Inklapse.Core.Model;

namespace Inklapse.Core.Tools;

/// <summary>
/// Turns drawn strokes into a <see cref="ObjectKinds.Drawing"/> object and back. A drawing object keeps the strokes in its own space, so moving,
/// scaling and turning it never touches the points and it stays sharp at any size.
/// </summary>
public static class DrawingObjects
{
    /// <summary>
    /// Lifts the strokes into an object whose box is their bounds (grown by half of each line's width so thick lines are not clipped), clamped to the page.
    /// Returns null when there is nothing to lift.
    /// </summary>
    public static CanvasObject? Lift(IReadOnlyList<InkPoint[]> strokes, IReadOnlyList<InkStyle> styles, Guid id, double pageWidth, double pageHeight, string? name = null, string? group = null)
    {
        if (strokes.Count == 0 || strokes.Count != styles.Count) return null;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        for (var i = 0; i < strokes.Count; i++)
        {
            var pad = styles[i].Width / 2 + 1;
            foreach (var p in strokes[i])
            {
                minX = Math.Min(minX, p.X - pad); minY = Math.Min(minY, p.Y - pad);
                maxX = Math.Max(maxX, p.X + pad); maxY = Math.Max(maxY, p.Y + pad);
            }
        }
        if (minX > maxX) return null;
        minX = Math.Max(0, minX); minY = Math.Max(0, minY);
        maxX = Math.Min(pageWidth, maxX); maxY = Math.Min(pageHeight, maxY);
        var width = Math.Max(10, maxX - minX);
        var height = Math.Max(10, maxY - minY);
        // A box that would run off the page when grown to the minimum size is pulled back inside.
        minX = Math.Min(minX, pageWidth - width);
        minY = Math.Min(minY, pageHeight - height);
        return new CanvasObject(id, ObjectKinds.Drawing, minX, minY, width, height, Name: name, Group: group,
            Strokes: strokes.Select(stroke => stroke.Select(p => new InkPoint(p.X - minX, p.Y - minY)).ToArray()).ToArray(),
            Styles: styles.ToArray(), SourceWidth: width, SourceHeight: height);
    }

    /// <summary>Where a point of the object's own space lands on the page: scaled to the box, turned about the box centre, and placed.</summary>
    public static (double X, double Y) ToPage(CanvasObject item, double x, double y)
    {
        var px = item.X + x * item.Width / Math.Max(1e-9, item.SourceWidth);
        var py = item.Y + y * item.Height / Math.Max(1e-9, item.SourceHeight);
        if (item.Rotation == 0) return (px, py);
        var cx = item.X + item.Width / 2;
        var cy = item.Y + item.Height / 2;
        var angle = item.Rotation * Math.PI / 180;
        var dx = px - cx;
        var dy = py - cy;
        return (cx + dx * Math.Cos(angle) - dy * Math.Sin(angle), cy + dx * Math.Sin(angle) + dy * Math.Cos(angle));
    }

    /// <summary>Where a page point lands in the object's own space: the reverse of <see cref="ToPage"/>.</summary>
    public static (double X, double Y) ToLocal(CanvasObject item, double x, double y)
    {
        if (item.Rotation != 0)
        {
            var cx = item.X + item.Width / 2;
            var cy = item.Y + item.Height / 2;
            var angle = -item.Rotation * Math.PI / 180;
            var dx = x - cx;
            var dy = y - cy;
            (x, y) = (cx + dx * Math.Cos(angle) - dy * Math.Sin(angle), cy + dx * Math.Sin(angle) + dy * Math.Cos(angle));
        }
        return ((x - item.X) * item.SourceWidth / Math.Max(1e-9, item.Width), (y - item.Y) * item.SourceHeight / Math.Max(1e-9, item.Height));
    }

    /// <summary>The object's strokes as page points (for putting them back on the layer as ordinary strokes), with line widths scaled with the object.</summary>
    public static (InkPoint[][] Strokes, InkStyle[] Styles) ToStrokes(CanvasObject item)
    {
        if (item.Strokes == null || item.Styles == null) return (Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>());
        var scale = Math.Sqrt(item.Width / Math.Max(1e-9, item.SourceWidth) * (item.Height / Math.Max(1e-9, item.SourceHeight)));
        var strokes = item.Strokes.Select(stroke => stroke.Select(p => { var (x, y) = ToPage(item, p.X, p.Y); return new InkPoint(x, y); }).ToArray()).ToArray();
        var styles = item.Styles.Select(style => style with { Width = Math.Clamp(style.Width * scale, 0.5, 100) }).ToArray();
        return (strokes, styles);
    }
}
