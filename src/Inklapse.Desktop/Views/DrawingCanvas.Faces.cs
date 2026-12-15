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
    private CanvasObject? FaceTarget(Point point)
    {
        var candidates = RiggableObjects.Where(item => !item.Hidden && item.SwapSet == null && item.Opacity > 0.01).ToList();
        if (candidates.LastOrDefault(item => HitsObject(item, point)) is { } hit) return hit;
        // Not directly over a part (for example the empty middle of an outline): hang from the nearest one within reach, so a face is not left loose.
        var reach = 60 / Scale;
        return candidates.Select(item => (Item: item, Distance: Distance(point, new Rect(item.X, item.Y, item.Width, item.Height))))
            .Where(pair => pair.Distance <= reach).OrderBy(pair => pair.Distance).Select(pair => pair.Item).FirstOrDefault();
    }

    private static double Distance(Point point, Rect rect)
    {
        var dx = Math.Max(Math.Max(rect.X - point.X, 0), point.X - rect.Right);
        var dy = Math.Max(Math.Max(rect.Y - point.Y, 0), point.Y - rect.Bottom);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private CanvasObject[] FacePreview(FaceSet set, Point point, CanvasObject? target)
    {
        var width = target != null ? target.Width * set.RelativeWidth : DocumentWidth / 3 * set.RelativeWidth;
        var line = set.Pair ? (target != null ? target.X + target.Width / 2 : DocumentWidth / 2) : point.X;
        // On a turned head the part snaps to where it belongs for that view; the pointer only chooses the height.
        if (set.View != FaceViews.Front && target != null)
        {
            var centre = target.X + target.Width / 2 + set.Shift * target.Width;
            return FaceParts.PlaceAt(set, width, set.Pair ? centre - target.Width * set.FromCentreX : centre, point.Y, centre, target.Id, target.Group, PlacingVariant);
        }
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

    /// <summary>Adds a plain head (a skin-toned oval named "Head", "Head 2"...) for faces to be placed on, and selects it.</summary>
    public string AddHead(string shapeName = "Adult")
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        FinishStroke();
        var count = currentObjects.Count(item => item.Name != null && (item.Name == "Head" || item.Name.StartsWith("Head ", StringComparison.Ordinal)) && item.SwapSet == null);
        var name = count == 0 ? "Head" : $"Head {count + 1}";
        var centreX = DocumentWidth * (count == 0 ? 0.5 : count % 2 == 1 ? 0.28 : 0.72);
        // Sized so hair above and a neck below still fit on the page.
        var head = BuildHead(HeadShapes.Find(shapeName), name, centreX, DocumentHeight * 0.2, DocumentHeight * 0.5);
        if (head == null) return "Could not add a head.";
        currentObjects.Add(head);
        AddNeck(head, shapeName);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        SelectedObjectId = head.Id;
        selectedObjects.Add(head.Id);
        Tool = DrawingTool.NodeEdit;
        history.Record("Add head", Capture());
        Changed();
        return $"Added \"{name}\" with a neck (select the neck in Parts to change or delete it). Drag its points to reshape it (double-click the outline to add a point, right-click a point to remove it). When it looks right, pick a face part and click on the head to place it; press V to move the head instead. Double-click any shape later to edit its points again.";
    }

    /// <summary>A head shape as an object: its outline scaled to <paramref name="headHeight"/> tall (and the shape's width), centred on <paramref name="centreX"/> with its top at <paramref name="top"/>.</summary>
    private CanvasObject? BuildHead(HeadShape shape, string name, double centreX, double top, double headHeight)
    {
        var headWidth = headHeight / shape.Aspect;
        var left = centreX - headWidth / 2;
        PathNode Place(PathNode n) => new(left + n.X * headWidth / 100, top + n.Y * headHeight / 100, n.InX * headWidth / 100, n.InY * headHeight / 100, n.OutX * headWidth / 100, n.OutY * headHeight / 100);
        var head = BezierShapes.Lift(shape.Nodes.Select(Place).ToArray(), true, shape.Fill, "#27304A", 3, Guid.NewGuid(), DocumentWidth, DocumentHeight, name);
        if (head == null || shape.Shading == null) return head;
        // The shading is drawn in the same 100-unit box as the outline, so it is placed the same way, then made relative to the head object.
        return head with
        {
            Layers = shape.Shading.Select(layer => layer with { Nodes = layer.Nodes.Select(Place).Select(n => n with { X = n.X - head.X, Y = n.Y - head.Y }).ToArray() }).ToArray()
        };
    }

    /// <summary>Hangs a neck from a new head, in the head's skin color and the right place for the view the head is drawn in (animal heads have none).</summary>
    private void AddNeck(CanvasObject head, string shapeName)
    {
        if (shapeName is "Cat" or "Dog") return;
        var view = FaceViews.All.Skip(1).FirstOrDefault(candidate => shapeName.EndsWith(" " + candidate, StringComparison.Ordinal)) ?? FaceViews.Front;
        if (FaceParts.Find("Neck", "Shared", view) is not { } set) return;
        var centre = head.X + head.Width / 2 + set.Shift * head.Width;
        var parts = FaceParts.PlaceAt(set, head.Width * set.RelativeWidth, centre, head.Y + head.Height * set.AtY, centre, head.Id, head.Group)
            .Select(part => part with { FillColor = head.FillColor }).ToArray();
        InsertFaceParts(set, parts, head);
    }

    private CanvasObject[] NumberedAgainstExisting(CanvasObject[] parts)
    {
        var used = currentObjects.Select(item => item.SwapSet).Where(name => name != null).ToHashSet();
        var anchorNames = currentObjects.Where(item => item.Hidden).Select(item => item.Name).ToHashSet();
        var renames = new Dictionary<string, string>();
        foreach (var name in parts.Select(part => part.SwapSet).Where(name => name != null).Distinct())
        {
            if (!used.Contains(name)) continue;
            var n = 2;
            while (used.Contains($"{name} {n}")) n++;
            renames[name!] = $"{name} {n}";
        }
        if (renames.Count == 0) return parts;
        var suffix = renames.Values.First()[^1..];
        return parts.Select(part =>
        {
            if (part.SwapSet is { } swap && renames.TryGetValue(swap, out var renamed))
                return part with { SwapSet = renamed, Name = renamed + (part.Name!.Length > swap.Length ? part.Name[swap.Length..] : "") };
            if (part.Hidden && part.Name != null && anchorNames.Contains(part.Name)) return part with { Name = part.Name + " " + suffix };
            return part;
        }).ToArray();
    }

    /// <summary>Adds placed face parts to the frame: a second pair gets its own names, back hair and ears go in under the head, and anything else goes in under the fringe.</summary>
    private CanvasObject[] InsertFaceParts(FaceSet set, CanvasObject[] placed, CanvasObject? target)
    {
        // A second pair of the same feature keeps the first and gets its own names ("Eye L 2"), so the pairs never share a swap set.
        var parts = NumberedAgainstExisting(placed);
        // Hair, ears and necks that sit behind the head go in under it, so only what sticks out shows.
        var behindIndex = set.Behind && target != null ? currentObjects.FindIndex(item => item.Id == target.Id) : -1;
        // Front hair (the fringe) always stays above the face, so a feature placed after it goes in under it.
        var underFringe = !set.Behind && set.Name != "Fringe" && target != null
            ? currentObjects.FindIndex(item => item.SwapSet == "Fringe" && HeadOf(item) == target.Id) : -1;
        if (behindIndex >= 0) currentObjects.InsertRange(behindIndex, parts);
        else if (underFringe >= 0) currentObjects.InsertRange(underFringe, parts);
        else currentObjects.AddRange(parts);
        return parts;
    }

    private bool PlaceFaceAt(Point point)
    {
        if (PlacingFace is not { } set) return false;
        var target = FaceTarget(point);
        var parts = InsertFaceParts(set, FacePreview(set, point, target), target);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        // A pair is selected as one unit (its anchor), so dragging moves both; a single feature selects itself.
        var first = parts.FirstOrDefault(part => part.Hidden) ?? parts.First(part => !part.Hidden);
        SelectedObjectId = first.Id;
        selectedObjects.Add(first.Id);
        if (first.Hidden) SelectWithDescendants(first);
        // A single feature (a mouth) selects all its drawings, so resizing or moving it takes every drawing along, not just the visible one.
        else if (first.SwapSet != null) foreach (var mate in parts.Where(part => part.SwapSet == first.SwapSet)) selectedObjects.Add(mate.Id);
        Tool = DrawingTool.Select;
        history.Record($"Add {set.Name.ToLowerInvariant()} drawings", Capture());
        PlacingFace = null;
        Cursor = Cursor.Default;
        Changed();
        var onto = target == null ? "the page" : string.IsNullOrWhiteSpace(target.Name) ? target.Kind : target.Name;
        FacePlacementEnded?.Invoke($"Placed {FaceParts.Plural(set.Name).ToLowerInvariant()} on {onto}, linked to it" + (set.Pair ? " (both sides hang from \"" + FaceParts.Plural(set.Name) + "\")" : "") +
            "." + (set.Pair ? " Drag either one to move both; click empty canvas first to move just one." : " Drag it to move it.") + (set.Name is "Eye" or "Mouth" ? " To make it blink or talk, open the Animate tab in the Characters panel." : set.Swappable ? " To change the drawing, pick it in the Parts panel and click Show this one here." : " To use another style, delete it and place a different one."));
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
        // Say where it will hang, so there is no guessing which character it joins.
        var targetName = target == null ? null : string.IsNullOrWhiteSpace(target.Name) ? target.Kind : target.Name;
        var caption = new FormattedText(target == null ? "No part here: it will be placed loose on the page" : $"Joins \"{targetName}\"", System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI"), 14, Brushes.White);
        var captionAt = new Point(page.X + faceHover.X * Scale + 18, page.Y + faceHover.Y * Scale + 18);
        context.DrawRectangle(new SolidColorBrush(Color.Parse(target == null ? "#B3503A" : "#6258DC"), 0.95), null, new Rect(captionAt.X - 6, captionAt.Y - 3, caption.Width + 12, caption.Height + 6), 4, 4);
        context.DrawText(caption, captionAt);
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
