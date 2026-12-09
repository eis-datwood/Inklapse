namespace Inklapse.Core.Model;

public sealed record InkPoint(double X, double Y);

/// <summary>Colour, width and brush behaviour of one stroke. <c>Brush</c> is null for the plain vector pen.</summary>
public sealed record InkStyle(string Color, double Width, double Opacity = 1, double Hardness = 1, BrushOptions? Brush = null);

/// <summary>A frame shown from <c>Start</c> for <c>Duration</c> ticks.</summary>
public sealed record FrameExposure(int Frame, int Start, int Duration);

public static class ObjectKinds
{
    public const string Text = "Text";
    public const string Image = "Image";
    public const string Gradient = "Gradient";
    /// <summary>A paint-bucket fill: a transparent PNG with the filled area, drawn beneath the strokes.</summary>
    public const string Fill = "Fill";
    /// <summary>One eraser drag. It hides what the layer's first <c>EraseAfterStrokes</c> strokes drew under it, without changing those strokes.</summary>
    public const string Erase = "Erase";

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
        Gradient or Image => Math.Clamp(item.StackAfter ?? 0, 0, strokeCount),
        _ => strokeCount
    };
}

/// <summary>
/// An editable, non-stroke item on the canvas: text, an embedded PNG, or a gradient. A gradient runs from <c>Color</c> to <c>EndColor</c>,
/// or through the comma-separated <c>GradientStops</c> when set.
/// </summary>
public sealed record CanvasObject(Guid Id, string Kind, double X, double Y, double Width, double Height, string? Text = null,
    string FontFamily = "Arial", double FontSize = 48, string Color = "#161923", string? PngBase64 = null, double Rotation = 0, string EndColor = "#FFFFFF",
    string GradientType = "Linear", string? GradientStops = null,
    double EraseRadius = 0, double EraseHardness = 1, string? ErasePoints = null, int EraseAfterStrokes = 0, int? StackAfter = null);

/// <summary>The on-disk project format. Optional arrays are parallel to <c>Frames</c> when present.</summary>
public sealed record ProjectFile(int Version, int Width, int Height, double Fps, InkPoint[][][] Frames,
    int[]? FrameDurations = null, InkStyle[][]? StrokeStyles = null, InkPoint[][]? Background = null, InkStyle[]? BackgroundStyles = null,
    int[]? FrameStarts = null, FrameExposure[]? ExtraExposures = null, CanvasObject[][]? FrameObjects = null,
    CanvasObject[]? BackgroundObjects = null, bool[]? ExtendToEnd = null);
