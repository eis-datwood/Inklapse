using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Tools;

namespace Inklapse.Desktop.Views;

/// <summary>Click-to-place for the starter face library: pick a feature, see it follow the pointer over the part it will hang from, click to drop it.</summary>
public sealed partial class DrawingCanvas
{
    private Point faceHover;
    private bool faceHovering;

    /// <summary>The feature being placed, or null.</summary>
    public FaceSet? PlacingFace { get; private set; }

    /// <summary>Raised after a feature is placed or placement is cancelled, with a line for the status area.</summary>
    public event Action<string>? FacePlacementEnded;

    /// <summary>Which drawing of the feature shows first when it is placed.</summary>
    public int PlacingVariant { get; private set; }

    public void BeginFacePlacement(FaceSet set, int variant = 0)
    {
        if (!CanEditItems || IsPlaying) return;
        FinishStroke();
        PlacingFace = set;
        PlacingVariant = Math.Clamp(variant, 0, set.Variants.Length - 1);
        faceHovering = false;
        Cursor = new Cursor(StandardCursorType.Cross);
        Focus();
        InvalidateVisual();
    }

    public void CancelFacePlacement(string? message = null)
    {
        if (PlacingFace == null) return;
        PlacingFace = null;
        Cursor = Cursor.Default;
        InvalidateVisual();
        FacePlacementEnded?.Invoke(message ?? "Cancelled.");
    }

    /// <summary>The part under the pointer that a feature would hang from: the topmost visible part that is not itself a swappable feature.</summary>
    private CanvasObject? FaceTarget(Point point) =>
        RiggableObjects.LastOrDefault(item => !item.Hidden && item.SwapSet == null && HitsObject(item, point));

    private CanvasObject[] FacePreview(FaceSet set, Point point, CanvasObject? target)
    {
        var width = target != null ? target.Width * set.RelativeWidth : DocumentWidth / 3 * set.RelativeWidth;
        var line = set.Pair ? (target != null ? target.X + target.Width / 2 : DocumentWidth / 2) : point.X;
        return FaceParts.PlaceAt(set, width, point.X, point.Y, line, target?.Id, target?.Group, PlacingVariant);
    }

    /// <summary>Selects a hidden anchor together with everything hanging from it, so dragging moves the whole group and the box wraps it.</summary>
    private void SelectWithDescendants(CanvasObject anchor)
    {
        selectedObjects.Add(anchor.Id);
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var item in currentObjects)
                if (item.Parent is { } parentId && selectedObjects.Contains(parentId) && selectedObjects.Add(item.Id)) grew = true;
        }
    }

    private bool PlaceFaceAt(Point point)
    {
        if (PlacingFace is not { } set) return false;
        var target = FaceTarget(point);
        var parts = FacePreview(set, point, target);
        // Placing the same feature on the same part again replaces the earlier one, instead of stacking a second pair on top.
        var replaced = false;
        var anchorName = FaceParts.Plural(set.Name);
        foreach (var old in currentObjects.Where(item => item.Hidden && item.Name == anchorName && item.Parent == target?.Id).ToList())
        {
            var doomed = new HashSet<Guid> { old.Id };
            for (var grew = true; grew;)
            {
                grew = false;
                foreach (var item in currentObjects)
                    if (item.Parent is { } parentId && doomed.Contains(parentId) && doomed.Add(item.Id)) grew = true;
            }
            currentObjects.RemoveAll(item => doomed.Contains(item.Id));
            replaced = true;
        }
        currentObjects.AddRange(parts);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        // A pair is selected as one unit (its anchor), so dragging moves both; a single feature selects itself.
        var first = parts.FirstOrDefault(part => part.Hidden) ?? parts.First(part => !part.Hidden);
        SelectedObjectId = first.Id;
        selectedObjects.Add(first.Id);
        if (first.Hidden) SelectWithDescendants(first);
        Tool = DrawingTool.Select;
        history.Record($"Add {set.Name.ToLowerInvariant()} drawings", Capture());
        PlacingFace = null;
        Cursor = Cursor.Default;
        Changed();
        var onto = target == null ? "the page" : string.IsNullOrWhiteSpace(target.Name) ? target.Kind : target.Name;
        FacePlacementEnded?.Invoke($"Placed {FaceParts.Plural(set.Name).ToLowerInvariant()} on {onto}, linked to it" + (set.Pair ? " (both sides hang from \"" + FaceParts.Plural(set.Name) + "\")" : "") +
            (replaced ? ". Replaced the earlier ones." : ".") + (set.Pair ? " Drag either one to move both; click empty canvas first to move just one." : " Drag it to move it.") + " To change the drawing, pick it in the Parts panel and click Show this one here.");
        return true;
    }

    private void UpdateFaceHover(PointerEventArgs e)
    {
        if (PlacingFace == null) return;
        var position = e.GetPosition(this);
        faceHovering = Page.Contains(position);
        faceHover = DocumentPoint(position);
        InvalidateVisual();
    }

    private void DrawFaceGhost(DrawingContext context, Rect page)
    {
        if (PlacingFace is not { } set || !faceHovering) return;
        var target = FaceTarget(faceHover);
        if (target != null) context.DrawRectangle(null, new Pen(Brush.Parse("#6258DC"), 2.5, dashStyle: DashStyle.Dash), ObjectRect(target, page).Inflate(2));
        foreach (var part in FacePreview(set, faceHover, target).Where(p => !p.Hidden && p.Opacity > 0.5 && p.Nodes != null))
        {
            var points = BezierShapes.Flatten(part.Nodes!, part.PathClosed);
            if (points.Count < 2) continue;
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(new Point(page.X + (part.X + points[0].X) * Scale, page.Y + (part.Y + points[0].Y) * Scale), part.FillColor != null);
                foreach (var p in points.Skip(1)) g.LineTo(new Point(page.X + (part.X + p.X) * Scale, page.Y + (part.Y + p.Y) * Scale));
                g.EndFigure(part.PathClosed);
            }
            var fill = part.FillColor == null ? null : new SolidColorBrush(Color.Parse(part.FillColor), 0.65);
            var pen = part.StrokeColor == null ? null : new Pen(new SolidColorBrush(Color.Parse(part.StrokeColor), 0.65), Math.Max(1, part.StrokeWidth * Scale), lineCap: PenLineCap.Round);
            context.DrawGeometry(fill, pen, geometry);
            foreach (var layer in part.Layers ?? Array.Empty<ShapeLayer>())
            {
                var layerPoints = BezierShapes.Flatten(layer.Nodes, layer.Closed);
                if (layerPoints.Count < 2) continue;
                var layerGeometry = new StreamGeometry();
                using (var g = layerGeometry.Open())
                {
                    g.BeginFigure(new Point(page.X + (part.X + layerPoints[0].X) * Scale, page.Y + (part.Y + layerPoints[0].Y) * Scale), layer.Fill != null);
                    foreach (var p in layerPoints.Skip(1)) g.LineTo(new Point(page.X + (part.X + p.X) * Scale, page.Y + (part.Y + p.Y) * Scale));
                    g.EndFigure(layer.Closed);
                }
                var layerFill = layer.Fill == null ? null : new SolidColorBrush(Color.Parse(layer.Fill), 0.65 * layer.Opacity);
                var layerPen = layer.Stroke == null ? null : new Pen(new SolidColorBrush(Color.Parse(layer.Stroke), 0.65 * layer.Opacity), Math.Max(1, layer.StrokeWidth * Scale), lineCap: PenLineCap.Round);
                context.DrawGeometry(layerFill, layerPen, layerGeometry);
            }
        }
    }
}
