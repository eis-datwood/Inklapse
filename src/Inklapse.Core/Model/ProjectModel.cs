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
}

/// <summary>
/// An editable, non-stroke item on the canvas: text, an embedded PNG, or a gradient. A gradient runs from <c>Color</c> to <c>EndColor</c>,
/// or through the comma-separated <c>GradientStops</c> when set.
/// </summary>
public sealed record CanvasObject(Guid Id, string Kind, double X, double Y, double Width, double Height, string? Text = null,
    string FontFamily = "Arial", double FontSize = 48, string Color = "#161923", string? PngBase64 = null, double Rotation = 0, string EndColor = "#FFFFFF",
    string GradientType = "Linear", string? GradientStops = null);

/// <summary>The on-disk project format. Optional arrays are parallel to <c>Frames</c> when present.</summary>
public sealed record ProjectFile(int Version, int Width, int Height, double Fps, InkPoint[][][] Frames,
    int[]? FrameDurations = null, InkStyle[][]? StrokeStyles = null, InkPoint[][]? Background = null, InkStyle[]? BackgroundStyles = null,
    int[]? FrameStarts = null, FrameExposure[]? ExtraExposures = null, CanvasObject[][]? FrameObjects = null,
    CanvasObject[]? BackgroundObjects = null, bool[]? ExtendToEnd = null);
