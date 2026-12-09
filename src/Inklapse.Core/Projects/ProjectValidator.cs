namespace Inklapse.Core.Projects;

/// <summary>
/// Rejects project files that are malformed or exceed supported limits. Project files are untrusted input,
/// so every array length, number and embedded payload is checked before the canvas loads it.
/// </summary>
public static class ProjectValidator
{
    public const int SupportedWidth = 1280;
    public const int SupportedHeight = 720;
    private const int MaxFrames = 10_000;
    private const int MaxTick = 1_000_000;
    private const int MaxDuration = 1_001_000;
    private const int MaxObjects = 10_000;
    private const long MaxPoints = 2_000_000;
    private const int MaxImageBase64Length = 24_000_000;
    private const long MaxTotalImageBytes = 40_000_000;
    private const int MaxImageSide = 8192;
    private const long MaxImagePixels = 32_000_000;

    public static void Validate(ProjectFile project)
    {
        ValidateHeader(project);
        ValidateTimeline(project);
        ValidateObjects(project);
        ValidateStyles(project);
        ValidateStrokes(project);
    }

    private static void ValidateHeader(ProjectFile project)
    {
        if (project.Version != 1) throw Invalid("This project version is not supported.");
        if (project.Width != SupportedWidth || project.Height != SupportedHeight) throw Invalid("This version supports 1280 × 720 projects.");
        if (!double.IsFinite(project.Fps) || project.Fps < 1 || project.Fps > 60 || project.Frames == null || project.Frames.Length is < 1 or > MaxFrames)
            throw Invalid("Invalid frame count or playback speed.");
    }

    private static void ValidateTimeline(ProjectFile project)
    {
        var frameCount = project.Frames.Length;
        if (project.FrameDurations != null && (project.FrameDurations.Length != frameCount || project.FrameDurations.Any(d => d is < 1 or > MaxDuration)))
            throw Invalid("Invalid frame holds.");
        if (project.FrameStarts != null && (project.FrameStarts.Length != frameCount || project.FrameStarts.Any(s => s is < 0 or > MaxTick)))
            throw Invalid("Invalid frame positions.");
        if (project.ExtraExposures is { } extras && (extras.Length > 100_000 || extras.Any(clip => !IsValidExtraClip(clip, frameCount))))
            throw Invalid("Invalid repeated frame exposures.");
        if (project.ExtendToEnd != null && project.ExtendToEnd.Length != frameCount) throw Invalid("Invalid row hold settings.");
    }

    private static bool IsValidExtraClip(FrameExposure? clip, int frameCount) =>
        clip != null && clip.Frame >= 0 && clip.Frame < frameCount && clip.Start is >= 0 and <= MaxTick && clip.Duration is >= 1 and <= MaxDuration;

    private static void ValidateObjects(ProjectFile project)
    {
        if (project.FrameObjects == null && project.BackgroundObjects == null) return;
        var perFrame = project.FrameObjects;
        var background = project.BackgroundObjects ?? Array.Empty<CanvasObject>();
        if (perFrame != null && (perFrame.Length != project.Frames.Length || perFrame.Any(items => items == null)) ||
            (perFrame?.Sum(items => items.Length) ?? 0) + background.Length > MaxObjects)
            throw Invalid("Invalid frame objects.");

        long imageBytes = 0;
        var ids = new HashSet<Guid>();
        foreach (var item in (perFrame?.SelectMany(items => items) ?? Enumerable.Empty<CanvasObject>()).Concat(background))
        {
            if (item == null || item.Id == Guid.Empty || !ids.Add(item.Id) || !HasValidBounds(item, project))
                throw Invalid("Invalid object bounds or identity.");
            switch (item.Kind)
            {
                case ObjectKinds.Text: ValidateText(item); break;
                case ObjectKinds.Gradient: ValidateGradient(item); break;
                case ObjectKinds.Erase: ValidateErase(item); break;
                default: imageBytes += ValidateImage(item, imageBytes); break;
            }
        }
    }

    private static bool HasValidBounds(CanvasObject item, ProjectFile project) =>
        item.Kind is ObjectKinds.Text or ObjectKinds.Image or ObjectKinds.Gradient or ObjectKinds.Fill or ObjectKinds.Erase &&
        double.IsFinite(item.X) && double.IsFinite(item.Y) && double.IsFinite(item.Width) && double.IsFinite(item.Height) &&
        double.IsFinite(item.Rotation) && Math.Abs(item.Rotation) <= 36000 &&
        item.X >= 0 && item.Y >= 0 && item.Width >= 10 && item.Height >= 10 &&
        item.X + item.Width <= project.Width + 0.001 && item.Y + item.Height <= project.Height + 0.001;

    private static void ValidateText(CanvasObject item)
    {
        if (item.Text == null || item.Text.Length > 10_000 || item.FontFamily == null || item.FontFamily.Length is < 1 or > 100 ||
            !double.IsFinite(item.FontSize) || item.FontSize is < 6 or > 300 || !HexColor.IsValid(item.Color))
            throw Invalid("Invalid text object.");
    }

    private static void ValidateErase(CanvasObject item)
    {
        if (!double.IsFinite(item.EraseRadius) || item.EraseRadius is < 0.5 or > 500 ||
            !double.IsFinite(item.EraseHardness) || item.EraseHardness is < 0 or > 1 ||
            item.EraseAfterStrokes < 0 || ErasePath.Parse(item.ErasePoints) == null)
            throw Invalid("Invalid eraser mark.");
    }

    private static void ValidateGradient(CanvasObject item)
    {
        if (!HexColor.IsValid(item.Color) || !HexColor.IsValid(item.EndColor) || !GradientCatalog.Types.Contains(item.GradientType) ||
            (item.GradientStops != null && GradientCatalog.ParseStops(item.GradientStops) == null))
            throw Invalid("Invalid gradient colors.");
    }

    /// <summary>Checks one embedded PNG and returns its decoded byte count, so the caller can enforce the project-wide budget.</summary>
    private static long ValidateImage(CanvasObject item, long bytesSoFar)
    {
        if (item.PngBase64 == null || item.PngBase64.Length > MaxImageBase64Length) throw Invalid("Invalid image object.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(item.PngBase64); }
        catch (FormatException) { throw Invalid("Invalid image encoding."); }
        if (bytesSoFar + bytes.Length > MaxTotalImageBytes || !PngHeader.HasSignature(bytes)) throw Invalid("Invalid embedded PNG image.");
        if (!PngHeader.TryReadSize(bytes, out var width, out var height) || width is < 1 or > MaxImageSide || height is < 1 or > MaxImageSide ||
            (long)width * height > MaxImagePixels)
            throw Invalid("Invalid embedded image dimensions.");
        return bytes.Length;
    }

    private static void ValidateStyles(ProjectFile project)
    {
        if (project.StrokeStyles != null &&
            (project.StrokeStyles.Length != project.Frames.Length ||
             project.StrokeStyles.Where((styles, i) => styles == null || styles.Length != project.Frames[i].Length).Any() ||
             project.StrokeStyles.SelectMany(styles => styles).Any(style => !IsValidStyle(style))))
            throw Invalid("Invalid brush styles.");

        var allStyles = (project.StrokeStyles?.SelectMany(styles => styles) ?? Enumerable.Empty<InkStyle>()).Concat(project.BackgroundStyles ?? Array.Empty<InkStyle>());
        if (allStyles.Any(style => !BrushOptionsValidator.IsValid(style.Brush))) throw Invalid("Invalid brush settings.");

        if (project.Background != null && (project.BackgroundStyles == null || project.Background.Length != project.BackgroundStyles.Length))
            throw Invalid("Invalid background layer.");
        if (project.BackgroundStyles != null && (project.Background == null || project.BackgroundStyles.Any(style => !IsValidStyle(style))))
            throw Invalid("Invalid background styles.");
    }

    private static bool IsValidStyle(InkStyle? style) =>
        style != null && style.Width is >= 0.5 and <= 100 && double.IsFinite(style.Opacity) && style.Opacity is >= 0.01 and <= 1 &&
        double.IsFinite(style.Hardness) && style.Hardness is >= 0 and <= 1 && HexColor.IsValid(style.Color);

    private static void ValidateStrokes(ProjectFile project)
    {
        long points = 0;
        foreach (var frame in project.Frames.Append(project.Background ?? Array.Empty<InkPoint[]>()))
        {
            if (frame == null) throw Invalid("A frame is missing.");
            foreach (var stroke in frame)
            {
                if (stroke == null || stroke.Length == 0) throw Invalid("Invalid stroke.");
                points += stroke.Length;
                if (points > MaxPoints) throw Invalid("Project exceeds the supported point limit.");
                if (stroke.Any(point => !IsInsideCanvas(point, project))) throw Invalid("Invalid drawing coordinates.");
            }
        }
    }

    private static bool IsInsideCanvas(InkPoint? point, ProjectFile project) =>
        point != null && double.IsFinite(point.X) && double.IsFinite(point.Y) && point.X >= 0 && point.X <= project.Width && point.Y >= 0 && point.Y <= project.Height;

    private static InvalidDataException Invalid(string message) => new(message);
}
