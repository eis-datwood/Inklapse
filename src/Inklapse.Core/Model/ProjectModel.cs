using Inklapse.Core.Animation;
namespace Inklapse.Core.Model;

public sealed record InkPoint(double X, double Y);

/// <summary>
/// A point on a Bezier path. <c>InX/InY</c> and <c>OutX/OutY</c> are the control handles as offsets from the point: the curve arrives along the
/// "in" handle and leaves along the "out" handle. Zero handles make a corner.
/// </summary>
public sealed record PathNode(double X, double Y, double InX = 0, double InY = 0, double OutX = 0, double OutY = 0);

/// <summary>An extra path painted over a shape's own, in the same space (the iris, pupil and highlights of an eye). <c>Opacity</c> fades just this layer.</summary>
public sealed record ShapeLayer(PathNode[] Nodes, bool Closed, string? Fill, string? Stroke, double StrokeWidth, double Opacity = 1);

/// <summary>Colour, width and brush behaviour of one stroke. <c>Brush</c> is null for the plain vector pen.</summary>
/// <summary>
/// Colour, width and brush behaviour of one stroke. <c>Brush</c> is null for the plain vector pen. <c>Name</c> and <c>Group</c> are only labels for the
/// Items list: strokes with the same <c>Group</c> (within one layer drawing) are selected and moved together.
/// </summary>
public sealed record InkStyle(string Color, double Width, double Opacity = 1, double Hardness = 1, BrushOptions? Brush = null, string? Name = null, string? Group = null, string? Dash = null);

/// <summary>A frame shown from <c>Start</c> for <c>Duration</c> ticks.</summary>
public sealed record FrameExposure(int Frame, int Start, int Duration);

/// <summary>How a plain stroke's line is drawn: solid (no value), dashed or dotted. Shape tools offer it; brush strokes ignore it.</summary>
public static class StrokeDashes
{
    public const string Dashed = "Dashed";
    public const string Dotted = "Dotted";
    public static bool IsValid(string? dash) => dash is null or Dashed or Dotted;
}

public static class ObjectKinds
{
    public const string Text = "Text";
    public const string Image = "Image";
    public const string Gradient = "Gradient";
    /// <summary>A paint-bucket fill: a transparent PNG with the filled area, drawn beneath the strokes.</summary>
    public const string Fill = "Fill";
    /// <summary>One eraser drag. It hides what the layer's first <c>EraseAfterStrokes</c> strokes drew under it, without changing those strokes.</summary>
    public const string Erase = "Erase";
    /// <summary>
    /// One mask-painting drag. A layer's mask starts fully visible; <c>Hide</c> marks cut the layer away under the path and
    /// <c>MaskReveal</c> marks bring it back, in the order they were made. It reuses the eraser fields for its path and brush.
    /// </summary>
    public const string Mask = "Mask";
    /// <summary>
    /// Drawn strokes lifted into one object, so they can move, scale, turn, fade and take part in a rig as a unit. <c>Strokes</c> and <c>Styles</c> are in
    /// the object's own space (0..SourceWidth by 0..SourceHeight); the object's box places and scales that space on the page, so it stays vector.
    /// </summary>
    public const string Drawing = "Drawing";
    /// <summary>
    /// One Bezier path with a fill and an outline that move, scale and turn as a unit. <c>Nodes</c> are in the object's own space (0..SourceWidth by
    /// 0..SourceHeight); <c>FillColor</c> and <c>StrokeColor</c> are optional.
    /// </summary>
    public const string Shape = "Shape";

    /// <summary>
    /// An <see cref="Erase"/> mark whose <c>EraseShape</c> is set is a Marquee cut instead of a brush drag: <c>ErasePoints</c> holds two corners
    /// (top-left, bottom-right) and the mark clears that rectangle or ellipse.
    /// </summary>
    public const string RegionRectangle = "Rectangle";
    public const string RegionEllipse = "Ellipse";
    /// <summary>A type-mask cut: the mark carries the text (<c>Text</c>, <c>FontFamily</c>, <c>FontSize</c>, <c>Vertical</c> and its box) and clears the letter shapes.</summary>
    public const string RegionText = "Text";
    public static bool IsRegionShape(string? shape) => shape is RegionRectangle or RegionEllipse or RegionText;

    /// <summary>Eraser and mask marks are invisible bookkeeping, not things drawn or selected.</summary>
    public static bool IsMark(string kind) => kind is Erase or Mask;

    /// <summary>A <c>StackAfter</c> that keeps an object in front of every stroke, however many are drawn later.</summary>
    public const int InFront = int.MaxValue;

    /// <summary>
    /// Where an object sits among its layer's strokes: the number of strokes drawn beneath it (0 = behind them all, the stroke count =
    /// in front of them all). Gradients and images sit just above the strokes that existed when they were added, so strokes drawn
    /// later go on top of them, as in a layer stack. Fills are always behind (they are painted into outlines), and text in front.
    /// </summary>
    public static int StackPosition(CanvasObject item, int strokeCount) => item.Kind switch
    {
        Fill => 0,
        Gradient or Image or Drawing or Shape => Math.Clamp(item.StackAfter ?? 0, 0, strokeCount),
        _ => strokeCount
    };
}

/// <summary>
/// An editable, non-stroke item on the canvas (<c>Vertical</c> text stacks its characters in columns): text, an embedded PNG, or a gradient. A gradient runs from <c>Color</c> to <c>EndColor</c>,
/// or through the comma-separated <c>GradientStops</c> when set.
/// </summary>
public sealed record CanvasObject(Guid Id, string Kind, double X, double Y, double Width, double Height, string? Text = null,
    string FontFamily = "Arial", double FontSize = 48, string Color = "#161923", string? PngBase64 = null, double Rotation = 0, string EndColor = "#FFFFFF",
    string GradientType = "Linear", string? GradientStops = null,
    double EraseRadius = 0, double EraseHardness = 1, string? ErasePoints = null, int EraseAfterStrokes = 0, int? StackAfter = null, bool MaskReveal = false, string? Name = null, string? Group = null, string? EraseShape = null, bool Vertical = false,
    ObjectTween[]? Tweens = null, Guid? Parent = null, double? PivotX = null, double? PivotY = null, double Opacity = 1,
    InkPoint[][]? Strokes = null, InkStyle[]? Styles = null, double SourceWidth = 0, double SourceHeight = 0,
    PathNode[]? Nodes = null, bool PathClosed = false, string? FillColor = null, string? StrokeColor = null, double StrokeWidth = 0, string? SwapSet = null,
    bool ClipToParent = false, double TaperStart = 1, double TaperEnd = 1, bool Hidden = false, ShapeLayer[]? Layers = null);

/// <summary>What one layer holds on one frame (or, for a shared layer, on every frame): strokes with their styles, and objects.</summary>
public sealed record LayerContent(InkPoint[][] Strokes, InkStyle[] Styles, CanvasObject[] Objects);

/// <summary>
/// A layer of the drawing, listed bottom to top. A <c>Shared</c> layer has one <see cref="LayerContent"/> that shows on every frame (the old
/// "background"); any other layer has one <see cref="LayerContent"/> per frame.
/// </summary>
public sealed record ProjectLayer(string Name, bool Visible, bool Locked, double Opacity, bool Shared, LayerContent[] Content, string BlendMode = "Normal");

/// <summary>
/// The on-disk project format. Version 1 keeps one drawing per frame in <c>Frames</c> plus a background; version 2 keeps everything in
/// <c>Layers</c> and uses <c>Frames</c> only for its length (one empty entry per frame). Optional arrays are parallel to <c>Frames</c> when present.
/// </summary>
public sealed record ProjectFile(int Version, int Width, int Height, double Fps, InkPoint[][][] Frames,
    int[]? FrameDurations = null, InkStyle[][]? StrokeStyles = null, InkPoint[][]? Background = null, InkStyle[]? BackgroundStyles = null,
    int[]? FrameStarts = null, FrameExposure[]? ExtraExposures = null, CanvasObject[][]? FrameObjects = null,
    CanvasObject[]? BackgroundObjects = null, bool[]? ExtendToEnd = null, ProjectLayer[]? Layers = null);
