using Inklapse.Core.Animation;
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

    /// <summary>How many page widths (or heights) beyond each edge objects may sit. Anything off the page is kept in the file and cropped when exporting.</summary>
    public const int PasteboardPages = 2;
    private const long MaxPoints = 2_000_000;
    private const int MaxImageBase64Length = 24_000_000;
    private const long MaxTotalImageBytes = 40_000_000;
    private const int MaxImageSide = 8192;
    private const long MaxImagePixels = 32_000_000;

    public static void Validate(ProjectFile project)
    {
        ValidateHeader(project);
        ValidateTimeline(project);
        if (project.Layers != null)
        {
            ValidateLayers(project);
            return;
        }
        ValidateObjects(project);
        ValidateStyles(project);
        ValidateStrokes(project);
    }

    private static void ValidateHeader(ProjectFile project)
    {
        if (project.Version != (project.Layers == null ? 1 : ProjectLayers.CurrentVersion)) throw Invalid("This project version is not supported.");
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
            imageBytes += ValidateObject(item, project, ids, imageBytes);
    }

    /// <summary>Checks one object (identity, bounds and its kind-specific payload) and returns the image bytes it adds to the project's budget.</summary>
    private static long ValidateObject(CanvasObject? item, ProjectFile project, HashSet<Guid> ids, long imageBytesSoFar)
    {
        if (item == null || item.Id == Guid.Empty || !ids.Add(item.Id) || !HasValidBounds(item, project))
            throw Invalid("Invalid object bounds or identity.");
        if (!IsValidLabel(item.Name) || !IsValidLabel(item.Group) || !IsValidLabel(item.SwapSet)) throw Invalid("Invalid item name.");
        if (!ObjectAnimator.IsValid(item)) throw Invalid("Invalid object animation.");
        switch (item.Kind)
        {
            case ObjectKinds.Text: ValidateText(item); return 0;
            case ObjectKinds.Gradient: ValidateGradient(item); return 0;
            case ObjectKinds.Erase: ValidateErase(item, 500); return 0;
            case ObjectKinds.Mask: ValidateErase(item, 2000); return 0;
            case ObjectKinds.Drawing: ValidateDrawing(item); return 0;
            case ObjectKinds.Shape: ValidateShape(item); return 0;
            default: return ValidateImage(item, imageBytesSoFar);
        }
    }

    // ---- Layers (version 2) ----

    private const int MaxLayers = 64;

    private static void ValidateLayers(ProjectFile project)
    {
        var layers = project.Layers!;
        if (layers.Length is < 1 or > MaxLayers || project.Frames.Any(frame => frame == null || frame.Length != 0) ||
            project.StrokeStyles != null || project.Background != null || project.BackgroundStyles != null ||
            project.FrameObjects != null || project.BackgroundObjects != null)
            throw Invalid("Invalid layers.");

        var totals = new LayerTotals();
        var ids = new HashSet<Guid>();
        foreach (var layer in layers)
        {
            if (layer?.Name == null || layer.Name.Length > 100 || !double.IsFinite(layer.Opacity) || layer.Opacity is < 0 or > 1 || !BlendModes.IsValid(layer.BlendMode) ||
                layer.Content == null || layer.Content.Length != (layer.Shared ? 1 : project.Frames.Length))
                throw Invalid("Invalid layer.");
            foreach (var content in layer.Content) ValidateContent(content, project, ids, totals);
        }
    }

    /// <summary>Running totals across every layer, so the whole project stays within its size budgets.</summary>
    private sealed class LayerTotals
    {
        public long Points;
        public long ImageBytes;
        public int Objects;
    }

    private static void ValidateContent(LayerContent? content, ProjectFile project, HashSet<Guid> ids, LayerTotals totals)
    {
        if (content?.Strokes == null || content.Styles == null || content.Objects == null || content.Styles.Length != content.Strokes.Length)
            throw Invalid("Invalid layer content.");
        if (content.Styles.Any(style => !IsValidStyle(style) || !BrushOptionsValidator.IsValid(style.Brush))) throw Invalid("Invalid brush styles.");
        foreach (var stroke in content.Strokes)
        {
            if (stroke == null || stroke.Length == 0) throw Invalid("Invalid stroke.");
            totals.Points += stroke.Length;
            if (totals.Points > MaxPoints) throw Invalid("Project exceeds the supported point limit.");
            if (stroke.Any(point => !IsInsideCanvas(point, project))) throw Invalid("Invalid drawing coordinates.");
        }
        totals.Objects += content.Objects.Length;
        if (totals.Objects > MaxObjects) throw Invalid("Invalid frame objects.");
        foreach (var item in content.Objects) totals.ImageBytes += ValidateObject(item, project, ids, totals.ImageBytes);
    }

    private static bool HasValidBounds(CanvasObject item, ProjectFile project) =>
        item.Kind is ObjectKinds.Text or ObjectKinds.Image or ObjectKinds.Gradient or ObjectKinds.Fill or ObjectKinds.Erase or ObjectKinds.Mask or ObjectKinds.Drawing or ObjectKinds.Shape &&
        double.IsFinite(item.X) && double.IsFinite(item.Y) && double.IsFinite(item.Width) && double.IsFinite(item.Height) &&
        double.IsFinite(item.Rotation) && Math.Abs(item.Rotation) <= 36000 &&
        item.Width >= 10 && item.Height >= 10 && item.Width <= PasteboardPages * 2.5 * project.Width && item.Height <= PasteboardPages * 2.5 * project.Height &&
        item.X >= -PasteboardPages * project.Width && item.Y >= -PasteboardPages * project.Height &&
        item.X + item.Width <= (PasteboardPages + 1) * project.Width + 0.001 && item.Y + item.Height <= (PasteboardPages + 1) * project.Height + 0.001;

    private static void ValidateText(CanvasObject item)
    {
        if (item.Text == null || item.Text.Length > 10_000 || item.FontFamily == null || item.FontFamily.Length is < 1 or > 100 ||
            !double.IsFinite(item.FontSize) || item.FontSize is < 6 or > 300 || !HexColor.IsValid(item.Color))
            throw Invalid("Invalid text object.");
    }

    private static void ValidateErase(CanvasObject item, double maxRadius)
    {
        if (!double.IsFinite(item.EraseRadius) || item.EraseRadius < 0.5 || item.EraseRadius > maxRadius ||
            !double.IsFinite(item.EraseHardness) || item.EraseHardness is < 0 or > 1 ||
            item.EraseAfterStrokes < 0 || ErasePath.Parse(item.ErasePoints) is not { } points)
            throw Invalid("Invalid eraser mark.");
        // A region cut is one rectangle or ellipse given by two corners; only Erase marks may be one.
        if (item.EraseShape == ObjectKinds.RegionText)
        {
            if (item.Kind != ObjectKinds.Erase || points.Length != 2) throw Invalid("Invalid eraser mark.");
            ValidateText(item);
        }
        else if (item.EraseShape != null && (item.Kind != ObjectKinds.Erase || !ObjectKinds.IsRegionShape(item.EraseShape) || points.Length != 2))
            throw Invalid("Invalid eraser mark.");
    }

    private const int MaxShapeNodes = 2_000;

    private static void ValidateShape(CanvasObject item)
    {
        static bool Finite(double value, double limit) => double.IsFinite(value) && Math.Abs(value) <= limit;
        if (item.Nodes == null || item.Nodes.Length is < 2 or > MaxShapeNodes || !double.IsFinite(item.SourceWidth) || !double.IsFinite(item.SourceHeight) ||
            item.SourceWidth is <= 0 or > 4096 || item.SourceHeight is <= 0 or > 4096 ||
            (item.FillColor == null && item.StrokeColor == null) ||
            (item.FillColor != null && !HexColor.IsValid(item.FillColor)) || (item.StrokeColor != null && !HexColor.IsValid(item.StrokeColor)) ||
            !double.IsFinite(item.StrokeWidth) || item.StrokeWidth is < 0 or > 100 || (item.StrokeColor != null && item.StrokeWidth < 0.5) ||
            !IsValidLabel(item.SwapSet) || !double.IsFinite(item.TaperStart) || !double.IsFinite(item.TaperEnd) || item.TaperStart is < 0 or > 1 || item.TaperEnd is < 0 or > 1 ||
            item.Nodes.Any(n => n == null || !Finite(n.X, 8192) || !Finite(n.Y, 8192) || !Finite(n.InX, 8192) || !Finite(n.InY, 8192) || !Finite(n.OutX, 8192) || !Finite(n.OutY, 8192)))
            throw Invalid("Invalid shape object.");
        if (item.Layers != null && (item.Layers.Length > MaxShapeLayers || item.Layers.Any(layer => !IsValidLayer(layer))))
            throw Invalid("Invalid shape layer.");
    }

    private const int MaxShapeLayers = 24;

    private static bool IsValidLayer(ShapeLayer? layer)
    {
        static bool Finite(double value) => double.IsFinite(value) && Math.Abs(value) <= 8192;
        return layer?.Nodes != null && layer.Nodes.Length is >= 2 and <= MaxShapeNodes && (layer.Fill != null || layer.Stroke != null) &&
            (layer.Fill == null || HexColor.IsValid(layer.Fill)) && (layer.Stroke == null || HexColor.IsValid(layer.Stroke)) &&
            double.IsFinite(layer.StrokeWidth) && layer.StrokeWidth is >= 0 and <= 100 && (layer.Stroke == null || layer.StrokeWidth >= 0.1) &&
            double.IsFinite(layer.Opacity) && layer.Opacity is >= 0 and <= 1 &&
            layer.Nodes.All(n => n != null && Finite(n.X) && Finite(n.Y) && Finite(n.InX) && Finite(n.InY) && Finite(n.OutX) && Finite(n.OutY));
    }

    private const int MaxDrawingStrokes = 5_000;
    private const long MaxDrawingPoints = 250_000;

    private static void ValidateDrawing(CanvasObject item)
    {
        if (item.Strokes == null || item.Styles == null || item.Strokes.Length != item.Styles.Length || item.Strokes.Length > MaxDrawingStrokes ||
            !double.IsFinite(item.SourceWidth) || !double.IsFinite(item.SourceHeight) || item.SourceWidth is <= 0 or > 4096 || item.SourceHeight is <= 0 or > 4096 ||
            item.Styles.Any(style => !IsValidStyle(style) || !BrushOptionsValidator.IsValid(style.Brush)))
            throw Invalid("Invalid drawing object.");
        long points = 0;
        foreach (var stroke in item.Strokes)
        {
            if (stroke == null || stroke.Length == 0 || (points += stroke.Length) > MaxDrawingPoints ||
                stroke.Any(p => p == null || !double.IsFinite(p.X) || !double.IsFinite(p.Y) || Math.Abs(p.X) > 8192 || Math.Abs(p.Y) > 8192))
                throw Invalid("Invalid drawing object.");
        }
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

    private static bool IsValidLabel(string? label) => label == null || label.Length <= 100;

    private static bool IsValidStyle(InkStyle? style) =>
        style != null && IsValidLabel(style.Name) && IsValidLabel(style.Group) && style.Width is >= 0.5 and <= 100 && double.IsFinite(style.Opacity) && style.Opacity is >= 0.01 and <= 1 &&
        double.IsFinite(style.Hardness) && style.Hardness is >= 0 and <= 1 && HexColor.IsValid(style.Color) && StrokeDashes.IsValid(style.Dash);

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
