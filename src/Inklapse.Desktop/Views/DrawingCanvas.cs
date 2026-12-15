using Inklapse.Core.Animation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop.Views;



/// <summary>A fixed-size drawing surface fitted to the available viewport.</summary>
public sealed partial class DrawingCanvas : Control
{
    private Cursor? arrowCursor;
    private Cursor? rotateCursor;
    private Cursor? resizeCursor;
    private Cursor? moveCursor;
    private const double DocumentWidth = 1280;
    private const double DocumentHeight = 720;
    private const double PencilWidth = 3;
    private sealed record Snapshot(List<CanvasLayer> Layers, int ActiveLayer, List<int> Durations, List<int> Starts, List<FrameExposure> ExtraExposures,
        int Selected, int SelectedExposure, List<bool> ExtendToEnd);

    /// <summary>
    /// One layer of the drawing. A shared layer has a single drawing shown on every frame; any other layer keeps a drawing
    /// per frame, in the same order as the timeline's frames.
    /// </summary>
    private sealed class CanvasLayer(string name, bool shared)
    {
        public string Name { get; set; } = name;
        public bool Visible { get; set; } = true;
        public bool Locked { get; set; }
        public double Opacity { get; set; } = 1;
        public string BlendMode { get; set; } = BlendModes.Normal;
        public bool Shared { get; } = shared;
        public List<List<List<Point>>> Strokes { get; set; } = new();
        public List<List<InkStyle>> Styles { get; set; } = new();
        public List<List<CanvasObject>> Objects { get; set; } = new();

        /// <summary>Which of this layer's drawings a frame shows: always the only one for a shared layer.</summary>
        public int Slot(int frame) => Shared ? 0 : frame;

        public static CanvasLayer Blank(string name, bool shared, int frameCount)
        {
            var layer = new CanvasLayer(name, shared);
            for (var i = 0; i < (shared ? 1 : frameCount); i++) layer.InsertSlot(i, new(), new(), new());
            return layer;
        }

        public void InsertSlot(int index, List<List<Point>> strokes, List<InkStyle> styles, List<CanvasObject> objects)
        {
            Strokes.Insert(index, strokes);
            Styles.Insert(index, styles);
            Objects.Insert(index, objects);
        }

        public void RemoveSlot(int index)
        {
            Strokes.RemoveAt(index);
            Styles.RemoveAt(index);
            Objects.RemoveAt(index);
        }

        public void MoveSlot(int from, int to)
        {
            var (strokes, styles, objects) = (Strokes[from], Styles[from], Objects[from]);
            RemoveSlot(from);
            InsertSlot(to, strokes, styles, objects);
        }

        /// <summary>An independent copy (the strokes themselves are never edited after they are finished, so they are shared).</summary>
        public CanvasLayer Clone() => new(Name, Shared)
        {
            Visible = Visible, Locked = Locked, Opacity = Opacity, BlendMode = BlendMode,
            Strokes = Strokes.Select(slot => new List<List<Point>>(slot)).ToList(),
            Styles = Styles.Select(slot => new List<InkStyle>(slot)).ToList(),
            Objects = Objects.Select(slot => new List<CanvasObject>(slot)).ToList()
        };
    }

    /// <summary>What the layers panel shows about a layer.</summary>
    public readonly record struct LayerView(string Name, bool Visible, bool Locked, double Opacity, bool Shared, string BlendMode, bool HasMask);

    private List<CanvasLayer> layers = new() { CanvasLayer.Blank(ProjectLayers.BackgroundName, true, 1), CanvasLayer.Blank(ProjectLayers.FirstLayerName, false, 1) };
    private int activeLayer = 1;
    private int lastDrawingLayer = 1;
    private List<int> durations = new() { 1 };
    private List<int> starts = new() { 0 };
    private List<FrameExposure> extraExposures = new();
    private List<bool> extendToEnd = new() { false };
    private CanvasLayer Active => layers[activeLayer];
    private int Slot => Active.Slot(SelectedFrame);

    /// <summary>True while a shared layer (the background, visible on every frame) is the one being edited.</summary>
    public bool EditBackground
    {
        get => Active.Shared;
        set
        {
            if (value == Active.Shared) return;
            if (value)
            {
                var shared = layers.FindIndex(layer => layer.Shared);
                if (shared < 0) { layers.Insert(0, CanvasLayer.Blank(ProjectLayers.BackgroundName, true, FrameCount)); activeLayer++; lastDrawingLayer++; shared = 0; }
                SetActiveLayer(shared);
            }
            else SetActiveLayer(layers.Count > lastDrawingLayer && !layers[lastDrawingLayer].Shared ? lastDrawingLayer : Math.Max(0, layers.FindIndex(layer => !layer.Shared)));
        }
    }
    private List<List<Point>> strokes { get => Active.Strokes[Slot]; set => Active.Strokes[Slot] = value; }
    private List<InkStyle> currentStyles { get => Active.Styles[Slot]; set => Active.Styles[Slot] = value; }
    private List<CanvasObject> currentObjects => Active.Objects[Slot];
    public int SelectedFrame { get; private set; }
    public int SelectedExposure { get; private set; }
    public int FrameCount => durations.Count;
    public int ExposureCount => FrameCount + extraExposures.Count;
    public bool CanDeleteSelectedExposure => extraExposures.Any(clip => clip.Frame == SelectedFrame);
    public int SelectedFrameDuration => GetExposure(SelectedExposure).Duration;
    public int SelectedExposureStart => GetExposure(SelectedExposure).Start;
    public int[] FrameDurations => durations.ToArray();
    public int[] FrameStarts => starts.ToArray();
    private FrameExposure[] RawExposures => Enumerable.Range(0, FrameCount).Select(i => new FrameExposure(i, starts[i], durations[i])).Concat(extraExposures).ToArray();
    private FrameExposure[] EffectiveExposures => PlaybackTiming.ExtendRows(RawExposures, extendToEnd.ToArray());
    public FrameExposure[] Exposures => EffectiveExposures.OrderBy(clip => clip.Frame).ToArray();
    public bool RowExtendsToEnd(int frame) => frame >= 0 && frame < FrameCount && extendToEnd[frame];
    public FrameExposure ExposureAt(int id) => GetExposure(id);
    public int TimelineRevision { get; private set; }
    public int PlaybackFrameIndex { get; set; } = 0;
    public int PlaybackTick { get; set; }
    public bool OnionSkin { get; set; } = true;
    public bool IsPlaying { get; set; }
    public InkStyle CurrentStyle { get; set; } = new("#161923", 3);
    public string GradientEndColor { get; set; } = "#FFFFFF";
    /// <summary>Colours of the Gradient tool, or null to blend from the foreground to the background colour.</summary>
    public string[]? GradientColors { get; set; }
    public string GradientType { get; set; } = "Linear";
    public IReadOnlyList<string> ActiveGradientColors => GradientColors ?? new[] { CurrentStyle.Color, GradientEndColor };
    public DrawingTool Tool { get; set; } = DrawingTool.Pencil;
    public double EraserRadius { get; set; } = 12;

    /// <summary>1 erases the whole circle cleanly; lower values shrink the erased core towards half the size.</summary>
    public double EraserHardness { get; set; } = 1;
    private Guid? selectedObjectId;
    /// <summary>The one selected object, or null. Setting it replaces the whole selection (strokes and other objects included).</summary>
    public Guid? SelectedObjectId
    {
        get => selectedObjectId;
        private set
        {
            selectedObjectId = value;
            selectedStrokes.Clear();
            selectedObjects.Clear();
            if (value is { } id) selectedObjects.Add(id);
        }
    }
    public CanvasObject? SelectedObject => SelectedObjectId is { } id ? currentObjects.FirstOrDefault(item => item.Id == id) : null;
    public int ObjectCount => currentObjects.Count;
    /// <summary>Where a screen position on the canvas falls on the page, kept inside it (used for dropped files).</summary>
    public Point DocumentPointAt(Point position)
    {
        var point = DocumentPoint(position);
        return new Point(Math.Clamp(point.X, 0, DocumentWidth), Math.Clamp(point.Y, 0, DocumentHeight));
    }

    public Point LastDocumentPoint { get; private set; } = new(320, 180);
    private Point shapeStart;

    /// <summary>Shape tools: the colour that fills a closed shape, or null for outline only; and the line type of the outline (null is solid).</summary>
    public string? ShapeFill { get; set; }
    public string? ShapeDash { get; set; }
    private Rect? marqueeSelection;
    private bool marqueeEllipse;
    private bool IsFreehand => Tool is DrawingTool.Pencil or DrawingTool.HardPencil or DrawingTool.MixerBrush;
    private IPointer? replacePointer;
    private bool replaceChanged;
    private Point marqueeStart;
    private IPointer? marqueePointer;
    private Point gradientStart;
    private Point? gradientEnd;
    private IPointer? gradientPointer;
    public bool HasMarqueeSelection => marqueeSelection.HasValue;
    public void ClearMarqueeSelection() { marqueeSelection = null; marqueeText = null; RegionChanged?.Invoke(); InvalidateVisual(); }
    private Snapshot Capture() => new(layers.Select(layer => layer.Clone()).ToList(), activeLayer, new List<int>(durations), new List<int>(starts),
        new List<FrameExposure>(extraExposures), SelectedFrame, SelectedExposure, new List<bool>(extendToEnd));
    private EditHistory<Snapshot> history = null!;

    private FrameExposure GetExposure(int id) => EffectiveExposures[id];

    private List<Point>? activeStroke;
    private IPointer? activePointer;
    private IPointer? eraserPointer;
    private Point eraserLastPoint;
    private bool eraserChanged;
    private string? eraseOnlyColor;
    private Point? eraserPreview;
    private IPointer? activeObjectPointer;
    private CanvasObject? objectBeforeDrag;
    private Point objectDragStart;
    private bool resizeObject;
    private int resizeCorner = -1;
    private bool rotateObject;
    private double zoomFactor = 1;
    private Vector panOffset;
    private IPointer? panPointer;
    private Point panStart;
    private Vector panStartOffset;
    private readonly Dictionary<Guid, Avalonia.Media.Imaging.Bitmap> imageCache = new();
    private readonly Dictionary<List<Point>, (int Count, InkStyle Style, List<Stamp> Stamps)> stampCache = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<List<Point>, (int Count, StreamGeometry Geometry)> strokeGeometryCache = new(ReferenceEqualityComparer.Instance);
    public event Action<string>? ColorSampled;
    public event Action<CanvasObject>? TextEditRequested;
    public void RequestSelectedTextEdit()
    {
        if (SelectedObject is { Kind: "Text" } text) TextEditRequested?.Invoke(text);
    }
    public event Action? ZoomChanged;
    public double ZoomFactor => zoomFactor;
    public double ViewScale => Scale;
    public Guid HiddenTextId { get; set; }
    public int PolygonSides { get; set; } = 5;
    /// <summary>Polygon tool: rounds the corners by this many document units.</summary>
    public double PolygonCornerRadius { get; set; }
    /// <summary>Polygon tool: 0 draws a plain polygon, otherwise a star whose inner points sit this percent closer to the centre.</summary>
    public double PolygonStarIndent { get; set; }
    /// <summary>Custom Shape tool: the name of the shape to draw (see <see cref="CustomShapes"/>).</summary>
    public string CustomShapeName { get; set; } = CustomShapes.Default;
    public Rect ViewRectFor(CanvasObject item) => ObjectRect(item, Page);

    public event Action? DrawingChanged;
    public bool CanUndo => activeStroke != null || history.CanUndo;
    public bool CanRedo => activeStroke == null && history.CanRedo;
    public string[] HistoryLabels => history.Labels;
    public int HistoryPosition => history.Position;
    public bool HasDrawing => strokes.Count > 0 || currentObjects.Any(item => !ObjectKinds.IsMark(item.Kind));
    public int StrokeCount => strokes.Count;

    public DrawingCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        history = new EditHistory<Snapshot>(Capture());
    }

    private double Scale => Math.Max(0.0001, Math.Min(Bounds.Width / DocumentWidth, Bounds.Height / DocumentHeight)) * zoomFactor;
    private Rect Page => new(
        (Bounds.Width - DocumentWidth * Scale) / 2 + Math.Clamp(panOffset.X, -Math.Max(0, (DocumentWidth * Scale - Bounds.Width) / 2), Math.Max(0, (DocumentWidth * Scale - Bounds.Width) / 2)),
        (Bounds.Height - DocumentHeight * Scale) / 2 + Math.Clamp(panOffset.Y, -Math.Max(0, (DocumentHeight * Scale - Bounds.Height) / 2), Math.Max(0, (DocumentHeight * Scale - Bounds.Height) / 2)),
        DocumentWidth * Scale, DocumentHeight * Scale);

    private void ClampPan()
    {
        var maxX = Math.Max(0, (DocumentWidth * Scale - Bounds.Width) / 2);
        var maxY = Math.Max(0, (DocumentHeight * Scale - Bounds.Height) / 2);
        panOffset = new Vector(Math.Clamp(panOffset.X, -maxX, maxX), Math.Clamp(panOffset.Y, -maxY, maxY));
    }

    public void ZoomAt(Point pointer, double wheelSteps)
    {
        if (!double.IsFinite(wheelSteps) || wheelSteps == 0 || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var before = DocumentPoint(pointer);
        var next = Math.Clamp(zoomFactor * Math.Pow(1.2, wheelSteps), 1, 12);
        if (Math.Abs(next - zoomFactor) < 0.0001) return;
        zoomFactor = next;
        if (zoomFactor == 1) panOffset = default;
        else
        {
            panOffset = new Vector(
                pointer.X - (Bounds.Width - DocumentWidth * Scale) / 2 - before.X * Scale,
                pointer.Y - (Bounds.Height - DocumentHeight * Scale) / 2 - before.Y * Scale);
            ClampPan();
        }
        InvalidateVisual();
        ZoomChanged?.Invoke();
    }

    public void ResetZoom()
    {
        if (zoomFactor == 1 && panOffset == default) return;
        zoomFactor = 1;
        panOffset = default;
        InvalidateVisual();
        ZoomChanged?.Invoke();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        ZoomAt(e.GetPosition(this), e.Delta.Y);
        e.Handled = true;
    }

    /// <summary>True for the tools that work on objects, which may be moved onto the pasteboard around the page.</summary>
    private bool PasteboardTool => Tool is DrawingTool.Select or DrawingTool.NodeEdit;

    private Point DocumentPoint(Point position) => PasteboardTool
        ? new(Math.Clamp((position.X - Page.X) / Scale, PasteboardMinX, PasteboardMaxX), Math.Clamp((position.Y - Page.Y) / Scale, PasteboardMinY, PasteboardMaxY))
        : new(Math.Clamp((position.X - Page.X) / Scale, 0, DocumentWidth), Math.Clamp((position.Y - Page.Y) / Scale, 0, DocumentHeight));

    /// <summary>Dims everything outside the page and outlines the page, so what is off-stage reads as such. Exports only ever contain the page.</summary>
    private void DrawOffPageShade(DrawingContext context, Rect page)
    {
        var view = new Rect(Bounds.Size);
        var shade = new SolidColorBrush(Color.Parse("#0F1115"), 0.62);
        context.FillRectangle(shade, new Rect(view.X, view.Y, view.Width, Math.Max(0, page.Y - view.Y)));
        context.FillRectangle(shade, new Rect(view.X, page.Bottom, view.Width, Math.Max(0, view.Bottom - page.Bottom)));
        context.FillRectangle(shade, new Rect(view.X, page.Y, Math.Max(0, page.X - view.X), page.Height));
        context.FillRectangle(shade, new Rect(page.Right, page.Y, Math.Max(0, view.Right - page.Right), page.Height));
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#FFFFFF"), 0.35), 1), page);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, Bounds.WithX(0).WithY(0));
        var page = Page;
        context.FillRectangle(Brushes.White, page);
        // Playing shows only the page. Editing also shows what sits on the pasteboard around it, dimmed.
        using (context.PushClip(IsPlaying ? page : new Rect(Bounds.Size)))
        {
            DrawLayers(context, page);
            if (!IsPlaying)
            {
                DrawOffPageShade(context, page);
                if (Tool is DrawingTool.Eraser or DrawingTool.BackgroundEraser && eraserPreview is { } preview)
                {
                    var radius = EraserRadius * Scale;
                    var centre = new Point(page.X + preview.X * Scale, page.Y + preview.Y * Scale);
                    context.DrawEllipse(null, new Pen(Brushes.White, 2), centre, radius, radius);
                    context.DrawEllipse(null, new Pen(Brushes.Black, 1), centre, radius, radius);
                    if (EraserHardness < 1)
                    {
                        var core = radius * EraserHardness;
                        context.DrawEllipse(null, new Pen(Brushes.Black, 1, DashStyle.Dash), centre, core, core);
                    }
                }
                if (Tool is DrawingTool.Pencil or DrawingTool.HardPencil or DrawingTool.MixerBrush or DrawingTool.ColorReplacement && eraserPreview is { } brushAt && CurrentStyle.Width * Scale >= 4)
                {
                    var brushCentre = new Point(page.X + brushAt.X * Scale, page.Y + brushAt.Y * Scale);
                    var brushRadius = CurrentStyle.Width * Scale / 2;
                    context.DrawEllipse(null, new Pen(Brushes.White, 2), brushCentre, brushRadius, brushRadius);
                    context.DrawEllipse(null, new Pen(Brushes.Black, 1), brushCentre, brushRadius, brushRadius);
                }
                DrawItemSelection(context, page);
                DrawGuides(context, page);
                DrawZoomBand(context);
                DrawPenPreview(context, page);
                DrawNodeEdit(context, page);
                DrawFaceGhost(context, page);
                if (SelectedObject is { } selected && selectedStrokes.Count == 0)
                {
                    var rect = ObjectRect(selected, page);
                    using (context.PushTransform(ObjectTransform(selected, rect)))
                    {
                        var pen = new Pen(Brush.Parse("#6258DC"), 2);
                        context.DrawRectangle(null, pen, rect);
                        foreach (var corner in new[] { rect.TopLeft, rect.TopRight, rect.BottomRight, rect.BottomLeft })
                        {
                            var grip = new Rect(corner.X - 6, corner.Y - 6, 12, 12);
                            context.FillRectangle(Brushes.White, grip);
                            context.DrawRectangle(null, pen, grip);
                        }
                        context.DrawLine(pen, new Point(rect.Center.X, rect.Top), new Point(rect.Center.X, rect.Top - 24));
                        context.DrawEllipse(Brushes.White, pen, new Point(rect.Center.X, rect.Top - 24), 6, 6);
                    }
                }
                if (gradientEnd is { } end)
                {
                    var gradientPreview = RectangleBetween(gradientStart, end);
                    if (gradientPreview.Width >= 1 && gradientPreview.Height >= 1)
                        context.FillRectangle(GradientBrushes.Create(ActiveGradientColors, GradientType), new Rect(page.X + gradientPreview.X * Scale, page.Y + gradientPreview.Y * Scale, gradientPreview.Width * Scale, gradientPreview.Height * Scale));
                }
                if (marqueeSelection is { } marquee)
                {
                    DrawMarchingAnts(context, new Rect(page.X + marquee.X * Scale, page.Y + marquee.Y * Scale, marquee.Width * Scale, marquee.Height * Scale), page);
                    DrawRegionHandles(context, page);
                }
            }
        }
    }

    private static Rect RectangleBetween(Point a, Point b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private Rect ObjectRect(CanvasObject item, Rect page) => new(page.X + item.X * Scale, page.Y + item.Y * Scale, item.Width * Scale, item.Height * Scale);
    private static Matrix ObjectTransform(CanvasObject item, Rect rect) => Matrix.CreateTranslation(-rect.Center.X, -rect.Center.Y) * Matrix.CreateRotation(item.Rotation * Math.PI / 180) * Matrix.CreateTranslation(rect.Center.X, rect.Center.Y);
    private static Point RotatePoint(Point point, Point center, double degrees)
    {
        var angle = degrees * Math.PI / 180;
        var x = point.X - center.X;
        var y = point.Y - center.Y;
        return new Point(center.X + x * Math.Cos(angle) - y * Math.Sin(angle), center.Y + x * Math.Sin(angle) + y * Math.Cos(angle));
    }
    private static Point ObjectCenter(CanvasObject item) => new(item.X + item.Width / 2, item.Y + item.Height / 2);
    private static int ResizeCorner(Rect rect, Point point)
    {
        var corners = new[] { rect.TopLeft, rect.TopRight, rect.BottomRight, rect.BottomLeft };
        for (var i = 0; i < corners.Length; i++)
            if (Math.Abs(point.X - corners[i].X) <= 14 && Math.Abs(point.Y - corners[i].Y) <= 14) return i;
        return -1;
    }
    private static bool HitsObject(CanvasObject item, Point point)
    {
        if (item.Hidden || item.Opacity <= 0.01) return false; // a hidden part, or a swap drawing that is not showing, cannot be clicked
        if (item.Kind == ObjectKinds.Fill || ObjectKinds.IsMark(item.Kind)) return false; // fills are not selectable (the Magic Eraser removes them); eraser marks are invisible
        var local = RotatePoint(point, ObjectCenter(item), -item.Rotation);
        return new Rect(item.X, item.Y, item.Width, item.Height).Contains(local);
    }

    /// <summary>Draws every visible layer bottom to top; onion-skin ghosts of the neighbouring frames go just above the shared layers beneath the first drawing layer.</summary>
    private void DrawLayers(DrawingContext context, Rect page)
    {
        var onionDrawn = false;
        var activeFrames = IsPlaying ? PlaybackTiming.ActiveFramesAt(PlaybackTick, Exposures).ToArray() : new[] { SelectedFrame };
        for (var layerIndex = 0; layerIndex < layers.Count; layerIndex++)
        {
            var layer = layers[layerIndex];
            if (!layer.Visible) continue;
            if (!layer.Shared && !onionDrawn)
            {
                onionDrawn = true;
                if (OnionSkin && !IsPlaying && !EditBackground) DrawOnionSkin(context, page);
            }
            if (layer.BlendMode != BlendModes.Normal || NeedsMask(layer, activeFrames))
            {
                DrawPicture(context, page, layer, layerIndex, activeFrames);
                continue;
            }
            using (EraseMasks.FadeGroup(context, layer.Opacity, page))
                foreach (var frame in layer.Shared ? new[] { 0 } : activeFrames)
                    DrawLayer(context, layer.Strokes[frame], layer.Styles[frame], layer.Objects[frame], page);
        }
    }

    private readonly LayerRasters rasters = new();

    private static bool NeedsMask(CanvasLayer layer, int[] frames) =>
        (layer.Shared ? new[] { 0 } : frames).Any(frame => layer.Objects[frame].Any(item => item.Kind == ObjectKinds.Mask));

    /// <summary>
    /// A layer that blends with what is beneath it, or has a mask, is drawn as a picture: made once, remade only when the layer's
    /// content, its fade or the zoom changes.
    /// </summary>
    private void DrawPicture(DrawingContext context, Rect page, CanvasLayer layer, int layerIndex, int[] frames)
    {
        var width = (int)Math.Clamp(Math.Ceiling(DocumentWidth * Scale / 320) * 320, 640, 2560);
        var height = (int)(width * DocumentHeight / DocumentWidth);
        var shown = layer.Shared ? new[] { 0 } : frames;
        var key = PictureKey(layer, shown, width);
        ProjectLayer Build() => ToProjectLayer(layer, shown.ToHashSet());
        if (EditingMask && layerIndex == activeLayer && NeedsMask(layer, frames))
        {
            var ghost = rasters.Get("ghost" + layerIndex, key, width, height, Build, shown, ignoreMask: true, DisplayTick);
            using (context.PushOpacity(0.3)) context.DrawImage(ghost, new Rect(ghost.Size), page);
        }
        var picture = rasters.Get("layer" + layerIndex, key, width, height, Build, shown, ignoreMask: false, DisplayTick);
        using (context.PushRenderOptions(new RenderOptions { BitmapBlendingMode = BlendMapping.ToAvalonia(layer.BlendMode) }))
            context.DrawImage(picture, new Rect(picture.Size), page);
    }

    /// <summary>A cheap fingerprint of everything that changes how a layer looks, so its picture is remade only when needed.</summary>
    private int PictureKey(CanvasLayer layer, int[] frames, int width)
    {
        var hash = new HashCode();
        hash.Add(width);
        hash.Add(layer.Opacity);
        foreach (var frame in frames)
        {
            var drawn = layer.Strokes[frame];
            hash.Add(frame);
            hash.Add(drawn.Count);
            if (drawn.Count > 0) { hash.Add(drawn[^1].Count); hash.Add(drawn[^1][^1]); }
            foreach (var style in layer.Styles[frame]) hash.Add(style);
            foreach (var item in layer.Objects[frame])
            {
                hash.Add(item.Id); hash.Add(item.X); hash.Add(item.Y); hash.Add(item.Width); hash.Add(item.Height); hash.Add(item.Rotation);
                hash.Add(item.Text); hash.Add(item.FontSize); hash.Add(item.Color); hash.Add(item.EndColor); hash.Add(item.GradientStops);
                hash.Add(item.Tweens != null || item.Parent != null ? DisplayTick : 0); hash.Add(item.Opacity); hash.Add(item.Parent);
                hash.Add(item.StackAfter); hash.Add(item.EraseAfterStrokes); hash.Add(item.EraseRadius); hash.Add(item.EraseHardness);
                hash.Add(item.ErasePoints?.Length); hash.Add(item.MaskReveal); hash.Add(item.PngBase64?.Length);
            }
        }
        return hash.ToHashCode();
    }

    /// <summary>The previous frame in red and the next in blue, behind the current frame's layers.</summary>
    private void DrawOnionSkin(DrawingContext context, Rect page)
    {
        foreach (var layer in layers.Where(layer => layer.Visible && !layer.Shared))
        {
            if (SelectedFrame > 0)
            {
                DrawStrokes(context, layer.Strokes[SelectedFrame - 1], layer.Styles[SelectedFrame - 1], page, new SolidColorBrush(Color.FromArgb(70, 220, 50, 70)));
                using (context.PushOpacity(0.25)) DrawObjects(context, layer.Objects[SelectedFrame - 1], page);
            }
            if (SelectedFrame + 1 < FrameCount)
            {
                DrawStrokes(context, layer.Strokes[SelectedFrame + 1], layer.Styles[SelectedFrame + 1], page, new SolidColorBrush(Color.FromArgb(70, 40, 110, 230)));
                using (context.PushOpacity(0.25)) DrawObjects(context, layer.Objects[SelectedFrame + 1], page);
            }
        }
    }

    /// <summary>
    /// Draws objects: the ones that sit at <paramref name="position"/> among the layer's <paramref name="strokeCount"/> strokes, or, without a
    /// position (onion skin), all of them except fills.
    /// </summary>
    private void DrawObjects(DrawingContext context, List<CanvasObject> items, Rect page, int strokeCount = 0, int? position = null)
    {
        foreach (var item in items)
        {
            if (ObjectKinds.IsMark(item.Kind) || item.Hidden) continue;
            if (position is { } at ? ObjectKinds.StackPosition(item, strokeCount) != at : item.Kind == ObjectKinds.Fill) continue;
            var rect = ObjectRect(item, page);
            // A shape clipped to its parent shows only where the parent's shape is, so shading and markings stay inside it.
            using var clip = (IDisposable?)(item.ClipToParent && ParentClip(items, item, page) is { } parentClip ? context.PushGeometryClip(parentClip) : null);
            using var transform = context.PushTransform(ObjectTransform(item, rect));
            // A drawing of a swap set that is hidden but the only thing selected is shown faintly, so you can see what you are editing.
            var ghost = item.Opacity < 0.05 && item.SwapSet != null && !IsPlaying && selectedObjects.Count == 1 && selectedObjects.Contains(item.Id);
            using var fade = context.PushOpacity(ghost ? 0.45 : Math.Clamp(item.Opacity, 0, 1));
            if (item.Kind is ObjectKinds.Image or ObjectKinds.Fill && item.PngBase64 != null)
            {
                if (!imageCache.TryGetValue(item.Id, out var image))
                {
                    using var stream = new MemoryStream(Convert.FromBase64String(item.PngBase64));
                    image = new Avalonia.Media.Imaging.Bitmap(stream);
                    imageCache[item.Id] = image;
                }
                context.DrawImage(image, rect);
            }
            else if (item.Kind == "Text" && item.Id == HiddenTextId) { }
            else if (item.Kind == "Text")
            {
                using (context.PushClip(rect))
                {
                    var typeface = new Typeface(new FontFamily(item.FontFamily));
                    var brush = Brush.Parse(item.Color);
                    if (item.Vertical)
                    {
                        foreach (var (glyph, centre, top) in TextLayout.VerticalGlyphs(item.Text, item.X + item.Width, item.Y, item.FontSize))
                        {
                            var formatted = new FormattedText(glyph, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, item.FontSize * Scale, brush);
                            context.DrawText(formatted, new Point(rect.X + (centre - item.X) * Scale - formatted.Width / 2, rect.Y + (top - item.Y) * Scale));
                        }
                    }
                    else
                        foreach (var (line, top) in TextLayout.Lines(item.Text, item.Y, item.FontSize))
                        {
                            var y = rect.Y + (top - item.Y) * Scale;
                            if (y > rect.Bottom) break;
                            var formatted = new FormattedText(line, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, item.FontSize * Scale, brush);
                            context.DrawText(formatted, new Point(rect.X, y));
                        }
                }
            }
            else if (item.Kind == "Gradient")
                context.FillRectangle(GradientBrushes.For(item), rect);
            else if (item.Kind == ObjectKinds.Drawing && item.Strokes != null && item.Styles != null && item.SourceWidth > 0 && item.SourceHeight > 0)
            {
                // The object's strokes live in their own space; scale that to the box and draw them with the normal stroke renderer.
                var (content, styles) = DrawingContent(item);
                var source = new Rect(0, 0, item.SourceWidth * Scale, item.SourceHeight * Scale);
                using (context.PushTransform(Matrix.CreateScale(item.Width / item.SourceWidth, item.Height / item.SourceHeight) * Matrix.CreateTranslation(rect.X, rect.Y)))
                    DrawStrokes(context, content, styles, source);
            }
            else if (item.Kind == ObjectKinds.Shape && item.Nodes != null && item.SourceWidth > 0 && item.SourceHeight > 0)
            {
                // The path lives in the object's own space; scale that to the box. The outline is scaled with it.
                var brush = item.FillColor != null ? Brush.Parse(item.FillColor) : null;
                var tapered = BezierShapes.IsTapered(item);
                var pen = item.StrokeColor != null && !tapered ? new Pen(Brush.Parse(item.StrokeColor), item.StrokeWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round) : null;
                using (context.PushTransform(Matrix.CreateScale(rect.Width / item.SourceWidth, rect.Height / item.SourceHeight) * Matrix.CreateTranslation(rect.X, rect.Y)))
                {
                    if (tapered) context.DrawGeometry(Brush.Parse(item.StrokeColor!), null, TaperGeometryOf(item));
                    else context.DrawGeometry(brush, pen, ShapeGeometryOf(item));
                    if (item.Layers != null)
                        foreach (var layer in item.Layers)
                        {
                            using (context.PushOpacity(layer.Opacity))
                                context.DrawGeometry(layer.Fill != null ? Brush.Parse(layer.Fill) : null,
                                    layer.Stroke != null ? new Pen(Brush.Parse(layer.Stroke), layer.StrokeWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round) : null, LayerGeometry(layer));
                        }
                }
            }
        }
    }

    /// <summary>The parent shape's outline in screen space, to clip a child to. Null when the parent is not a shape.</summary>
    private Geometry? ParentClip(List<CanvasObject> items, CanvasObject item, Rect page)
    {
        if (item.Parent is not { } parentId) return null;
        var parent = items.FirstOrDefault(other => other.Id == parentId);
        if (parent is not { Kind: ObjectKinds.Shape, Nodes: not null } || parent.SourceWidth <= 0 || parent.SourceHeight <= 0) return null;
        var rect = ObjectRect(parent, page);
        var matrix = Matrix.CreateScale(rect.Width / parent.SourceWidth, rect.Height / parent.SourceHeight) * Matrix.CreateTranslation(rect.X, rect.Y) * ObjectTransform(parent, rect);
        var geometry = ShapeGeometryOf(parent).Clone();
        geometry.Transform = new MatrixTransform(matrix);
        return geometry;
    }

    private readonly Dictionary<Guid, (PathNode[] Source, double Start, double End, double Width, StreamGeometry Geometry)> taperCache = new();

    /// <summary>The filled polygon of a tapered stroke, kept until its path or taper changes.</summary>
    private StreamGeometry TaperGeometryOf(CanvasObject item)
    {
        if (taperCache.TryGetValue(item.Id, out var cached) && ReferenceEquals(cached.Source, item.Nodes) && cached.Start == item.TaperStart && cached.End == item.TaperEnd && cached.Width == item.StrokeWidth) return cached.Geometry;
        if (taperCache.Count > 512) taperCache.Clear();
        var polygon = BezierShapes.TaperedStroke(item.Nodes!, item.StrokeWidth, item.TaperStart, item.TaperEnd);
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            if (polygon.Count > 0)
            {
                path.BeginFigure(new Point(polygon[0].X, polygon[0].Y), true);
                foreach (var p in polygon.Skip(1)) path.LineTo(new Point(p.X, p.Y));
            }
            else path.BeginFigure(new Point(0, 0), true);
            path.EndFigure(true);
        }
        taperCache[item.Id] = (item.Nodes!, item.TaperStart, item.TaperEnd, item.StrokeWidth, geometry);
        return geometry;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ShapeLayer, StreamGeometry> layerCache = new();

    /// <summary>The geometry of a shape layer, kept for as long as the layer exists.</summary>
    private StreamGeometry LayerGeometry(ShapeLayer layer) => layerCache.GetValue(layer, key =>
    {
        var geometry = new StreamGeometry();
        var nodes = key.Nodes;
        using var path = geometry.Open();
        path.BeginFigure(new Point(nodes[0].X, nodes[0].Y), true);
        for (var s = 0; s < BezierShapes.SegmentCount(nodes, key.Closed); s++)
        {
            var a = nodes[s];
            var b = nodes[(s + 1) % nodes.Length];
            if (a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0) path.LineTo(new Point(b.X, b.Y));
            else path.CubicBezierTo(new Point(a.X + a.OutX, a.Y + a.OutY), new Point(b.X + b.InX, b.Y + b.InY), new Point(b.X, b.Y));
        }
        path.EndFigure(key.Closed);
        return geometry;
    });

    private readonly Dictionary<Guid, (PathNode[] Source, bool Closed, StreamGeometry Geometry)> shapeCache = new();

    /// <summary>The Avalonia geometry for a shape object's path, kept until its nodes change.</summary>
    private StreamGeometry ShapeGeometryOf(CanvasObject item)
    {
        if (shapeCache.TryGetValue(item.Id, out var cached) && ReferenceEquals(cached.Source, item.Nodes) && cached.Closed == item.PathClosed) return cached.Geometry;
        if (shapeCache.Count > 512) shapeCache.Clear();
        var geometry = new StreamGeometry();
        var nodes = item.Nodes!;
        using (var path = geometry.Open())
        {
            // Always a fillable figure: whether it is filled is up to the brush, so switching Fill on later still works with this cached geometry.
            path.BeginFigure(new Point(nodes[0].X, nodes[0].Y), true);
            for (var s = 0; s < BezierShapes.SegmentCount(nodes, item.PathClosed); s++)
            {
                var a = nodes[s];
                var b = nodes[(s + 1) % nodes.Length];
                if (a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0) path.LineTo(new Point(b.X, b.Y));
                else path.CubicBezierTo(new Point(a.X + a.OutX, a.Y + a.OutY), new Point(b.X + b.InX, b.Y + b.InY), new Point(b.X, b.Y));
            }
            path.EndFigure(item.PathClosed);
        }
        shapeCache[item.Id] = (nodes, item.PathClosed, geometry);
        return geometry;
    }

    private readonly Dictionary<Guid, (InkPoint[][] Source, List<List<Point>> Strokes, List<InkStyle> Styles)> drawingCache = new();

    /// <summary>A drawing object's strokes in the form the stroke renderer takes, kept until the object's strokes change.</summary>
    private (List<List<Point>> Strokes, List<InkStyle> Styles) DrawingContent(CanvasObject item)
    {
        if (drawingCache.TryGetValue(item.Id, out var cached) && ReferenceEquals(cached.Source, item.Strokes)) return (cached.Strokes, cached.Styles);
        if (drawingCache.Count > 256) drawingCache.Clear();
        var strokes = item.Strokes!.Select(stroke => stroke.Select(p => new Point(p.X, p.Y)).ToList()).ToList();
        var styles = item.Styles!.ToList();
        drawingCache[item.Id] = (item.Strokes!, strokes, styles);
        return (strokes, styles);
    }

    /// <summary>The timeline tick the canvas shows: the playhead while playing, otherwise the start of the selected frame.</summary>
    private double DisplayTick => CurrentTick;

    /// <summary>The objects posed for the tick on show (tweens and parent motion applied); the list itself when nothing is animated.</summary>
    private List<CanvasObject> Posed(List<CanvasObject> items) =>
        items.Any(item => item.Tweens != null || item.Parent != null) ? ObjectAnimator.Pose(items, DisplayTick).ToList() : items;

    private const int EraseMaskWidth = 1920;

    /// <summary>
    /// Draws one layer bottom to top: objects behind everything, then the strokes (with eraser marks applied, see <see cref="EraseMasks"/>)
    /// and the objects that were added in between, then objects in front.
    /// </summary>
    private void DrawLayer(DrawingContext context, List<List<Point>> content, List<InkStyle> layerStyles, List<CanvasObject> items, Rect page)
    {
        items = Posed(items);
        var count = content.Count;
        var positions = ObjectStacking.Positions(items, count);
        DrawObjects(context, items, page, count, 0);
        EraseMasks.DrawLayer(context, items, count, page, EraseMaskWidth, (start, end) =>
            ObjectStacking.DrawRange(positions, start, end, (from, to) =>
            {
                var whole = from == 0 && to == count;
                DrawStrokes(context, whole ? content : content.GetRange(from, to - from), whole ? layerStyles : layerStyles.GetRange(from, to - from), page);
            }, at => DrawObjects(context, items, page, count, at)));
    }

    /// <summary>Dashed and dotted outlines: each side is spaced so a mark sits at every corner (see <see cref="DashPlanner"/>).</summary>
    private void DrawDashedStroke(DrawingContext context, List<Point> stroke, InkStyle style, IBrush brush, Rect page)
    {
        using (context.PushTransform(Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(page.X, page.Y)))
            foreach (var piece in DashPlanner.Plan(stroke.Select(p => (p.X, p.Y)).ToList(), style.Width, style.Dash!))
            {
                var geometry = new StreamGeometry();
                using (var path = geometry.Open())
                {
                    path.BeginFigure(new Point(piece.Points[0].X, piece.Points[0].Y), false);
                    for (var i = 1; i < piece.Points.Count; i++) path.LineTo(new Point(piece.Points[i].X, piece.Points[i].Y));
                    path.EndFigure(piece.Closed);
                }
                // Avalonia measures dashes in line widths.
                var dashes = new DashStyle(piece.Intervals.Select(length => length / style.Width).ToArray(), 0);
                context.DrawGeometry(null, new Pen(brush, style.Width, dashStyle: dashes, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geometry);
            }
    }

    private void DrawStrokes(DrawingContext context, List<List<Point>> content, List<InkStyle> strokeStyles, Rect page, IBrush? overrideBrush = null)
    {
            for (var strokeIndex = 0; strokeIndex < content.Count; strokeIndex++)
            {
                var stroke = content[strokeIndex];
                var style = strokeStyles[strokeIndex];
                var color = Color.Parse(style.Color);
                var brush = overrideBrush ?? new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * style.Opacity), color.R, color.G, color.B));
                var soft = overrideBrush == null && style.Hardness < 0.99;
                var coreWidth = 0.3 + 0.7 * style.Hardness;
                IBrush LayerBrush(double opacity) => new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * style.Opacity * opacity), color.R, color.G, color.B));
                Point View(Point p) => new(page.X + p.X * Scale, page.Y + p.Y * Scale);
                if (style.Brush != null && overrideBrush == null)
                {
                    if (ReferenceEquals(stroke, activeStroke) || !stampCache.TryGetValue(stroke, out var dabs) || dabs.Count != stroke.Count || dabs.Style != style)
                    {
                        dabs = (stroke.Count, style, BrushEngine.Generate(stroke.Select(p => (p.X, p.Y)).ToList(), style));
                        stampCache[stroke] = dabs;
                    }
                    BrushRenderer.Paint(context, dabs.Stamps, style, Scale, new Point(page.X, page.Y), page);
                    continue;
                }
                if (style.Dash != null && stroke.Count > 1 && style.Width > 0)
                {
                    DrawDashedStroke(context, stroke, style, brush, page);
                    continue;
                }
                if (stroke.Count == 1)
                {
                    if (soft)
                    {
                        context.DrawEllipse(LayerBrush(0.12), null, View(stroke[0]), style.Width * Scale / 2, style.Width * Scale / 2);
                        context.DrawEllipse(LayerBrush(0.25), null, View(stroke[0]), style.Width * Scale * 0.38, style.Width * Scale * 0.38);
                    }
                    context.DrawEllipse(soft ? LayerBrush(0.63) : brush, null, View(stroke[0]), style.Width * Scale * (soft ? coreWidth : 1) / 2, style.Width * Scale * (soft ? coreWidth : 1) / 2);
                }
                if (stroke.Count > 1)
                {
                    if (ReferenceEquals(stroke, activeStroke) || !strokeGeometryCache.TryGetValue(stroke, out var cached) || cached.Count != stroke.Count)
                    {
                        var geometry = new StreamGeometry();
                        using (var path = geometry.Open())
                        {
                            path.BeginFigure(stroke[0], false);
                            for (var i = 1; i < stroke.Count; i++) path.LineTo(stroke[i]);
                            path.EndFigure(false);
                        }
                        cached = (stroke.Count, geometry);
                        // The stroke being drawn is rewritten in place on every move (a shape keeps the same number of points), so it must never be cached.
                        if (!ReferenceEquals(stroke, activeStroke)) strokeGeometryCache[stroke] = cached;
                    }
                    using (context.PushTransform(Matrix.CreateScale(Scale, Scale) * Matrix.CreateTranslation(page.X, page.Y)))
                    {
                        if (soft)
                        {
                            context.DrawGeometry(null, new Pen(LayerBrush(0.12), style.Width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), cached.Geometry);
                            context.DrawGeometry(null, new Pen(LayerBrush(0.25), style.Width * 0.76, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), cached.Geometry);
                        }
                        context.DrawGeometry(null, new Pen(soft ? LayerBrush(0.63) : brush, style.Width * (soft ? coreWidth : 1), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), cached.Geometry);
                    }
                }
            }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var position = e.GetPosition(this);
        var properties = e.GetCurrentPoint(this).Properties;
        if (PlacingFace != null)
        {
            if (properties.IsLeftButtonPressed && Page.Contains(position)) PlaceFaceAt(DocumentPoint(position)); else CancelFacePlacement();
            e.Handled = true;
            return;
        }
        if (properties.IsRightButtonPressed && TryDeleteNodeAtPointer(position)) { e.Handled = true; return; }
        if (TryZoomOutClick(e, position, properties) || TryShowRegionMenu(e, position, properties) || TryShowItemMenu(e, position, properties) || TryShowImageMenu(e, position, properties) || TryStartPan(e, position, properties)) return;
        if (IsPlaying || activePointer != null || eraserPointer != null || !properties.IsLeftButtonPressed || !(Page.Contains(position) || (PasteboardTool && new Rect(Bounds.Size).Contains(position))))
            return;
        if (LayerBlocksEditing()) return;
        Focus();

        var documentPoint = DocumentPoint(position);
        LastDocumentPoint = documentPoint;
        if (!PressWithTool(e, position, documentPoint)) StartStroke(e, documentPoint);
        e.Handled = true;
    }

    /// <summary>A hidden or locked layer cannot be drawn on; tools that only look, pan or select a region still work.</summary>
    private bool LayerBlocksEditing() =>
        (Active.Locked || !Active.Visible) &&
        Tool is not (DrawingTool.Hand or DrawingTool.Zoom or DrawingTool.Eyedropper or DrawingTool.Marquee or DrawingTool.EllipticalMarquee or DrawingTool.TextMask or DrawingTool.VerticalTextMask);

    /// <summary>Right-clicking an image offers fill, reset rotation and delete.</summary>
    private bool TryShowImageMenu(PointerPressedEventArgs e, Point position, PointerPointProperties properties)
    {
        if (IsPlaying || !properties.IsRightButtonPressed || !Page.Contains(position)) return false;
        var point = DocumentPoint(position);
        var image = currentObjects.LastOrDefault(item => item.Kind == ObjectKinds.Image && HitsObject(item, point));
        if (image == null) return false;

        SelectedObjectId = image.Id;
        InvalidateVisual();
        var menu = new ContextMenu();
        foreach (var entry in ImageMenuEntries(image)) menu.Items.Add(entry);
        var delete = new MenuItem { Header = "Delete image" };
        delete.Click += (_, _) => DeleteSelectedObject();
        menu.Items.Add(delete);
        menu.Open(this);
        e.Handled = true;
        return true;
    }

    /// <summary>Image-only commands for a context menu: fill the frame and reset rotation.</summary>
    private List<MenuItem> ImageMenuEntries(CanvasObject image)
    {
        var fill = new MenuItem { Header = "Stretch image to fill frame" };
        fill.Click += (_, _) => UpdateSelectedObject(image with { X = 0, Y = 0, Width = DocumentWidth, Height = DocumentHeight, Rotation = 0 });
        var resetRotation = new MenuItem { Header = "Reset rotation", IsEnabled = image.Rotation != 0 };
        resetRotation.Click += (_, _) => UpdateSelectedObject(image with { Rotation = 0 });
        return new List<MenuItem> { fill, resetRotation };
    }

    /// <summary>Middle-drag (or left-drag with the Hand tool) pans a zoomed-in stage.</summary>
    private bool TryStartPan(PointerPressedEventArgs e, Point position, PointerPointProperties properties)
    {
        if (Tool == DrawingTool.Hand && e.ClickCount >= 2 && properties.IsLeftButtonPressed)
        {
            ResetZoom();
            e.Handled = true;
            return true;
        }
        var wantsPan = properties.IsMiddleButtonPressed || (Tool == DrawingTool.Hand && properties.IsLeftButtonPressed);
        if (zoomFactor <= 1 || panPointer != null || !wantsPan) return false;
        panPointer = e.Pointer;
        panStart = position;
        panStartOffset = panOffset;
        e.Pointer.Capture(this);
        e.Handled = true;
        return true;
    }

    /// <summary>Starts whatever the active tool does on press. Returns false for the drawing tools, which start a stroke instead.</summary>
    private bool PressWithTool(PointerPressedEventArgs e, Point position, Point documentPoint)
    {
        if (EditingMask && Tool is DrawingTool.Pencil or DrawingTool.HardPencil)
        {
            StartEraser(e, documentPoint, reveal: true);
            return true;
        }
        switch (Tool)
        {
            case DrawingTool.Hand:
                return true;
            case DrawingTool.Zoom:
                StartZoomDrag(e, position);
                return true;
            case DrawingTool.Eyedropper:
                if (SampleColor(documentPoint) is { } sampled) ColorSampled?.Invoke(sampled);
                return true;
            case DrawingTool.Marquee or DrawingTool.EllipticalMarquee:
                if (TryDragMarqueeItems(e, position, documentPoint) || TryStartMarqueeResize(e, documentPoint)) return true;
                if (marqueeText != null && e.ClickCount >= 2 && PointGrabsRegion(documentPoint)) { TypeMaskEditRequested?.Invoke(marqueeText); return true; }
                StartMarquee(e, documentPoint);
                return true;
            case DrawingTool.PaintBucket:
                PaintBucketFill(documentPoint, recolor: e.KeyModifiers.HasFlag(KeyModifiers.Alt));
                return true;
            case DrawingTool.Gradient:
                StartGradient(e, documentPoint);
                return true;
            case DrawingTool.ColorReplacement:
                replacePointer = e.Pointer;
                e.Pointer.Capture(this);
                replaceChanged = ReplaceColorAt(documentPoint);
                InvalidateVisual();
                return true;
            case DrawingTool.MagicEraser:
                MagicErase(documentPoint);
                return true;
            case DrawingTool.Eraser or DrawingTool.BackgroundEraser:
                StartEraser(e, documentPoint);
                return true;
            case DrawingTool.TextMask or DrawingTool.VerticalTextMask:
                if (TryStartMarqueeResize(e, documentPoint)) return true;
                // Double-clicking the text selection retypes it; pressing on it drags it, so it can be placed without switching tools.
                if (marqueeText != null && e.ClickCount >= 2 && PointGrabsRegion(documentPoint)) { TypeMaskEditRequested?.Invoke(marqueeText); return true; }
                if (marqueeText != null && PointGrabsRegion(documentPoint)) { StartMarquee(e, documentPoint); return true; }
                BeginTypeMask(documentPoint, Tool == DrawingTool.VerticalTextMask);
                return true;
            case DrawingTool.Pen:
                return PressPen(e, documentPoint);
            case DrawingTool.NodeEdit:
                return PressNodeEdit(e, position, documentPoint);
            case DrawingTool.Select or DrawingTool.Text or DrawingTool.VerticalText:
                PressObjectTool(e, position, documentPoint);
                return true;
            default:
                return false;
        }
    }

    private void StartMarquee(PointerPressedEventArgs e, Point documentPoint)
    {
        marqueeStart = documentPoint;
        marqueeMoving = (Tool == DrawingTool.EllipticalMarquee) == marqueeEllipse && TryStartMarqueeMove(documentPoint);
        if (!marqueeMoving)
        {
            // A new box drops any items an earlier one selected.
            if (HasItemSelection) { ClearItemSelection(); SyncPrimarySelection(); Changed(); }
            marqueeEllipse = Tool == DrawingTool.EllipticalMarquee;
            marqueeText = null;
            marqueeSelection = new Rect(documentPoint, documentPoint);
        }
        marqueePointer = e.Pointer;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    private void StartGradient(PointerPressedEventArgs e, Point documentPoint)
    {
        gradientStart = documentPoint;
        gradientEnd = documentPoint;
        gradientPointer = e.Pointer;
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    /// <summary>When on, the Pencil reveals and the Eraser hides the active layer through its mask, instead of drawing and erasing.</summary>
    public bool EditingMask { get; set; }

    public bool ActiveLayerHasMask => currentObjects.Any(item => item.Kind == ObjectKinds.Mask);

    private bool eraseIsMask;
    private bool eraseReveal;

    private void StartEraser(PointerPressedEventArgs e, Point documentPoint, bool reveal = false)
    {
        eraseIsMask = EditingMask && Tool != DrawingTool.BackgroundEraser;
        eraseReveal = reveal;
        eraserPreview = documentPoint;
        eraserPointer = e.Pointer;
        eraserLastPoint = documentPoint;
        // The Background Eraser only removes strokes of the colour it starts on.
        eraseOnlyColor = Tool == DrawingTool.BackgroundEraser ? SampleColor(documentPoint) ?? "" : null;
        if (Tool == DrawingTool.Eraser || reveal) BeginEraseMark(documentPoint);
        else eraserChanged = EraseAt(documentPoint, EraserRadius);
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    /// <summary>Move, Text and Image tools: select the object under the pointer, start a drag, edit text, or place something new.</summary>
    private void PressObjectTool(PointerPressedEventArgs e, Point position, Point documentPoint)
    {
        if (Tool == DrawingTool.Select && TryPressItems(e, position, documentPoint)) return;
        var selected = SelectedObject;
        var onRotationHandle = selected != null && IsOnRotationHandle(selected, documentPoint);
        var selectedRect = selected == null ? default : ObjectRect(selected, Page);
        var selectedCorner = selected == null ? -1 : ResizeCorner(selectedRect, RotatePoint(position, selectedRect.Center, -selected.Rotation));
        var hit = onRotationHandle || selectedCorner >= 0 ? selected : currentObjects.LastOrDefault(item => HitsObject(item, documentPoint));

        if (hit is { Kind: ObjectKinds.Text } text && e.ClickCount >= 2)
        {
            SelectedObjectId = text.Id;
            Changed();
            TextEditRequested?.Invoke(text);
        }
        else if (Tool is DrawingTool.Text or DrawingTool.VerticalText && hit?.Kind != ObjectKinds.Text) AddTextAt(documentPoint, Tool == DrawingTool.VerticalText);
        else
        {
            SelectedObjectId = hit?.Id;
            if (hit != null && Tool == DrawingTool.Select) BeginObjectDrag(e, position, documentPoint, hit, onRotationHandle);
            Changed();
        }
    }

    private bool IsOnRotationHandle(CanvasObject item, Point documentPoint)
    {
        var handle = RotationHandle(item);
        return Math.Sqrt(Math.Pow(documentPoint.X - handle.X, 2) + Math.Pow(documentPoint.Y - handle.Y, 2)) <= 12 / Scale;
    }

    /// <summary>Where the round rotation handle sits above an object, in document coordinates.</summary>
    private Point RotationHandle(CanvasObject item) =>
        RotatePoint(new Point(item.X + item.Width / 2, item.Y - 24 / Scale), ObjectCenter(item), item.Rotation);

    private void BeginObjectDrag(PointerPressedEventArgs e, Point position, Point documentPoint, CanvasObject hit, bool onRotationHandle)
    {
        activeObjectPointer = e.Pointer;
        objectBeforeDrag = hit;
        objectDragStart = documentPoint;
        var rect = ObjectRect(hit, Page);
        resizeCorner = onRotationHandle ? -1 : ResizeCorner(rect, RotatePoint(position, rect.Center, -hit.Rotation));
        resizeObject = resizeCorner >= 0;
        rotateObject = onRotationHandle;
        BuildSnapTargets(new HashSet<List<Point>>(), new HashSet<Guid> { hit.Id });
        e.Pointer.Capture(this);
    }

    private void StartStroke(PointerPressedEventArgs e, Point documentPoint)
    {
        shapeStart = documentPoint;
        activeStroke = new List<Point> { shapeStart };
        strokes.Add(activeStroke);
        currentStyles.Add(StrokeStyleForTool(documentPoint));
        activePointer = e.Pointer;
        e.Pointer.Capture(this);
        Changed();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        UpdateHoverFeedback(e);
        UpdateFaceHover(e);
        if (MovePan(e) || MoveReplace(e) || MovePen(e) || MoveNodeEdit(e) || MoveObjectDrag(e) || MoveItemDrag(e) || MoveEraser(e) || MoveZoomDrag(e) || MoveMarquee(e) || MoveGradient(e)) return;
        if (activeStroke == null || e.Pointer != activePointer) return;
        var point = DocumentPoint(e.GetPosition(this));
        if (IsFreehand)
        {
            if (activeStroke[^1] != point) activeStroke.Add(point);
        }
        else ReplaceShape(activeStroke, shapeStart, point);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <summary>Eraser outline and Move-tool cursor follow the pointer.</summary>
    private void UpdateHoverFeedback(PointerEventArgs e)
    {
        var pointerPosition = e.GetPosition(this);
        UpdatePenHover(e);
        // While something is being dragged (rotating, resizing, moving) the cursor stays as it was when the drag began.
        if ((activeObjectPointer != null || itemDragPointer != null || marqueePointer != null || zoomPointer != null || nodePointer != null || penPointer != null) && Tool is not (DrawingTool.Eraser or DrawingTool.BackgroundEraser)) return;
        // Brushes and erasers show a crosshair and the circle they paint or erase with, drawn at the pointer.
        if (Tool is DrawingTool.Eraser or DrawingTool.BackgroundEraser or DrawingTool.Pencil or DrawingTool.HardPencil or DrawingTool.MixerBrush or DrawingTool.ColorReplacement && !IsPlaying)
        {
            eraserPreview = Page.Contains(pointerPosition) ? DocumentPoint(pointerPosition) : null;
            // The tip's circle is the pointer, as in Photoshop; when it is too small to see, or off the page, a crosshair stands in.
            var tipDiameter = (Tool is DrawingTool.Eraser or DrawingTool.BackgroundEraser ? EraserRadius * 2 : CurrentStyle.Width) * Scale;
            Cursor = eraserPreview != null && tipDiameter >= 6 ? CursorFactory.Hidden : CursorOfType(StandardCursorType.Cross);
            marqueeCursorSet = true;
            InvalidateVisual();
        }
        else if (Tool == DrawingTool.Zoom && !IsPlaying) { Cursor = e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? CursorFactory.ZoomOut : CursorFactory.ZoomIn; marqueeCursorSet = true; }
        else if (MarqueeToolActive && !IsPlaying) { Cursor = MarqueeCursor(pointerPosition); marqueeCursorSet = true; }
        else if (Tool == DrawingTool.PaintBucket && !IsPlaying) { Cursor = CursorFactory.Bucket; marqueeCursorSet = true; }
        else if (Tool == DrawingTool.Pen && !IsPlaying) { Cursor = CursorFactory.PenNib; marqueeCursorSet = true; }
        else if (Tool == DrawingTool.NodeEdit && !IsPlaying) { Cursor = NodeEditCursor(pointerPosition) ?? CursorOfType(StandardCursorType.Arrow); marqueeCursorSet = true; }
        else if (!IsPlaying && ToolCursor() is { } toolCursor) { Cursor = toolCursor; marqueeCursorSet = true; }
        else if (marqueeCursorSet && Tool != DrawingTool.Select) { Cursor = null; marqueeCursorSet = false; }
        else if (Tool == DrawingTool.Select && !IsPlaying && ItemHandleCursor(pointerPosition) is { } handleCursor) Cursor = handleCursor;
        else if (Tool == DrawingTool.Select && !IsPlaying && SelectedObject is { } selected) Cursor = CursorOver(selected, pointerPosition);
        else if (Tool == DrawingTool.Select) Cursor = CursorFactory.Move;
    }

    /// <summary>The pointer each remaining tool shows, as in most drawing programs: a crosshair for shapes and gradients, a text bar for type, a dropper, a hand.</summary>
    private Cursor? ToolCursor() => Tool switch
    {
        DrawingTool.Gradient or DrawingTool.Rectangle or DrawingTool.RoundedRectangle or DrawingTool.Ellipse or DrawingTool.Polygon or DrawingTool.Line or DrawingTool.Star
            or DrawingTool.MagicEraser => CursorOfType(StandardCursorType.Cross),
        DrawingTool.Text or DrawingTool.VerticalText => CursorOfType(StandardCursorType.Ibeam),
        DrawingTool.Eyedropper => CursorFactory.Eyedropper,
        DrawingTool.Hand => panPointer != null ? CursorFactory.ClosedHand : CursorFactory.OpenHand,
        _ => null
    };

    private Cursor CursorOver(CanvasObject selected, Point pointerPosition)
    {
        var rect = ObjectRect(selected, Page);
        var documentPoint = DocumentPoint(pointerPosition);
        if (IsOnRotationHandle(selected, documentPoint)) return CursorFactory.Rotate;
        if (ResizeCorner(rect, RotatePoint(pointerPosition, rect.Center, -selected.Rotation)) >= 0) return resizeCursor ??= new Cursor(StandardCursorType.TopLeftCorner);
        return HitsObject(selected, documentPoint) ? moveCursor ??= new Cursor(StandardCursorType.SizeAll) : CursorFactory.Move;
    }

    private bool MovePan(PointerEventArgs e)
    {
        if (e.Pointer != panPointer) return false;
        panOffset = panStartOffset + (e.GetPosition(this) - panStart);
        ClampPan();
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool MoveObjectDrag(PointerEventArgs e)
    {
        if (e.Pointer != activeObjectPointer || objectBeforeDrag == null) return false;
        var delta = DocumentPoint(e.GetPosition(this)) - objectDragStart;
        var item = objectBeforeDrag;
        var snapping = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var keepAspect = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (rotateObject) ClearGuides();
        var proposed = rotateObject ? RotatedBy(item, DocumentPoint(e.GetPosition(this)))
            : resizeObject ? SnapResized(item, ResizedBy(item, delta, keepAspect), snapping && !keepAspect)
            : SnapMoved(MovedBy(item, delta), snapping);
        ReplaceObject(proposed);
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    /// <summary>Rotates an object so its handle follows the pointer.</summary>
    private CanvasObject RotatedBy(CanvasObject item, Point pointer)
    {
        var center = ObjectCenter(item);
        var startAngle = Math.Atan2(objectDragStart.Y - center.Y, objectDragStart.X - center.X);
        var angle = Math.Atan2(pointer.Y - center.Y, pointer.X - center.X);
        return item with { Rotation = Math.Round((item.Rotation + (angle - startAngle) * 180 / Math.PI + 360) % 360, 1) };
    }

    /// <summary>Drags one corner while the opposite corner stays put; Ctrl keeps the aspect ratio.</summary>
    private CanvasObject ResizedBy(CanvasObject item, Vector delta, bool keepAspect)
    {
        var localDelta = RotatePoint(new Point(delta.X, delta.Y), new Point(0, 0), -item.Rotation);
        var signX = resizeCorner is 1 or 2 ? 1 : -1;
        var signY = resizeCorner is 2 or 3 ? 1 : -1;
        var width = Math.Max(10, item.Width + signX * localDelta.X);
        var height = Math.Max(10, item.Height + signY * localDelta.Y);
        if (keepAspect)
        {
            var ratio = Math.Abs(localDelta.X / item.Width) >= Math.Abs(localDelta.Y / item.Height) ? width / item.Width : height / item.Height;
            ratio = Math.Max(ratio, Math.Max(10 / item.Width, 10 / item.Height));
            (width, height) = (item.Width * ratio, item.Height * ratio);
        }
        width = Math.Min(width, PasteboardMaxX - PasteboardMinX);
        height = Math.Min(height, PasteboardMaxY - PasteboardMinY);
        var anchorLocal = new Point(signX > 0 ? item.X : item.X + item.Width, signY > 0 ? item.Y : item.Y + item.Height);
        var anchor = RotatePoint(anchorLocal, ObjectCenter(item), item.Rotation);
        var offset = RotatePoint(new Point(-signX * width / 2, -signY * height / 2), new Point(0, 0), item.Rotation);
        var center = new Point(anchor.X - offset.X, anchor.Y - offset.Y);
        return item with
        {
            X = Math.Clamp(center.X - width / 2, PasteboardMinX, PasteboardMaxX - width),
            Y = Math.Clamp(center.Y - height / 2, PasteboardMinY, PasteboardMaxY - height),
            Width = width, Height = height
        };
    }

    private static CanvasObject MovedBy(CanvasObject item, Vector delta) => item with
    {
        X = Math.Clamp(item.X + delta.X, PasteboardMinX, PasteboardMaxX - item.Width),
        Y = Math.Clamp(item.Y + delta.Y, PasteboardMinY, PasteboardMaxY - item.Height)
    };

    /// <summary>The pasteboard: objects may sit up to two pages beyond each edge of the page (saved in the file, cropped on export).</summary>
    private static double PasteboardMinX => -ProjectValidator.PasteboardPages * DocumentWidth;
    private static double PasteboardMaxX => (ProjectValidator.PasteboardPages + 1) * DocumentWidth;
    private static double PasteboardMinY => -ProjectValidator.PasteboardPages * DocumentHeight;
    private static double PasteboardMaxY => (ProjectValidator.PasteboardPages + 1) * DocumentHeight;

    /// <summary>The style for a new stroke: Pencil is hard-edged, Mixer Brush picks up the colour it starts on.</summary>
    private InkStyle StrokeStyleForTool(Point start)
    {
        if (Tool == DrawingTool.HardPencil) return CurrentStyle with { Opacity = 1, Hardness = 1, Brush = null };
        if (!IsFreehand) return CurrentStyle with { Brush = null, Dash = ShapeDash };
        if (Tool != DrawingTool.MixerBrush || SampleColor(start) is not { } under) return CurrentStyle;
        var (r1, g1, b1) = HexColor.Parse(CurrentStyle.Color);
        var (r2, g2, b2) = HexColor.Parse(under);
        return CurrentStyle with { Color = HexColor.Format((byte)((r1 + r2) / 2), (byte)((g1 + g2) / 2), (byte)((b1 + b2) / 2)) };
    }

    /// <summary>Color Replacement: recolours strokes and text/gradient objects under the brush with the foreground colour.</summary>
    private bool ReplaceColorAt(Point point)
    {
        var color = CurrentStyle.Color;
        var reach = Math.Max(CurrentStyle.Width, 6) / 2;
        var changed = false;
        for (var i = 0; i < strokes.Count; i++)
        {
            if (currentStyles[i].Color == color || !strokes[i].Any(p => Math.Abs(p.X - point.X) <= reach && Math.Abs(p.Y - point.Y) <= reach)) continue;
            currentStyles[i] = currentStyles[i] with { Color = color };
            changed = true;
        }
        foreach (var item in currentObjects.Where(o => o.Kind is ObjectKinds.Text or ObjectKinds.Gradient && o.Color != color && HitsObject(o, point)).ToList())
        {
            ReplaceObject(item with { Color = color, EndColor = item.Kind == ObjectKinds.Gradient ? color : item.EndColor, GradientStops = null });
            changed = true;
        }
        return changed;
    }

    private bool MoveReplace(PointerEventArgs e)
    {
        if (e.Pointer != replacePointer) return false;
        replaceChanged |= ReplaceColorAt(DocumentPoint(e.GetPosition(this)));
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool ReleaseReplace(PointerReleasedEventArgs e)
    {
        if (e.Pointer != replacePointer) return false;
        replaceChanged |= ReplaceColorAt(DocumentPoint(e.GetPosition(this)));
        replacePointer = null;
        e.Pointer.Capture(null);
        if (replaceChanged) history.Record("Color replacement", Capture());
        replaceChanged = false;
        Changed();
        e.Handled = true;
        return true;
    }

    private bool MoveEraser(PointerEventArgs e)
    {
        if (e.Pointer != eraserPointer) return false;
        EraseAlong(DocumentPoint(e.GetPosition(this)));
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool MoveMarquee(PointerEventArgs e)
    {
        if (e.Pointer != marqueePointer) return false;
        DragMarquee(DocumentPoint(e.GetPosition(this)));
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool MoveGradient(PointerEventArgs e)
    {
        if (e.Pointer != gradientPointer) return false;
        gradientEnd = DocumentPoint(e.GetPosition(this));
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        eraserPreview = null;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (ReleasePan(e) || ReleaseReplace(e) || ReleasePen(e) || ReleaseNodeEdit(e) || ReleaseObjectDrag(e) || ReleaseItemDrag(e) || ReleaseEraser(e) || ReleaseZoomDrag(e) || ReleaseMarquee(e) || ReleaseGradient(e)) return;
        if (e.Pointer != activePointer || e.InitialPressMouseButton != MouseButton.Left) return;
        var point = DocumentPoint(e.GetPosition(this));
        if (activeStroke != null)
        {
            if (IsFreehand && activeStroke[^1] != point) activeStroke.Add(point);
            else if (!IsFreehand) { ReplaceShape(activeStroke, shapeStart, point); AddShapeFill(activeStroke); }
        }
        FinishStroke();
        Changed();
        e.Handled = true;
    }

    private bool ReleasePan(PointerReleasedEventArgs e)
    {
        if (e.Pointer != panPointer || (e.InitialPressMouseButton != MouseButton.Middle && Tool != DrawingTool.Hand)) return false;
        panPointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
        return true;
    }

    private bool ReleaseObjectDrag(PointerReleasedEventArgs e)
    {
        if (e.Pointer != activeObjectPointer) return false;
        FinishObjectDrag();
        e.Handled = true;
        return true;
    }

    private bool ReleaseEraser(PointerReleasedEventArgs e)
    {
        if (e.Pointer != eraserPointer) return false;
        EraseAlong(DocumentPoint(e.GetPosition(this)));
        FinishEraser();
        Changed();
        e.Handled = true;
        return true;
    }

    private bool ReleaseMarquee(PointerReleasedEventArgs e)
    {
        if (e.Pointer != marqueePointer) return false;
        var wasAdjusting = marqueeMoving || marqueeResizing;
        DragMarquee(DocumentPoint(e.GetPosition(this)));
        marqueeMoving = false;
        marqueeResizing = false;
        marqueeResizeText = null;
        marqueePointer = null;
        e.Pointer.Capture(null);
        if (!wasAdjusting) SelectItemsInRegion();
        else Changed();
        RegionChanged?.Invoke();
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    /// <summary>Finishing a gradient drag adds a gradient object covering the dragged rectangle (if it is big enough).</summary>
    private bool ReleaseGradient(PointerReleasedEventArgs e)
    {
        if (e.Pointer != gradientPointer) return false;
        var rect = RectangleBetween(gradientStart, DocumentPoint(e.GetPosition(this)));
        gradientPointer = null;
        gradientEnd = null;
        e.Pointer.Capture(null);
        if (rect.Width >= 10 && rect.Height >= 10) AddGradientObject(rect);
        else InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private void AddGradientObject(Rect rect)
    {
        var colors = ActiveGradientColors;
        var item = new CanvasObject(Guid.NewGuid(), ObjectKinds.Gradient, rect.X, rect.Y, rect.Width, rect.Height,
            Color: colors[0], EndColor: colors[^1], GradientType: GradientType, GradientStops: GradientCatalog.FormatStops(colors),
            StackAfter: strokes.Count);
        currentObjects.Add(item);
        SelectedObjectId = item.Id;
        history.Record("Add gradient", Capture());
        Changed();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (e.Pointer == panPointer) { panPointer = null; return; }
        if (e.Pointer == marqueePointer) marqueePointer = null;
        if (e.Pointer == replacePointer) { replacePointer = null; if (replaceChanged) history.Record("Color replacement", Capture()); replaceChanged = false; }
        if (e.Pointer == gradientPointer) { gradientPointer = null; gradientEnd = null; }
        FinishObjectDrag();
        FinishItemDrag();
        FinishStroke();
        Changed();
    }

    /// <summary>Gaps up to this many pixels in an outline are treated as closed by the paint bucket.</summary>
    public int FillGapClosing { get; set; } = 2;

    /// <summary>Paint bucket: fills the enclosed area under the click, or (with Alt) recolours the clicked stroke or object.</summary>
    private void PaintBucketFill(Point point, bool recolor)
    {
        if (recolor) RecolorAt(point);
        else FloodFillAt(point);
    }

    /// <summary>Renders the layer's lines, floods outwards from the click up to them, and stores the area as a fill object beneath the strokes.</summary>
    private void FloodFillAt(Point point)
    {
        var project = ExportProject(1);
        var lines = VideoExport.RenderLineMask(project, SelectedFrame);
        var region = FloodFill.Fill(lines, project.Width, project.Height, (int)point.X, (int)point.Y, FillGapClosing);
        if (region == null) return;
        var fill = FillImage.Create(region, CurrentStyle, project.Width, project.Height);
        currentObjects.RemoveAll(o => o.Kind == ObjectKinds.Fill && o.X == fill.X && o.Y == fill.Y && o.Width == fill.Width && o.Height == fill.Height);
        currentObjects.Add(fill);
        history.Record("Paint bucket · fill", Capture());
        Changed();
    }

    /// <summary>Recolours the text or gradient object under the point, otherwise the nearest stroke.</summary>
    private void RecolorAt(Point point)
    {
        var color = CurrentStyle.Color;
        var item = currentObjects.LastOrDefault(o => o.Kind is ObjectKinds.Text or ObjectKinds.Gradient && HitsObject(o, point));
        if (item != null)
        {
            ReplaceObject(item with { Color = color, EndColor = item.Kind == ObjectKinds.Gradient ? color : item.EndColor, GradientStops = null });
            history.Record("Paint bucket · object", Capture());
            Changed();
            return;
        }
        var reach = 8 / Scale;
        for (var i = strokes.Count - 1; i >= 0; i--)
            if (strokes[i].Any(p => Math.Abs(p.X - point.X) <= reach && Math.Abs(p.Y - point.Y) <= reach))
            {
                currentStyles[i] = currentStyles[i] with { Color = color };
                history.Record("Paint bucket · stroke", Capture());
                Changed();
                return;
            }
    }

    /// <summary>The topmost single continuous stroke under the point (within its own width, at least 8 screen pixels), or -1.</summary>
    private int StrokeIndexAt(Point point)
    {
        for (var i = strokes.Count - 1; i >= 0; i--)
        {
            var reach = Math.Max(8 / Scale, currentStyles[i].Width / 2);
            var stroke = strokes[i];
            if (stroke.Count == 1 && DistanceSquared(stroke[0], point) <= reach * reach) return i;
            for (var j = 1; j < stroke.Count; j++)
                if (DistanceToSegmentSquared(point, stroke[j - 1], stroke[j]) <= reach * reach) return i;
        }
        return -1;
    }

    private static double DistanceToSegmentSquared(Point p, Point a, Point b)
    {
        var segment = b - a;
        var lengthSquared = segment.X * segment.X + segment.Y * segment.Y;
        var t = lengthSquared == 0 ? 0 : Math.Clamp(((p - a).X * segment.X + (p - a).Y * segment.Y) / lengthSquared, 0, 1);
        return DistanceSquared(Lerp(a, b, t), p);
    }

    private string? SampleColor(Point point)
    {
        var item = currentObjects.LastOrDefault(o => o.Kind is "Text" or "Gradient" && HitsObject(o, point));
        if (item != null) return item.Color;
        var reach = 8 / Scale;
        for (var i = strokes.Count - 1; i >= 0; i--)
            if (strokes[i].Any(p => Math.Abs(p.X - point.X) <= reach && Math.Abs(p.Y - point.Y) <= reach))
                return currentStyles[i].Color;
        return null;
    }

    private void FinishStroke()
    {
        FinishEraser();
        var pointer = activePointer;
        var hadStroke = activeStroke != null;
        activePointer = null;
        activeStroke = null;
        if (hadStroke)
            history.Record($"Pencil stroke · Frame {SelectedFrame + 1}", Capture());
        pointer?.Capture(null);
    }

    private void FinishObjectDrag()
    {
        if (activeObjectPointer == null) return;
        var pointer = activeObjectPointer;
        activeObjectPointer = null;
        if (objectBeforeDrag != null && SelectedObject is { } current && current != objectBeforeDrag)
            history.Record(rotateObject ? "Rotate object" : resizeObject ? "Resize object" : "Move object", Capture());
        objectBeforeDrag = null;
        ClearGuides();
        rotateObject = false;
        resizeCorner = -1;
        pointer.Capture(null);
        Changed();
    }

    private void ReplaceObject(CanvasObject item, bool keyEdits = true)
    {
        var index = currentObjects.FindIndex(existing => existing.Id == item.Id);
        if (index >= 0) currentObjects[index] = keyEdits ? KeyEdits(currentObjects[index], item) : item;
    }

    /// <summary>Adds outline points, kept inside the page so the project can always be saved.</summary>
    private static void AddClamped(List<Point> stroke, IEnumerable<(double X, double Y)> outline)
    {
        foreach (var (x, y) in outline) stroke.Add(new Point(Math.Clamp(x, 0, DocumentWidth), Math.Clamp(y, 0, DocumentHeight)));
    }

    private void ReplaceShape(List<Point> stroke, Point start, Point end)
    {
        stroke.Clear();
        if (Tool == DrawingTool.Line) { stroke.Add(start); stroke.Add(end); return; }
        if (Tool == DrawingTool.Rectangle)
        {
            stroke.Add(start);
            stroke.Add(new Point(end.X, start.Y));
            stroke.Add(end);
            stroke.Add(new Point(start.X, end.Y));
            stroke.Add(start);
            return;
        }
        if (Tool == DrawingTool.RoundedRectangle)
        {
            var left = Math.Min(start.X, end.X); var right = Math.Max(start.X, end.X);
            var top = Math.Min(start.Y, end.Y); var bottom = Math.Max(start.Y, end.Y);
            var r = Math.Min(Math.Min(right - left, bottom - top) / 2, 24);
            var corners = new[] { (right - r, top + r, -90), (right - r, bottom - r, 0), (left + r, bottom - r, 90), (left + r, top + r, 180) };
            foreach (var (cx, cy, from) in corners)
                for (var i = 0; i <= 8; i++)
                {
                    var a = (from + i * 90.0 / 8) * Math.PI / 180;
                    stroke.Add(new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a)));
                }
            stroke.Add(stroke[0]);
            return;
        }
        var center = new Point((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        if (Tool == DrawingTool.Star)
        {
            // Custom Shape tool: the chosen outline is stretched to the dragged box.
            AddClamped(stroke, CustomShapes.Fit(CustomShapeName, (start.X, start.Y), (end.X, end.Y)));
            return;
        }
        if (Tool == DrawingTool.Polygon)
        {
            // Like Photoshop: the first click is the center, the drag sets the radius and spins the shape.
            var radius = Math.Sqrt(Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2));
            var rotation = Math.Atan2(end.Y - start.Y, end.X - start.X);
            AddClamped(stroke, ShapeGeometry.RegularPolygon((start.X, start.Y), radius, rotation, PolygonSides, PolygonCornerRadius, PolygonStarIndent));
            return;
        }
        for (var i = 0; i <= 64; i++)
        {
            var angle = i * Math.Tau / 64;
            stroke.Add(new Point(center.X + (end.X - start.X) / 2 * Math.Cos(angle),
                center.Y + (end.Y - start.Y) / 2 * Math.Sin(angle)));
        }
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
        strokeGeometryCache.Clear(); stampCache.Clear();
        layers = history.Current.Layers.Select(layer => layer.Clone()).ToList();
        activeLayer = Math.Clamp(history.Current.ActiveLayer, 0, layers.Count - 1);
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        SelectedObjectId = null;
        extendToEnd = new List<bool>(history.Current.ExtendToEnd);
        durations = new List<int>(history.Current.Durations);
        starts = new List<int>(history.Current.Starts);
        extraExposures = new List<FrameExposure>(history.Current.ExtraExposures);
        SelectedFrame = history.Current.Selected;
        SelectedExposure = history.Current.SelectedExposure;
        marqueeSelection = null;
        Changed();
    }

    public void ClearDrawing()
    {
        FinishStroke();
        if (!HasDrawing)
            return;
        strokes = new();
        currentStyles = new();
        strokeGeometryCache.Clear(); stampCache.Clear();
        Active.Objects[Slot] = new();
        SelectedObjectId = null;
        history.Record(EditBackground ? $"Clear · {Active.Name}" : $"Clear · {Active.Name} · Frame {SelectedFrame + 1}", Capture());
        Changed();
    }

    public void AddTextAt(Point position, bool vertical = false)
    {
        FinishStroke();
        var x = Math.Min(position.X, DocumentWidth - 120);
        var y = Math.Min(position.Y, DocumentHeight - 60);
        // Vertical text runs in columns from the box's right edge, so its box is tall and narrow and ends where the click was.
        var item = vertical
            ? new CanvasObject(Guid.NewGuid(), "Text", Math.Clamp(position.X - 120, 0, DocumentWidth - 120), y, 120, Math.Min(360, DocumentHeight - y), "Text", "Arial", 48, CurrentStyle.Color, Vertical: true)
            : new CanvasObject(Guid.NewGuid(), "Text", x, y, Math.Min(360, DocumentWidth - x), Math.Min(120, DocumentHeight - y), "Text", "Arial", 48, CurrentStyle.Color);
        currentObjects.Add(item);
        SelectedObjectId = item.Id;
        Tool = DrawingTool.Select;
        history.Record("Add text object", Capture());
        Changed();
        TextEditRequested?.Invoke(item);
    }

    public void AddImageAt(Point position, byte[] png, int pixelWidth, int pixelHeight, bool keepSize = false, bool select = true, string label = "Add image object", bool switchTool = true)
    {
        if (png.Length is < 8 or > 16_000_000 || pixelWidth < 1 || pixelHeight < 1) throw new InvalidDataException("Image is too large or invalid.");
        FinishStroke();
        var x = Math.Min(position.X, DocumentWidth - 20);
        var y = Math.Min(position.Y, DocumentHeight - 20);
        var scale = Math.Min(1, Math.Min(640.0 / pixelWidth, 360.0 / pixelHeight));
        if (keepSize)
        {
            // A pasted copy keeps its size and is only moved back onto the page.
            scale = Math.Min(1, Math.Min(DocumentWidth / pixelWidth, DocumentHeight / pixelHeight));
            x = Math.Clamp(position.X, 0, DocumentWidth - pixelWidth * scale);
            y = Math.Clamp(position.Y, 0, DocumentHeight - pixelHeight * scale);
        }
        scale = Math.Min(scale, Math.Min((DocumentWidth - x) / pixelWidth, (DocumentHeight - y) / pixelHeight));
        var item = new CanvasObject(Guid.NewGuid(), "Image", x, y, Math.Max(10, pixelWidth * scale), Math.Max(10, pixelHeight * scale), PngBase64: Convert.ToBase64String(png), StackAfter: strokes.Count);
        currentObjects.Add(item);
        if (select)
        {
            SelectedObjectId = item.Id;
            if (switchTool) Tool = DrawingTool.Select;
        }
        history.Record(label, Capture());
        Changed();
    }

    public void UpdateSelectedObject(CanvasObject updated)
    {
        var current = SelectedObject;
        if (current == null || current.Id != updated.Id || current.Kind != updated.Kind || current == updated) return;
        // A hidden anchor (a pair of eyes) is a thin invisible line: its width scales everything hanging from it, and its height is ignored.
        if (current.Hidden && currentObjects.Any(item => item.Parent == current.Id) && (updated.Width != current.Width || updated.Height != current.Height))
        {
            if (updated.Width != current.Width && current.Width > 0) ScaleGroup(current, updated.Width / current.Width);
            return;
        }
        if (updated.X < PasteboardMinX || updated.Y < PasteboardMinY || (updated.Width < 10 && updated.Width != current.Width) || (updated.Height < 10 && updated.Height != current.Height) ||
            updated.X + updated.Width > PasteboardMaxX || updated.Y + updated.Height > PasteboardMaxY ||
            updated.FontSize is < 6 or > 300 || updated.FontFamily.Length is < 1 or > 100 || updated.Text?.Length > 10000 || !double.IsFinite(updated.Rotation)) return;
        FinishStroke();
        ReplaceObject(updated);
        history.Record("Edit object", Capture());
        Changed();
    }

    /// <summary>Scales a part and everything hanging from it by <paramref name="factor"/> about the part's centre.</summary>
    private void ScaleGroup(CanvasObject root, double factor)
    {
        factor = Math.Clamp(factor, 0.1, 10);
        var members = new HashSet<Guid> { root.Id };
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var item in currentObjects)
                if (item.Parent is { } parentId && members.Contains(parentId) && members.Add(item.Id)) grew = true;
        }
        var centre = new Point(root.X + root.Width / 2, root.Y + root.Height / 2);
        var scaled = new List<CanvasObject>();
        foreach (var item in currentObjects.Where(item => members.Contains(item.Id)))
        {
            var width = item.Width * factor;
            var height = item.Height * factor;
            var cx = centre.X + (item.X + item.Width / 2 - centre.X) * factor;
            var cy = centre.Y + (item.Y + item.Height / 2 - centre.Y) * factor;
            var x = cx - width / 2;
            var y = cy - height / 2;
            if (x < PasteboardMinX || y < PasteboardMinY || x + width > PasteboardMaxX || y + height > PasteboardMaxY) return;
            scaled.Add(item with { X = x, Y = y, Width = width, Height = height });
        }
        FinishStroke();
        foreach (var item in scaled) ReplaceObject(item);
        history.Record("Scale group", Capture());
        Changed();
    }

    public void DeleteSelectedObject()
    {
        if (SelectedObjectId == null) return;
        FinishStroke();
        if (currentObjects.RemoveAll(item => item.Id == SelectedObjectId) == 0) return;
        SelectedObjectId = null;
        history.Record("Delete object", Capture());
        Changed();
    }

    private Guid? eraseMarkId;
    private int eraseMarkAfterStrokes;
    private readonly List<Point> erasePoints = new();

    /// <summary>The Eraser records its drag as a mask over the layer instead of cutting the strokes, so the edge is clean.</summary>
    private void BeginEraseMark(Point point)
    {
        erasePoints.Clear();
        erasePoints.Add(point);
        eraseMarkId = Guid.NewGuid();
        eraseMarkAfterStrokes = strokes.Count;
        currentObjects.Add(BuildEraseMark(eraseMarkId.Value));
        eraserChanged = true;
    }

    private CanvasObject BuildEraseMark(Guid id) => new(id, eraseIsMask ? ObjectKinds.Mask : ObjectKinds.Erase, 0, 0, DocumentWidth, DocumentHeight,
        EraseRadius: EraserRadius, EraseHardness: EraserHardness, ErasePoints: ErasePath.Encode(erasePoints.Select(p => (p.X, p.Y))),
        EraseAfterStrokes: eraseIsMask ? 0 : eraseMarkAfterStrokes, MaskReveal: eraseIsMask && eraseReveal);

    /// <summary>Hides (or reveals) the whole active layer through its mask in one step.</summary>
    public void FillMask(bool reveal)
    {
        FinishStroke();
        var points = ErasePath.Encode(new[] { (DocumentWidth / 2, DocumentHeight / 2) });
        currentObjects.Add(new CanvasObject(Guid.NewGuid(), ObjectKinds.Mask, 0, 0, DocumentWidth, DocumentHeight,
            EraseRadius: 1500, EraseHardness: 1, ErasePoints: points, MaskReveal: reveal));
        history.Record(reveal ? "Reveal whole layer" : "Hide whole layer", Capture());
        Changed();
    }

    /// <summary>Removes the active layer's mask on this frame (everything shows again).</summary>
    public void DeleteMask()
    {
        FinishStroke();
        if (currentObjects.RemoveAll(item => item.Kind == ObjectKinds.Mask) == 0) return;
        history.Record("Delete layer mask", Capture());
        Changed();
    }

    private void ExtendEraseMark(Point point)
    {
        if (eraseMarkId is not { } id || erasePoints.Count >= ErasePath.MaxPoints) return;
        if (DistanceSquared(point, erasePoints[^1]) < Math.Pow(Math.Max(0.5, EraserRadius * 0.1), 2)) return;
        erasePoints.Add(point);
        var index = currentObjects.FindLastIndex(item => item.Id == id);
        if (index >= 0) currentObjects[index] = BuildEraseMark(id);
    }

    /// <summary>Keeps eraser marks lined up with their strokes after strokes are removed (delta -1) or split (delta pieces-1).</summary>
    private void ShiftErasures(int strokeIndex, int delta)
    {
        for (var i = 0; i < currentObjects.Count; i++)
        {
            if (currentObjects[i] is { Kind: ObjectKinds.Erase } mark && mark.EraseAfterStrokes > strokeIndex)
                currentObjects[i] = mark with { EraseAfterStrokes = Math.Max(strokeIndex, mark.EraseAfterStrokes + delta) };
            else if (currentObjects[i] is { Kind: ObjectKinds.Gradient or ObjectKinds.Image or ObjectKinds.Drawing or ObjectKinds.Shape, StackAfter: { } stack } layered && stack > strokeIndex && stack != ObjectKinds.InFront)
                currentObjects[i] = layered with { StackAfter = Math.Max(strokeIndex, stack + delta) };
        }
    }

    private void EraseAlong(Point point)
    {
        if (eraseMarkId != null)
        {
            ExtendEraseMark(point);
            eraserLastPoint = point;
            return;
        }
        var radius = EraserRadius;
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(DistanceSquared(point, eraserLastPoint)) / Math.Max(1, radius / 2)));
        for (var step = 1; step <= steps; step++)
            eraserChanged |= EraseAt(Lerp(eraserLastPoint, point, (double)step / steps), radius);
        eraserLastPoint = point;
    }

    private static double DistanceSquared(Point a, Point b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private bool EraseAt(Point center, double radius)
    {
        var changed = false;
        var content = strokes;
        for (var i = content.Count - 1; i >= 0; i--)
        {
            var stroke = content[i];
            if (eraseOnlyColor != null && !string.Equals(currentStyles[i].Color, eraseOnlyColor, StringComparison.OrdinalIgnoreCase)) continue;
            // A stroke is wider than its centre line, so grow the erased circle by half the stroke width; the visible gap then matches the cursor circle.
            var reach = radius + currentStyles[i].Width / 2;
            var radiusSquared = reach * reach;
            var near = stroke.Count == 1 && DistanceSquared(stroke[0], center) <= radiusSquared;
            for (var j = 1; j < stroke.Count && !near; j++)
            {
                var a = stroke[j - 1];
                var segment = stroke[j] - a;
                var lengthSquared = segment.X * segment.X + segment.Y * segment.Y;
                var t = lengthSquared == 0 ? 0 : Math.Clamp(((center - a).X * segment.X + (center - a).Y * segment.Y) / lengthSquared, 0, 1);
                near = DistanceSquared(Lerp(a, stroke[j], t), center) <= radiusSquared;
            }
            if (!near) continue;

            var pieces = new List<List<Point>>();
            var visible = new List<Point>();
            var removed = false;
            for (var j = 0; j < stroke.Count; j++)
            {
                var a = j == 0 ? stroke[0] : stroke[j - 1];
                var delta = stroke[j] - a;
                var steps = j == 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y) / Math.Max(1, reach / 3)));
                for (var step = j == 0 ? 0 : 1; step <= steps; step++)
                {
                    var sample = Lerp(a, stroke[j], (double)step / steps);
                    if (DistanceSquared(sample, center) <= radiusSquared)
                    {
                        removed = true;
                        if (visible.Count > 0) { pieces.Add(visible); visible = new List<Point>(); }
                    }
                    else if (visible.Count == 0 || visible[^1] != sample) visible.Add(sample);
                }
            }
            if (!removed) continue;
            if (visible.Count > 0) pieces.Add(visible);
            var style = currentStyles[i];
            content.RemoveAt(i);
            currentStyles.RemoveAt(i);
            content.InsertRange(i, pieces);
            currentStyles.InsertRange(i, Enumerable.Repeat(style, pieces.Count));
            ShiftErasures(i, pieces.Count - 1);
            strokeGeometryCache.Remove(stroke);
            changed = true;
        }
        return changed;
    }

    /// <summary>Magic Eraser: click an object to remove it, or a stroke to remove just that one continuous stroke.</summary>
    private void MagicErase(Point point)
    {
        var item = currentObjects.LastOrDefault(o => HitsObject(o, point));
        if (item != null)
        {
            currentObjects.RemoveAll(o => o.Id == item.Id);
            if (SelectedObjectId == item.Id) SelectedObjectId = null;
            history.Record("Magic eraser · object", Capture());
            Changed();
            return;
        }
        var hit = StrokeIndexAt(point);
        if (hit < 0)
        {
            var fill = currentObjects.LastOrDefault(o => o.Kind == ObjectKinds.Fill && new Rect(o.X, o.Y, o.Width, o.Height).Contains(point));
            if (fill == null) return;
            currentObjects.Remove(fill);
            history.Record("Magic eraser · fill", Capture());
            Changed();
            return;
        }
        strokeGeometryCache.Remove(strokes[hit]);
        strokes.RemoveAt(hit);
        currentStyles.RemoveAt(hit);
        ShiftErasures(hit, -1);
        history.Record("Magic eraser · stroke", Capture());
        Changed();
    }

    private void FinishEraser()
    {
        var pointer = eraserPointer;
        if (pointer == null) return;
        eraserPointer = null;
        if (eraserChanged) history.Record(eraseIsMask ? $"Paint layer mask · Frame {SelectedFrame + 1}" : $"Erase brush · Frame {SelectedFrame + 1}", Capture());
        eraserChanged = false;
        eraseMarkId = null;
        eraseOnlyColor = null;
        pointer.Capture(null);
    }
    public void SelectFrame(int index)
    {
        if (index < 0 || index >= FrameCount) return;
        FinishStroke();
        SelectedFrame = index;
        SelectedExposure = index;
        SelectedObjectId = null;
        marqueeSelection = null;
        PlaybackFrameIndex = index;
        Changed();
    }

    /// <summary>Copies of a frame's objects with fresh ids, and parent links pointing at the copies so rigs and faces stay joined in the new frame.</summary>
    private static List<CanvasObject> DuplicatedObjects(IReadOnlyList<CanvasObject> source)
    {
        var map = source.ToDictionary(item => item.Id, _ => Guid.NewGuid());
        return source.Select(item => item with { Id = map[item.Id], Parent = item.Parent is { } parent && map.TryGetValue(parent, out var copy) ? copy : item.Parent }).ToList();
    }

    public void AddFrame(bool duplicate)
    {
        FinishStroke();
        var selectedClip = GetExposure(SelectedExposure);
        foreach (var layer in layers.Where(layer => !layer.Shared))
            layer.InsertSlot(SelectedFrame + 1,
                duplicate ? new List<List<Point>>(layer.Strokes[SelectedFrame]) : new(),
                duplicate ? new List<InkStyle>(layer.Styles[SelectedFrame]) : new(),
                duplicate ? DuplicatedObjects(layer.Objects[SelectedFrame]) : new());
        durations.Insert(SelectedFrame + 1, duplicate ? Math.Min(selectedClip.Duration, 1000) : 1);
        starts.Insert(SelectedFrame + 1, selectedClip.Start + selectedClip.Duration);
        extendToEnd.Insert(SelectedFrame + 1, false);
        var added = SelectedFrame + 1;
        extraExposures = extraExposures.Select(clip => clip.Frame >= added ? clip with { Frame = clip.Frame + 1 } : clip).ToList();
        SelectedFrame++;
        SelectedExposure = SelectedFrame;
        marqueeSelection = null;
        history.Record(duplicate ? "Duplicate frame" : "Add frame", Capture());
        Changed();
    }

    public void DeleteFrame()
    {
        FinishStroke();
        if (FrameCount == 1) return;
        foreach (var layer in layers.Where(layer => !layer.Shared)) layer.RemoveSlot(SelectedFrame);
        durations.RemoveAt(SelectedFrame);
        starts.RemoveAt(SelectedFrame);
        extendToEnd.RemoveAt(SelectedFrame);
        extraExposures.RemoveAll(clip => clip.Frame == SelectedFrame);
        extraExposures = extraExposures.Select(clip => clip.Frame > SelectedFrame ? clip with { Frame = clip.Frame - 1 } : clip).ToList();
        SelectedFrame = Math.Min(SelectedFrame, FrameCount - 1);
        SelectedExposure = SelectedFrame;
        SelectedObjectId = null;
        marqueeSelection = null;
        history.Record("Delete frame", Capture());
        Changed();
    }

    public object DocumentState => history.Current;
    public bool HasActiveStroke => activeStroke != null || eraserPointer != null || activeObjectPointer != null;

    public void SetSelectedFrameDuration(int duration)
    {
        SetExposureDuration(SelectedExposure, duration);
    }

    public void SelectExposure(int id)
    {
        if (id < 0 || id >= FrameCount + extraExposures.Count) return;
        FinishStroke();
        SelectedExposure = id;
        SelectedFrame = GetExposure(id).Frame;
        SelectedObjectId = null;
        PlaybackFrameIndex = SelectedFrame;
        marqueeSelection = null;
        Changed();
    }

    public void CopyExposure(int sourceId, int start)
    {
        if (sourceId < 0 || sourceId >= FrameCount + extraExposures.Count || start is < 0 or > 1000000 || extraExposures.Count >= 100000) return;
        FinishStroke();
        var source = GetExposure(sourceId);
        extraExposures.Add(source with { Start = start });
        SelectedFrame = source.Frame;
        SelectedExposure = FrameCount + extraExposures.Count - 1;
        history.Record($"Repeat frame {source.Frame + 1} at tick {start}", Capture());
        Changed();
    }

    public void DeleteSelectedExposure()
    {
        if (!CanDeleteSelectedExposure) return;
        FinishStroke();
        if (SelectedExposure < FrameCount)
        {
            var replacement = extraExposures.FindIndex(clip => clip.Frame == SelectedFrame);
            starts[SelectedFrame] = extraExposures[replacement].Start;
            durations[SelectedFrame] = extraExposures[replacement].Duration;
            extraExposures.RemoveAt(replacement);
        }
        else extraExposures.RemoveAt(SelectedExposure - FrameCount);
        SelectedExposure = SelectedFrame;
        history.Record($"Remove block from frame {SelectedFrame + 1}", Capture());
        Changed();
    }

    public void SetExposureDuration(int id, int duration)
    {
        if (id < 0 || id >= FrameCount + extraExposures.Count || duration is < 1 or > 1001000 || duration == GetExposure(id).Duration) return;
        FinishStroke();
        var raw = RawExposures;
        var clip = raw[id];
        if (!raw.Where((other, index) => index != id && other.Frame == clip.Frame && other.Start + other.Duration > clip.Start + clip.Duration).Any())
            extendToEnd[clip.Frame] = false;
        if (id < FrameCount) durations[id] = duration;
        else extraExposures[id - FrameCount] = extraExposures[id - FrameCount] with { Duration = duration };
        SelectedExposure = id;
        SelectedFrame = GetExposure(id).Frame;
        history.Record($"Hold frame {SelectedFrame + 1} for {duration} ticks", Capture());
        Changed();
    }

    public void TrimExposureStart(int id, int ticks)
    {
        if (id < 0 || id >= FrameCount + extraExposures.Count || ticks == 0) return;
        var clip = GetExposure(id);
        var newStart = clip.Start + ticks;
        var newDuration = clip.Duration - ticks;
        if (newStart is < 0 or > 1000000 || newDuration is < 1 or > 1001000) return;
        FinishStroke();
        if (id < FrameCount) { starts[id] = newStart; durations[id] = newDuration; }
        else extraExposures[id - FrameCount] = clip with { Start = newStart, Duration = newDuration };
        SelectedFrame = clip.Frame;
        SelectedExposure = id;
        history.Record($"Trim frame {clip.Frame + 1} start", Capture());
        Changed();
    }

    public void MoveExposureStart(int id, int start)
    {
        if (id < 0 || id >= FrameCount + extraExposures.Count || start is < 0 or > 1000000 || start == GetExposure(id).Start) return;
        FinishStroke();
        var clip = GetExposure(id);
        if (id < FrameCount) starts[id] = start;
        else extraExposures[id - FrameCount] = clip with { Start = start };
        SelectedFrame = clip.Frame;
        SelectedExposure = id;
        history.Record($"Move frame {clip.Frame + 1} to tick {start}", Capture());
        Changed();
    }

    public void ShiftFrameBoundary(int rightFrame, int ticks)
    {
        TrimExposureStart(rightFrame, ticks);
    }

    public void MoveFrame(int from, int to)
    {
        if (from < 0 || from >= FrameCount || to < 0 || to >= FrameCount || from == to) return;
        FinishStroke();
        var duration = durations[from];
        var start = starts[from];
        var pinned = extendToEnd[from];
        durations.RemoveAt(from);
        starts.RemoveAt(from);
        extendToEnd.RemoveAt(from);
        foreach (var layer in layers.Where(layer => !layer.Shared)) layer.MoveSlot(from, to);
        durations.Insert(to, duration);
        starts.Insert(to, start);
        extendToEnd.Insert(to, pinned);
        extraExposures = extraExposures.Select(clip => clip with
        {
            Frame = clip.Frame == from ? to : from < to && clip.Frame > from && clip.Frame <= to ? clip.Frame - 1 : from > to && clip.Frame >= to && clip.Frame < from ? clip.Frame + 1 : clip.Frame
        }).ToList();
        SelectedFrame = to;
        SelectedExposure = to;
        SelectedObjectId = null;
        marqueeSelection = null;
        history.Record($"Move frame {from + 1} to {to + 1}", Capture());
        Changed();
    }

    public void MoveFrameStart(int index, int start)
    {
        MoveExposureStart(index, start);
    }

    public void SetRowExtendsToEnd(int frame, bool enabled)
    {
        if (frame < 0 || frame >= FrameCount || extendToEnd[frame] == enabled) return;
        FinishStroke();
        extendToEnd[frame] = enabled;
        history.Record(enabled ? $"Keep frame {frame + 1} visible to end" : $"Stop extending frame {frame + 1}", Capture());
        Changed();
    }

    public void ExtendAllRowsToEndOnce()
    {
        FinishStroke();
        var clips = RawExposures;
        var end = PlaybackTiming.TotalTicks(clips);
        var lastByFrame = Enumerable.Repeat(-1, FrameCount).ToArray();
        for (var id = 0; id < clips.Length; id++)
        {
            var frame = clips[id].Frame;
            var last = lastByFrame[frame];
            if (last < 0 || clips[id].Start + clips[id].Duration > clips[last].Start + clips[last].Duration)
                lastByFrame[frame] = id;
        }
        var changed = false;
        for (var frame = 0; frame < FrameCount; frame++)
        {
            var last = lastByFrame[frame];
            if (last < 0 || clips[last].Start + clips[last].Duration >= end) continue;
            var duration = end - clips[last].Start;
            if (last < FrameCount) durations[last] = duration;
            else extraExposures[last - FrameCount] = clips[last] with { Duration = duration };
            changed = true;
        }
        if (!changed) return;
        history.Record("Extend all rows to timeline end", Capture());
        Changed();
    }

    public ProjectFile ExportProject(double fps)
    {
        FinishObjectDrag();
        FinishStroke();
        return new ProjectFile(ProjectLayers.CurrentVersion, 1280, 720, fps, Enumerable.Range(0, FrameCount).Select(_ => Array.Empty<InkPoint[]>()).ToArray(),
            FrameDurations, FrameStarts: FrameStarts, ExtraExposures: extraExposures.ToArray(), ExtendToEnd: extendToEnd.ToArray(),
            Layers: layers.Select(layer => ToProjectLayer(layer)).ToArray());
    }

    private static ProjectLayer ToProjectLayer(CanvasLayer layer, ISet<int>? onlyFrames = null) => new(layer.Name, layer.Visible, layer.Locked, layer.Opacity, layer.Shared,
        layer.Strokes.Select<List<List<Point>>, LayerContent>((slot, i) => onlyFrames != null && !onlyFrames.Contains(i)
            ? new LayerContent(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), Array.Empty<CanvasObject>())
            : new LayerContent(slot.Select(stroke => stroke.Select(p => new InkPoint(p.X, p.Y)).ToArray()).ToArray(), layer.Styles[i].ToArray(), layer.Objects[i].Select(AtLeastMinimumSize).ToArray())).ToArray(),
        layer.BlendMode);

    /// <summary>
    /// Saved projects need every object at least 10 x 10. A thinner one (a pair's anchor line made by an older build) is grown about its centre,
    /// so the project can still be saved; the drawing inside is stretched with it, which for a hidden anchor line changes nothing visible.
    /// </summary>
    private static CanvasObject AtLeastMinimumSize(CanvasObject item)
    {
        if (item.Width >= 10 && item.Height >= 10) return item;
        var width = Math.Max(10, item.Width);
        var height = Math.Max(10, item.Height);
        return item with { Width = width, Height = height, X = Math.Max(0, item.X - (width - item.Width) / 2), Y = Math.Max(0, item.Y - (height - item.Height) / 2) };
    }

    private static CanvasLayer FromProjectLayer(ProjectLayer layer) => new(layer.Name, layer.Shared)
    {
        Visible = layer.Visible, Locked = layer.Locked, Opacity = layer.Opacity, BlendMode = layer.BlendMode,
        Strokes = layer.Content.Select(content => content.Strokes.Select(stroke => stroke.Select(p => new Point(p.X, p.Y)).ToList()).ToList()).ToList(),
        Styles = layer.Content.Select(content => content.Styles.ToList()).ToList(),
        Objects = layer.Content.Select(content => content.Objects.ToList()).ToList()
    };

    public void LoadProject(ProjectFile project)
    {
        ProjectStorage.Validate(project);
        FinishStroke();
        layers = ProjectLayers.Of(project).Select(FromProjectLayer).ToList();
        activeLayer = Math.Max(0, layers.FindIndex(layer => !layer.Shared));
        lastDrawingLayer = activeLayer;
        durations = project.FrameDurations?.ToList() ?? Enumerable.Repeat(1, project.Frames.Length).ToList();
        starts = project.FrameStarts?.ToList() ?? PlaybackTiming.SequentialStarts(durations).ToList();
        extraExposures = project.ExtraExposures?.ToList() ?? new();
        extendToEnd = project.ExtendToEnd?.ToList() ?? Enumerable.Repeat(false, project.Frames.Length).ToList();
        SelectedFrame = 0;
        SelectedExposure = 0;
        SelectedObjectId = null;
        ResetZoom();
        marqueeSelection = null;
        foreach (var image in imageCache.Values) image.Dispose();
        imageCache.Clear();
        strokeGeometryCache.Clear(); stampCache.Clear();
        PlaybackFrameIndex = 0;
        history = new EditHistory<Snapshot>(Capture());
        Changed();
    }

    // ---- Layers ----

    public IReadOnlyList<LayerView> Layers => layers.Select(layer => new LayerView(layer.Name, layer.Visible, layer.Locked, layer.Opacity, layer.Shared, layer.BlendMode,
        layer.Objects.Any(slot => slot.Any(item => item.Kind == ObjectKinds.Mask)))).ToList();
    public int ActiveLayer => activeLayer;

    /// <summary>Makes a layer the one drawn on. Selection does not carry over to another layer.</summary>
    public void SetActiveLayer(int index)
    {
        if (index < 0 || index >= layers.Count) return;
        FinishStroke();
        activeLayer = index;
        if (!Active.Shared) lastDrawingLayer = index;
        SelectedObjectId = null;
        marqueeSelection = null;
        Changed();
    }

    /// <summary>Adds an empty layer just above the active one and makes it active. A shared layer shows on every frame, like a background.</summary>
    public void AddLayer(bool shared)
    {
        FinishStroke();
        var name = shared ? $"Shared {layers.Count(layer => layer.Shared) + 1}" : $"Layer {layers.Count(layer => !layer.Shared) + 1}";
        layers.Insert(activeLayer + 1, CanvasLayer.Blank(name, shared, FrameCount));
        activeLayer++;
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        CommitLayerEdit("Add layer");
    }

    public void DuplicateLayer(int index)
    {
        if (index < 0 || index >= layers.Count) return;
        FinishStroke();
        var copy = layers[index].Clone();
        copy.Name += " copy";
        // Objects need ids of their own, so selecting or erasing in one layer never touches the other.
        copy.Objects = copy.Objects.Select(slot => slot.Select(item => item with { Id = Guid.NewGuid() }).ToList()).ToList();
        layers.Insert(index + 1, copy);
        activeLayer = index + 1;
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        CommitLayerEdit("Duplicate layer");
    }

    public void DeleteLayer(int index)
    {
        if (layers.Count <= 1 || index < 0 || index >= layers.Count) return;
        FinishStroke();
        layers.RemoveAt(index);
        activeLayer = Math.Clamp(activeLayer > index || activeLayer == layers.Count ? activeLayer - 1 : activeLayer, 0, layers.Count - 1);
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        CommitLayerEdit("Delete layer");
    }

    /// <summary>Moves a layer up (+1) or down (-1) the stack.</summary>
    public void MoveLayer(int index, int direction)
    {
        var target = index + direction;
        if (index < 0 || index >= layers.Count || target < 0 || target >= layers.Count) return;
        FinishStroke();
        (layers[index], layers[target]) = (layers[target], layers[index]);
        if (activeLayer == index) activeLayer = target;
        else if (activeLayer == target) activeLayer = index;
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        CommitLayerEdit("Move layer");
    }

    /// <summary>Moves a layer to a new place in the stack (used by drag and drop); the selected layer stays selected.</summary>
    public void MoveLayerTo(int from, int to)
    {
        if (from < 0 || from >= layers.Count || to < 0 || to >= layers.Count || from == to) return;
        FinishStroke();
        var selected = Active;
        var moved = layers[from];
        layers.RemoveAt(from);
        layers.Insert(to, moved);
        activeLayer = layers.IndexOf(selected);
        if (!Active.Shared) lastDrawingLayer = activeLayer;
        CommitLayerEdit("Move layer");
    }

    public void RenameLayer(int index, string name)
    {
        name = name.Trim();
        if (index < 0 || index >= layers.Count || name.Length == 0 || name.Length > 100 || layers[index].Name == name) return;
        layers[index].Name = name;
        CommitLayerEdit("Rename layer");
    }

    public void SetLayerVisible(int index, bool visible)
    {
        if (index < 0 || index >= layers.Count || layers[index].Visible == visible) return;
        FinishStroke();
        layers[index].Visible = visible;
        CommitLayerEdit(visible ? "Show layer" : "Hide layer");
    }

    public void SetLayerLocked(int index, bool locked)
    {
        if (index < 0 || index >= layers.Count || layers[index].Locked == locked) return;
        layers[index].Locked = locked;
        CommitLayerEdit(locked ? "Lock layer" : "Unlock layer");
    }

    /// <summary>Sets a layer's opacity (0 to 1). While dragging a slider pass <paramref name="commit"/> false, then true on release, to record one undo step.</summary>
    public void SetLayerOpacity(int index, double opacity, bool commit)
    {
        if (index < 0 || index >= layers.Count) return;
        layers[index].Opacity = Math.Clamp(opacity, 0, 1);
        if (commit) CommitLayerEdit("Layer opacity");
        else InvalidateVisual();
    }

    public void SetLayerBlend(int index, string blend)
    {
        if (index < 0 || index >= layers.Count || !BlendModes.IsValid(blend) || layers[index].BlendMode == blend) return;
        FinishStroke();
        layers[index].BlendMode = blend;
        CommitLayerEdit("Layer blend mode");
    }

    private void CommitLayerEdit(string label)
    {
        history.Record(label, Capture());
        Changed();
    }

    public void CompleteStroke() { FinishObjectDrag(); FinishStroke(); }

    private void Changed()
    {
        SyncAnimatedBases();
        TimelineRevision++;
        InvalidateVisual();
        DrawingChanged?.Invoke();
    }
}
