using Avalonia.Controls;
using Avalonia.Input;
using Avalonia;
using Avalonia.Media;
using Inklapse.Core.Tools;
using Inklapse.Desktop.Export;
using SkiaSharp;
using Inklapse.Desktop.Rendering;

namespace Inklapse.Desktop.Views;

/// <summary>Copied strokes and objects as they were, with the size of the picture that went on the system clipboard alongside them.</summary>
public sealed record ItemsClipboard(InkPoint[][] Strokes, InkStyle[] Styles, CanvasObject[] Objects, int PreviewWidth, int PreviewHeight);

/// <summary>A copied piece of a drawing: a transparent PNG and where on the page it came from.</summary>
public sealed record RegionCopy(byte[] Png, int Width, int Height, Point Origin);

/// <summary>
/// The Marquee tools work on a region of the page, the way Photoshop's do: Copy lifts what the active layer shows inside it (as a PNG), Cut and
/// Delete clear it exactly along the edge, and Paste brings a copy back as an image object. A cut is an Erase mark, so it only clears what
/// the layer held at that moment and strokes drawn afterwards appear on top.
/// </summary>
public sealed partial class DrawingCanvas
{
    private const double MinCopySize = 10;
    private bool marqueeMoving;
    private Rect marqueeMoveFrom;

    // A type mask makes the region the shape of some text (kept here with its outline) instead of a rectangle or ellipse.
    private CanvasObject? marqueeText;
    private SKPath? marqueeTextPath;
    private Geometry? marqueeTextGeometry;

    public event Action<CanvasObject>? TypeMaskEditRequested;

    /// <summary>Raised when a selection appears, changes or goes away, so the options bar can show or hide its selection buttons.</summary>
    public event Action? RegionChanged;

    /// <summary>Raised for the selection commands that need the window (Cut and Copy use the system clipboard): "fill", "object", "moveobject", "cut", "copy", "delete", "deselect".</summary>
    public event Action<string>? RegionCommandRequested;

    public void RequestRegionCommand(string name) => RegionCommandRequested?.Invoke(name);

    public void NotifyRegionChanged() => RegionChanged?.Invoke();

    /// <summary>
    /// Turns what the layer shows inside the selection into a new image object (Photoshop's Layer via Copy, or via Cut with <paramref name="move"/>),
    /// so it shows in the Items list and can be selected, moved, grouped and deleted. The selection is then dropped and the new object is selected.
    /// </summary>
    public void MakeObjectFromRegion(bool move)
    {
        if (Active.Locked || !Active.Visible || CopyRegion() is not { } copy) return;
        if (move) ClearRegion("Move selection to object");
        AddImageAt(copy.Origin, copy.Png, copy.Width, copy.Height, keepSize: true, select: true, label: move ? "Move selection to object" : "Copy selection to object", switchTool: false);
        marqueeSelection = null;
        marqueeText = null;
        RegionChanged?.Invoke();
        InvalidateVisual();
    }

    private readonly Dictionary<StandardCursorType, Cursor> cursors = new();
    private bool marqueeCursorSet;

    private Cursor CursorOfType(StandardCursorType type) => cursors.TryGetValue(type, out var cursor) ? cursor : cursors[type] = new Cursor(type);

    /// <summary>Over a handle: the rotate cursor, or a resize cursor pointing along that handle. Over the selection: the move cursor.</summary>
    private Cursor? MarqueeCursor(Point pointerPosition)
    {
        if (!RegionUsable || marqueeSelection is not { } region) return ItemHandleCursor(pointerPosition) ?? CursorOfType(StandardCursorType.Cross);
        var point = DocumentPoint(pointerPosition);
        foreach (var (index, at) in HandlePoints(region))
        {
            if (Math.Abs(at.X - point.X) * Scale > HandleHit || Math.Abs(at.Y - point.Y) * Scale > HandleHit) continue;
            if (index == RotateHandle) return CursorFactory.Rotate;
            if (marqueeText != null)
            {
                // The corner's direction from the centre picks the arrow, so a turned box gets turned arrows.
                var angle = Math.Atan2(at.Y - TextPivot.Y, at.X - TextPivot.X) * 180 / Math.PI;
                var sector = (int)(((Math.Round(angle / 45) % 8) + 8) % 8);
                return CursorOfType(sector switch
                {
                    0 or 4 => StandardCursorType.SizeWestEast, 2 or 6 => StandardCursorType.SizeNorthSouth,
                    1 or 5 => StandardCursorType.TopLeftCorner, _ => StandardCursorType.TopRightCorner
                });
            }
            return CursorOfType(index switch
            {
                0 or 4 => StandardCursorType.TopLeftCorner, 2 or 6 => StandardCursorType.TopRightCorner,
                1 or 5 => StandardCursorType.SizeNorthSouth, _ => StandardCursorType.SizeWestEast
            });
        }
        return PointGrabsRegion(point) ? CursorOfType(StandardCursorType.SizeAll) : CursorOfType(StandardCursorType.Cross);
    }

    /// <summary>Right-click on a selection: the commands that work on it.</summary>
    private bool TryShowRegionMenu(PointerPressedEventArgs e, Point position, PointerPointProperties properties)
    {
        if (IsPlaying || !MarqueeToolActive || !properties.IsRightButtonPressed || !RegionUsable || !PointGrabsRegion(DocumentPoint(position))) return false;
        var menu = new ContextMenu();
        void Add(string header, string command, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (_, _) => RequestRegionCommand(command);
            menu.Items.Add(item);
        }
        Add("Fill with foreground color", "fill", CanCopyRegion);
        Add("Copy to new object", "object", CanCopyRegion);
        Add("Move to new object", "moveobject", CanCopyRegion);
        menu.Items.Add(new Separator());
        Add("Cut", "cut");
        Add("Copy", "copy", CanCopyRegion);
        Add("Delete", "delete");
        menu.Items.Add(new Separator());
        Add("Deselect", "deselect");
        menu.Open(this);
        e.Handled = true;
        return true;
    }

    /// <summary>Font and size the Type Mask tools start with. Changing them also restyles the text selection that is showing.</summary>
    public double TypeMaskFontSize { get; private set; } = 48;
    public string TypeMaskFont { get; private set; } = "Arial";

    public void SetTypeMaskFont(string family, double size)
    {
        TypeMaskFont = family;
        TypeMaskFontSize = Math.Clamp(size, 6, 300);
        if (marqueeText is { } text && (text.FontFamily != TypeMaskFont || text.FontSize != TypeMaskFontSize))
        {
            // Resize about the top-left of the letters so the selection stays put.
            SetTextRegion(text with { FontFamily = TypeMaskFont, FontSize = TypeMaskFontSize });
            InvalidateVisual();
        }
    }

    public bool HasTextRegion => marqueeText != null && marqueeSelection.HasValue;

    // ---- Handles: drag to resize a rectangle or ellipse, or to scale the letters of a text selection ----

    private const double HandleHit = 12; // screen pixels
    private int marqueeHandle = -1;
    private bool marqueeResizing;
    private Rect marqueeResizeFrom;
    private CanvasObject? marqueeResizeText;

    private bool MarqueeToolActive => Tool is DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.TextMask or DrawingTool.VerticalTextMask;

    private const int RotateHandle = 8;
    private Rect marqueeResizeLocal;
    private bool marqueeRotateSnap;

    private Point TextPivot => marqueeLocal.Center;

    /// <summary>
    /// The handles in page units. A rectangle or ellipse gets eight (top-left, top, top-right, right, bottom-right, bottom, bottom-left, left). A
    /// text selection gets the four corners of its (possibly turned) box, plus a round handle above it that rotates.
    /// </summary>
    private IEnumerable<(int Index, Point At)> HandlePoints(Rect r)
    {
        if (marqueeText is { } text)
        {
            var local = marqueeLocal;
            var corners = new[] { local.TopLeft, local.TopRight, local.BottomRight, local.BottomLeft };
            for (var i = 0; i < 4; i++) yield return (i * 2, RotatePoint(corners[i], TextPivot, text.Rotation));
            var stem = 26 / Scale;
            yield return (RotateHandle, RotatePoint(new Point(local.Center.X, local.Top - stem), TextPivot, text.Rotation));
            yield break;
        }
        var points = new[] { r.TopLeft, new Point(r.Center.X, r.Top), r.TopRight, new Point(r.Right, r.Center.Y), r.BottomRight, new Point(r.Center.X, r.Bottom), r.BottomLeft, new Point(r.Left, r.Center.Y) };
        for (var i = 0; i < points.Length; i++) yield return (i, points[i]);
    }

    private void DrawRegionHandles(DrawingContext context, Rect page)
    {
        if (!MarqueeToolActive || !RegionUsable || marqueeSelection is not { } region) return;
        if (marqueePointer != null && !marqueeMoving && !marqueeResizing) return; // still drawing a new box
        Point Screen(Point at) => new(Math.Round(page.X + at.X * Scale), Math.Round(page.Y + at.Y * Scale));
        var pen = new Pen(Brushes.Black, 1);
        var handles = HandlePoints(region).ToList();
        if (marqueeText != null)
        {
            // The turned box and the stem to the rotate handle.
            var box = handles.Where(h => h.Index != RotateHandle).Select(h => Screen(h.At)).ToList();
            var line = new Pen(Brushes.White, 1);
            for (var i = 0; i < 4; i++) { context.DrawLine(line, box[i], box[(i + 1) % 4]); context.DrawLine(pen, box[i], box[(i + 1) % 4]); }
            var rotate = handles.First(h => h.Index == RotateHandle);
            var top = Screen(RotatePoint(new Point(marqueeLocal.Center.X, marqueeLocal.Top), TextPivot, marqueeText.Rotation));
            context.DrawLine(pen, top, Screen(rotate.At));
            context.DrawEllipse(Brushes.White, pen, Screen(rotate.At), 5, 5);
        }
        foreach (var (index, at) in handles)
        {
            if (index == RotateHandle) continue;
            var centre = Screen(at);
            context.DrawRectangle(Brushes.White, pen, new Rect(centre.X - 4.5, centre.Y - 4.5, 9, 9));
        }
    }

    private bool TryStartMarqueeResize(PointerPressedEventArgs e, Point documentPoint)
    {
        if (!RegionUsable || marqueeSelection is not { } region) return false;
        foreach (var (index, at) in HandlePoints(region))
        {
            if (Math.Abs(at.X - documentPoint.X) * Scale > HandleHit || Math.Abs(at.Y - documentPoint.Y) * Scale > HandleHit) continue;
            marqueeHandle = index;
            marqueeResizing = true;
            marqueeResizeFrom = region;
            marqueeResizeLocal = marqueeLocal;
            marqueeResizeText = marqueeText;
            marqueeRotateSnap = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            marqueeStart = documentPoint;
            marqueePointer = e.Pointer;
            e.Pointer.Capture(this);
            return true;
        }
        return false;
    }

    private void ResizeMarquee(Point point)
    {
        point = new Point(Math.Clamp(point.X, 0, DocumentWidth), Math.Clamp(point.Y, 0, DocumentHeight));
        var from = marqueeResizeFrom;
        if (marqueeResizeText is { } text)
        {
            var local = marqueeResizeLocal;
            var pivot = local.Center;
            if (marqueeHandle == RotateHandle)
            {
                // The round handle points away from the centre: turning it turns the letters (Shift steps by 15 degrees).
                var angle = Math.Atan2(point.Y - pivot.Y, point.X - pivot.X) * 180 / Math.PI + 90;
                if (marqueeRotateSnap) angle = Math.Round(angle / 15) * 15;
                angle = (angle % 360 + 540) % 360 - 180;
                SetTextRegion(text with { Rotation = angle });
                return;
            }
            // A corner scales the text about the opposite corner (the font size grows with the box), measured in the text's own turned frame.
            var corners = new[] { local.TopLeft, local.TopRight, local.BottomRight, local.BottomLeft };
            var anchor = corners[(marqueeHandle / 2 + 2) % 4];
            var inFrame = RotatePoint(point, pivot, -text.Rotation);
            var scale = Math.Max(Math.Abs(inFrame.X - anchor.X) / Math.Max(1, local.Width), Math.Abs(inFrame.Y - anchor.Y) / Math.Max(1, local.Height));
            var size = Math.Clamp(text.FontSize * scale, 6, 300);
            scale = size / text.FontSize;
            var scaled = text with
            {
                X = anchor.X + (text.X - anchor.X) * scale, Y = anchor.Y + (text.Y - anchor.Y) * scale,
                Width = text.Width * scale, Height = text.Height * scale, FontSize = size
            };
            // Turning happens about the new centre, so slide the result until the anchor corner is back where it was on the page.
            var newPivot = new Point(anchor.X + (pivot.X - anchor.X) * scale, anchor.Y + (pivot.Y - anchor.Y) * scale);
            var before = RotatePoint(anchor, pivot, text.Rotation);
            var after = RotatePoint(anchor, newPivot, text.Rotation);
            SetTextRegion(scaled with { X = scaled.X + before.X - after.X, Y = scaled.Y + before.Y - after.Y });
            return;
        }
        double left = from.Left, top = from.Top, right = from.Right, bottom = from.Bottom;
        if (marqueeHandle is 0 or 6 or 7) left = point.X;
        if (marqueeHandle is 2 or 3 or 4) right = point.X;
        if (marqueeHandle is 0 or 1 or 2) top = point.Y;
        if (marqueeHandle is 4 or 5 or 6) bottom = point.Y;
        marqueeSelection = new Rect(Math.Min(left, right), Math.Min(top, bottom), Math.Abs(right - left), Math.Abs(bottom - top));
    }

    /// <summary>One drag step of the marquee: resizing by a handle, moving the whole box, or drawing a new one.</summary>
    private void DragMarquee(Point point)
    {
        if (marqueeResizing) ResizeMarquee(point);
        else UpdateMarquee(marqueeMoving ? MovedMarquee(point) : RectangleBetween(marqueeStart, point));
    }

    private Rect marqueeLocal; // the letters' box before rotation; the region turns about its centre

    private void SetTextRegion(CanvasObject text)
    {
        marqueeTextPath?.Dispose();
        marqueeText = text;
        marqueeTextPath = TextShape.Outline(text);
        var local = TextShape.LocalBounds(text);
        marqueeLocal = new Rect(local.Left, local.Top, local.Width, local.Height);
        marqueeTextGeometry = marqueeTextPath.IsEmpty ? null : Geometry.Parse(marqueeTextPath.ToSvgPathData());
        var bounds = marqueeTextPath.Bounds;
        var left = Math.Max(0, bounds.Left);
        var top = Math.Max(0, bounds.Top);
        marqueeSelection = new Rect(left, top, Math.Max(0, Math.Min(DocumentWidth, bounds.Right) - left), Math.Max(0, Math.Min(DocumentHeight, bounds.Bottom) - top));
        marqueeEllipse = false;
    }

    /// <summary>Type Mask tools: click, type, and the letters become the selection (the Marquee tools can then move it, and Cut, Copy and Fill work on it).</summary>
    private void BeginTypeMask(Point point, bool vertical)
    {
        FinishStroke();
        var size = TypeMaskFontSize;
        var x = Math.Clamp(point.X, 0, DocumentWidth - 120);
        var y = Math.Clamp(point.Y, 0, DocumentHeight - 60);
        var draft = vertical
            ? new CanvasObject(Guid.NewGuid(), ObjectKinds.Text, Math.Clamp(point.X - 60, 0, DocumentWidth - 120), y, 120, Math.Min(360, DocumentHeight - y), "", TypeMaskFont, size, "#E03C3C", Vertical: true)
            : new CanvasObject(Guid.NewGuid(), ObjectKinds.Text, x, y, Math.Min(360, DocumentWidth - x), Math.Min(120, DocumentHeight - y), "", TypeMaskFont, size, "#E03C3C");
        TypeMaskEditRequested?.Invoke(draft);
    }

    /// <summary>Called by the text editor when typing for a type mask ends. Empty text leaves the selection as it was.</summary>
    public void CommitTypeMask(CanvasObject draft, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        SetTextRegion(draft with { Text = text.Length > 10_000 ? text[..10_000] : text });
        if (marqueeSelection is not { Width: > 0, Height: > 0 }) { marqueeSelection = null; marqueeText = null; }
        RegionChanged?.Invoke();
        InvalidateVisual();
    }

    private int shapeCounter;

    /// <summary>
    /// With Fill on, a finished closed shape gets its inside filled. The fill sits just beneath the shape's own outline, and the two share a
    /// group (Rectangle 1, Ellipse 2...) so they select and move together.
    /// </summary>
    private void AddShapeFill(List<Point> outline)
    {
        if (ShapeFill == null || Tool == DrawingTool.Line || outline.Count < 4 || strokes.Count == 0 || !ReferenceEquals(strokes[^1], outline)) return;
        var fill = FillImage.FromOutline(outline.Select(p => (p.X, p.Y)).ToList(), ShapeFill, 1, (int)DocumentWidth, (int)DocumentHeight);
        if (fill == null) return;
        var group = $"{ToolCatalog.Info(Tool).OptionsBarName.Replace(" Tool", "")} {++shapeCounter}";
        currentStyles[^1] = currentStyles[^1] with { Group = group };
        currentObjects.Add(fill with { Group = group, Name = "Fill", StackAfter = strokes.Count - 1 });
    }

    private SKPath RegionPath()
    {
        var path = new SKPath();
        if (marqueeText != null && marqueeTextPath != null) { path.AddPath(marqueeTextPath); return path; }
        if (marqueeSelection is not { } region) return path;
        var rect = new SKRect((float)region.X, (float)region.Y, (float)region.Right, (float)region.Bottom);
        if (marqueeEllipse) path.AddOval(rect); else path.AddRect(rect);
        return path;
    }

    /// <summary>Moves the marquee (and a text-shaped region's letters with it).</summary>
    private void UpdateMarquee(Rect rect)
    {
        if (marqueeText != null && marqueeSelection is { } old && (rect.X != old.X || rect.Y != old.Y))
            SetTextRegion(marqueeText with { X = marqueeText.X + rect.X - old.X, Y = marqueeText.Y + rect.Y - old.Y });
        else marqueeSelection = rect;
    }

    private void RegionBox(Rect region, out int x, out int y, out int width, out int height)
    {
        x = (int)Math.Floor(region.X);
        y = (int)Math.Floor(region.Y);
        width = Math.Min((int)DocumentWidth, (int)Math.Ceiling(region.Right)) - x;
        height = Math.Min((int)DocumentHeight, (int)Math.Ceiling(region.Bottom)) - y;
    }

    /// <summary>Fills the marquee (any shape) with the foreground colour as a new image object, like Photoshop's Fill Foreground Color.</summary>
    public void FillRegion()
    {
        if (!CanCopyRegion || marqueeSelection is not { } region || Active.Locked || !Active.Visible) return;
        RegionBox(region, out var x, out var y, out var width, out var height);
        if (width < MinCopySize || height < MinCopySize) return;
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var path = RegionPath();
            path.Transform(SKMatrix.CreateTranslation(-x, -y));
            using var paint = new SKPaint { IsAntialias = true, Color = SKColor.Parse(CurrentStyle.Color), Style = SKPaintStyle.Fill };
            canvas.DrawPath(path, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        AddImageAt(new Point(x, y), data.ToArray(), width, height, keepSize: true, select: false, label: "Fill selection");
    }

    /// <summary>A hairline white outline with a black dashed line marching along it, like Photoshop's selection edge.</summary>
    private void DrawMarchingAnts(DrawingContext context, Rect box, Rect page)
    {
        if (marqueeText != null)
        {
            // Letter shapes: draw the outline in page units, with pens that stay one screen pixel wide.
            if (marqueeTextGeometry != null)
                using (context.PushTransform(Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(page.X, page.Y)))
                {
                    var hair = 1 / Scale;
                    context.DrawGeometry(null, new Pen(Brushes.White, hair), marqueeTextGeometry);
                    context.DrawGeometry(null, new Pen(Brushes.Black, hair, new DashStyle(new[] { 4.0, 4.0 }, Environment.TickCount64 / 140 % 8)), marqueeTextGeometry);
                }
            Avalonia.Threading.DispatcherTimer.RunOnce(InvalidateVisual, TimeSpan.FromMilliseconds(140));
            return;
        }
        // Half a pixel in keeps one-pixel lines sharp.
        var rect = new Rect(Math.Round(box.X) + 0.5, Math.Round(box.Y) + 0.5, Math.Max(0, Math.Round(box.Width)), Math.Max(0, Math.Round(box.Height)));
        var white = new Pen(Brushes.White, 1);
        var phase = Environment.TickCount64 / 140 % 8; // about 7 steps a second, however often the canvas repaints
        var black = new Pen(Brushes.Black, 1, new DashStyle(new[] { 4.0, 4.0 }, phase));
        if (marqueeEllipse)
        {
            context.DrawEllipse(null, white, rect.Center, rect.Width / 2, rect.Height / 2);
            context.DrawEllipse(null, black, rect.Center, rect.Width / 2, rect.Height / 2);
        }
        else
        {
            context.DrawRectangle(null, white, rect);
            context.DrawRectangle(null, black, rect);
        }
        Avalonia.Threading.DispatcherTimer.RunOnce(InvalidateVisual, TimeSpan.FromMilliseconds(140));
    }

    private bool RegionUsable => marqueeSelection is { Width: >= 1, Height: >= 1 };

    /// <summary>The marquee, or null when there is none worth acting on.</summary>
    public Rect? MarqueeRegion => RegionUsable ? marqueeSelection : null;

    public bool CanCopyRegion => marqueeSelection is { } region && region.Width >= MinCopySize && region.Height >= MinCopySize;

    /// <summary>Selects the whole page.</summary>
    public void SelectAllRegion()
    {
        FinishStroke();
        marqueeEllipse = false;
        marqueeText = null;
        marqueeSelection = new Rect(0, 0, DocumentWidth, DocumentHeight);
        RegionChanged?.Invoke();
        InvalidateVisual();
    }

    private bool InsideRegion(Rect region, Point point)
    {
        if (marqueeText != null && marqueeTextPath != null) return marqueeTextPath.Contains((float)point.X, (float)point.Y);
        if (!marqueeEllipse) return region.Contains(point);
        var rx = region.Width / 2;
        var ry = region.Height / 2;
        if (rx <= 0 || ry <= 0) return false;
        var dx = (point.X - region.Center.X) / rx;
        var dy = (point.Y - region.Center.Y) / ry;
        return dx * dx + dy * dy <= 1;
    }

    /// <summary>What the active layer shows inside the marquee, as a transparent PNG cropped to it (an ellipse marquee is cut round).</summary>
    public RegionCopy? CopyRegion()
    {
        if (!CanCopyRegion || marqueeSelection is not { } region) return null;
        FinishStroke();
        RegionBox(region, out var x, out var y, out var width, out var height);
        if (width < 1 || height < 1) return null;

        var slot = Active.Shared ? 0 : SelectedFrame;
        var layer = ToProjectLayer(Active, new HashSet<int> { slot });
        using var page = new SKBitmap((int)DocumentWidth, (int)DocumentHeight);
        using (var pageCanvas = new SKCanvas(page))
            VideoExport.DrawLayerOnly(pageCanvas, layer, (int)DocumentWidth, (int)DocumentHeight, new[] { slot }, 1f, false);

        using var cropped = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(cropped))
        {
            canvas.Clear(SKColors.Transparent);
            if (marqueeEllipse || marqueeText != null)
            {
                using var shape = RegionPath();
                shape.Transform(SKMatrix.CreateTranslation(-x, -y));
                canvas.ClipPath(shape, SKClipOperation.Intersect, true);
            }
            canvas.DrawBitmap(page, -x, -y);
        }
        using var image = SKImage.FromBitmap(cropped);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new RegionCopy(data.ToArray(), width, height, new Point(x, y));
    }

    /// <summary>Clears the marquee on the active layer exactly along its edge, and removes whole items that lie inside it.</summary>
    public void DeleteMarqueeContents() => ClearRegion("Delete marquee contents");

    public void CutRegionContents() => ClearRegion("Cut marquee contents");

    private void ClearRegion(string label)
    {
        if (!RegionUsable || marqueeSelection is not { } region || Active.Locked || !Active.Visible) return;
        FinishStroke();
        var removedObjects = currentObjects.RemoveAll(item => !ObjectKinds.IsMark(item.Kind) &&
            new[] { new Point(item.X, item.Y), new Point(item.X + item.Width, item.Y), new Point(item.X, item.Y + item.Height), new Point(item.X + item.Width, item.Y + item.Height) }
                .All(corner => InsideRegion(region, corner)));
        var clearsStrokes = strokes.Count > 0;
        if (clearsStrokes && marqueeText is { } letters)
            currentObjects.Add(new CanvasObject(Guid.NewGuid(), ObjectKinds.Erase, 0, 0, DocumentWidth, DocumentHeight, letters.Text, letters.FontFamily, letters.FontSize,
                "#161923", Rotation: letters.Rotation, EraseRadius: 1, EraseHardness: 1, EraseAfterStrokes: strokes.Count, EraseShape: ObjectKinds.RegionText, Vertical: letters.Vertical,
                ErasePoints: ErasePath.Encode(new[] { (letters.X, letters.Y), (letters.X + letters.Width, letters.Y + letters.Height) })));
        else if (clearsStrokes)
            currentObjects.Add(new CanvasObject(Guid.NewGuid(), ObjectKinds.Erase, 0, 0, DocumentWidth, DocumentHeight, EraseRadius: 1, EraseHardness: 1,
                ErasePoints: ErasePath.Encode(new[] { (region.X, region.Y), (region.Right, region.Bottom) }), EraseAfterStrokes: strokes.Count,
                EraseShape: marqueeEllipse ? ObjectKinds.RegionEllipse : ObjectKinds.RegionRectangle));
        if (removedObjects == 0 && !clearsStrokes) return;
        SelectedObjectId = null;
        strokeGeometryCache.Clear(); stampCache.Clear();
        history.Record(label, Capture());
        Changed();
    }

    /// <summary>
    /// Copies the selected strokes and objects (Ctrl+C with the Select tool, or after "To object") as a picture trimmed to what they draw, in
    /// the order they sit in the layer. Pasting it brings back an image object.
    /// </summary>
    public RegionCopy? CopySelectedItems()
    {
        if (!HasItemSelection) return null;
        FinishStroke();
        var slot = Active.Shared ? 0 : SelectedFrame;
        var chosen = new List<InkPoint[]>();
        var styles = new List<InkStyle>();
        var chosenIndexes = new List<int>();
        for (var i = 0; i < strokes.Count; i++)
        {
            if (!selectedStrokes.Contains(strokes[i])) continue;
            chosen.Add(strokes[i].Select(p => new InkPoint(p.X, p.Y)).ToArray());
            styles.Add(currentStyles[i]);
            chosenIndexes.Add(i);
        }
        // Images and gradients remember how many strokes lie beneath them; count only the strokes being copied.
        var objects = currentObjects.Where(item => selectedObjects.Contains(item.Id))
            .Select(item => item with
            {
                StackAfter = item.Kind is ObjectKinds.Gradient or ObjectKinds.Image or ObjectKinds.Drawing or ObjectKinds.Shape && item.StackAfter is { } at && at != ObjectKinds.InFront
                    ? chosenIndexes.Count(index => index < at) : item.StackAfter
            }).ToArray();
        var layer = new ProjectLayer("copy", true, false, 1, false, new[]
        {
            new LayerContent(chosen.ToArray(), styles.Select(style => style with { Group = null, Name = null }).ToArray(),
                objects.Select(item => item with { Group = null, Name = null }).ToArray())
        });

        using var page = new SKBitmap((int)DocumentWidth, (int)DocumentHeight);
        using (var pageCanvas = new SKCanvas(page))
            VideoExport.DrawLayerOnly(pageCanvas, layer, (int)DocumentWidth, (int)DocumentHeight, new[] { 0 }, 1f, true);

        // Trim to what was drawn (at least 10 pixels each way, since a pasted image cannot be smaller).
        int minX = page.Width, minY = page.Height, maxX = -1, maxY = -1;
        for (var y = 0; y < page.Height; y++)
            for (var x = 0; x < page.Width; x++)
                if (page.GetPixel(x, y).Alpha > 0) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
        if (maxX < 0) return null;
        var width = Math.Max((int)MinCopySize, maxX - minX + 1);
        var height = Math.Max((int)MinCopySize, maxY - minY + 1);
        minX = Math.Clamp(minX, 0, page.Width - width);
        minY = Math.Clamp(minY, 0, page.Height - height);
        using var cropped = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(cropped))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(page, -minX, -minY);
        }
        using var image = SKImage.FromBitmap(cropped);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        // The real items travel too, so pasting (here, on another frame, or in another animation) brings back strokes and text as what they were.
        LastCopiedItems = new ItemsClipboard(chosen.ToArray(), styles.ToArray(), objects, width, height);
        return new RegionCopy(data.ToArray(), width, height, new Point(minX, minY));
    }

    /// <summary>The strokes and objects of the last <see cref="CopySelectedItems"/>, exactly as they were.</summary>
    public ItemsClipboard? LastCopiedItems { get; private set; }

    /// <summary>
    /// Pastes copied items as themselves: strokes stay strokes, text stays editable, images and gradients keep their settings. They land beside
    /// the originals when those are still here, or in the same place on another frame or in another animation, and end up selected.
    /// </summary>
    public bool PasteItems(ItemsClipboard clip)
    {
        if (Active.Locked || !Active.Visible || clip.Strokes.Length != clip.Styles.Length || clip.Strokes.Length + clip.Objects.Length == 0 ||
            clip.Strokes.Length + clip.Objects.Length > 5000) return false;
        FinishStroke();

        // Beside the originals when they are still on this drawing, so the copy does not hide them.
        bool SameStroke(InkPoint[] copied, List<Point> existing) =>
            copied.Length == existing.Count && copied.Length > 0 && copied[0].X == existing[0].X && copied[0].Y == existing[0].Y && copied[^1].X == existing[^1].X && copied[^1].Y == existing[^1].Y;
        var originalsHere = currentObjects.Any(item => clip.Objects.Any(copied => copied.Id == item.Id)) ||
            strokes.Any(existing => clip.Strokes.Any(copied => SameStroke(copied, existing)));
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var point in clip.Strokes.SelectMany(stroke => stroke))
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y)) return false;
            minX = Math.Min(minX, point.X); maxX = Math.Max(maxX, point.X); minY = Math.Min(minY, point.Y); maxY = Math.Max(maxY, point.Y);
        }
        foreach (var item in clip.Objects)
        {
            if (!double.IsFinite(item.X) || !double.IsFinite(item.Y) || !double.IsFinite(item.Width) || !double.IsFinite(item.Height) || item.Kind is not (ObjectKinds.Text or ObjectKinds.Image or ObjectKinds.Gradient)) return false;
            minX = Math.Min(minX, item.X); maxX = Math.Max(maxX, item.X + item.Width); minY = Math.Min(minY, item.Y); maxY = Math.Max(maxY, item.Y + item.Height);
        }
        var dx = originalsHere ? 24.0 : 0;
        var dy = originalsHere ? 24.0 : 0;
        dx = Math.Clamp(dx, -minX, DocumentWidth - maxX);
        dy = Math.Clamp(dy, -minY, DocumentHeight - maxY);

        // A pasted group gets its own name, so it does not merge into a group of the same name that is already here.
        var existingGroups = strokes.Select((_, i) => currentStyles[i].Group).Concat(currentObjects.Select(item => item.Group)).Where(group => !string.IsNullOrEmpty(group)).ToHashSet();
        var renamed = new Dictionary<string, string>();
        string? Regroup(string? group)
        {
            if (string.IsNullOrEmpty(group)) return null;
            if (renamed.TryGetValue(group, out var known)) return known;
            var name = group;
            for (var n = 2; existingGroups.Contains(name); n++) name = $"{group} {n}";
            existingGroups.Add(name);
            return renamed[group] = name;
        }

        ClearItemSelection();
        var strokesBefore = strokes.Count;
        for (var i = 0; i < clip.Strokes.Length; i++)
        {
            var stroke = clip.Strokes[i].Select(point => new Point(point.X + dx, point.Y + dy)).ToList();
            strokes.Add(stroke);
            currentStyles.Add(clip.Styles[i] with { Group = Regroup(clip.Styles[i].Group) });
            selectedStrokes.Add(stroke);
        }
        foreach (var item in clip.Objects)
        {
            var pasted = item with
            {
                Id = Guid.NewGuid(), X = item.X + dx, Y = item.Y + dy, Group = Regroup(item.Group),
                StackAfter = item.Kind is ObjectKinds.Gradient or ObjectKinds.Image or ObjectKinds.Drawing or ObjectKinds.Shape && item.StackAfter is { } at && at != ObjectKinds.InFront ? strokesBefore + at : item.StackAfter
            };
            currentObjects.Add(pasted);
            selectedObjects.Add(pasted.Id);
        }
        SyncPrimarySelection();
        strokeGeometryCache.Clear(); stampCache.Clear();
        history.Record("Paste items", Capture());
        Changed();
        return true;
    }

    /// <summary>Pastes a copy as an image object the size it was copied, centred in the marquee when there is one, else where it came from.</summary>
    public void PasteRegion(RegionCopy copy)
    {
        // Into the selection when there is one; otherwise just beside where it came from, so the copy does not hide the original.
        var position = new Point(copy.Origin.X + 24, copy.Origin.Y + 24);
        if (RegionUsable && marqueeSelection is { } region)
            position = new Point(region.Center.X - copy.Width / 2.0, region.Center.Y - copy.Height / 2.0);
        AddImageAt(position, copy.Png, copy.Width, copy.Height, keepSize: true);
    }

    /// <summary>
    /// Selects every stroke and object that lies completely inside the marquee, so they can be moved, grouped or deleted together. A group is
    /// taken only when all of its members are inside; a group the box only partly covers is left alone. Returns false when nothing qualified,
    /// and the marquee then stays as a plain region for Copy, Cut and Delete.
    /// </summary>
    private bool SelectItemsInRegion()
    {
        if (!RegionUsable || marqueeSelection is not { } region || LayerBlocksEditing()) return false;
        bool Inside(double x, double y, double width, double height) =>
            InsideRegion(region, new Point(x, y)) && InsideRegion(region, new Point(x + width, y)) &&
            InsideRegion(region, new Point(x, y + height)) && InsideRegion(region, new Point(x + width, y + height));

        var strokeInside = strokes.Select(stroke => stroke.Count > 0 && stroke.All(point => InsideRegion(region, point))).ToList();
        var objectInside = currentObjects.ToDictionary(item => item.Id, item => IsListable(item) && Inside(item.X, item.Y, item.Width, item.Height));

        // A group counts only when none of its members is outside the box.
        var partialGroups = new HashSet<string>();
        for (var i = 0; i < strokes.Count; i++)
            if (!strokeInside[i] && !string.IsNullOrEmpty(currentStyles[i].Group)) partialGroups.Add(currentStyles[i].Group!);
        foreach (var item in currentObjects)
            if (IsListable(item) && !objectInside[item.Id] && !string.IsNullOrEmpty(item.Group)) partialGroups.Add(item.Group!);

        ClearItemSelection();
        for (var i = 0; i < strokes.Count; i++)
            if (strokeInside[i] && !partialGroups.Contains(currentStyles[i].Group ?? "")) selectedStrokes.Add(strokes[i]);
        foreach (var item in currentObjects)
            if (objectInside[item.Id] && !partialGroups.Contains(item.Group ?? "")) selectedObjects.Add(item.Id);
        if (!HasItemSelection) return false;

        SyncPrimarySelection();
        marqueeSelection = null;
        Changed();
        return true;
    }

    // ---- Moving the marquee outline: dragging inside an existing marquee moves it rather than starting a new one (as in Photoshop) ----

    /// <summary>
    /// With items selected by a marquee, pressing inside their box drags them right away (the tool stays the Marquee). Returns false when the
    /// press is outside the selection, so a new marquee can start.
    /// </summary>
    private bool TryDragMarqueeItems(PointerPressedEventArgs e, Point position, Point documentPoint)
    {
        if (!HasItemSelection || LayerBlocksEditing()) return false;
        if (TryStartItemTransform(e, documentPoint)) return true;
        if (PointInSelectionBox(documentPoint)) { BeginItemDrag(e, documentPoint); return true; }
        if (SelectedObject is { } single && HitsObject(single, documentPoint))
        {
            BeginObjectDrag(e, position, documentPoint, single, false);
            return true;
        }
        return false;
    }

    /// <summary>True when a press at the point should grab the marquee to move it. Letter shapes are thin, so their whole box counts.</summary>
    private bool PointGrabsRegion(Point point) =>
        RegionUsable && marqueeSelection is { } region &&
        (marqueeText != null ? region.Inflate(6 / Scale).Contains(point) : InsideRegion(region, point));

    private bool TryStartMarqueeMove(Point documentPoint)
    {
        if (!PointGrabsRegion(documentPoint) || marqueeSelection is not { } region) return false;
        marqueeMoving = true;
        marqueeMoveFrom = region;
        return true;
    }

    private Rect MovedMarquee(Point documentPoint)
    {
        var x = Math.Clamp(marqueeMoveFrom.X + documentPoint.X - marqueeStart.X, 0, DocumentWidth - marqueeMoveFrom.Width);
        var y = Math.Clamp(marqueeMoveFrom.Y + documentPoint.Y - marqueeStart.Y, 0, DocumentHeight - marqueeMoveFrom.Height);
        return new Rect(x, y, marqueeMoveFrom.Width, marqueeMoveFrom.Height);
    }
}
