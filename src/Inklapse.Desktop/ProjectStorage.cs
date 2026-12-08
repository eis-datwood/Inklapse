using System.Text.Json;

namespace Inklapse.Desktop;
using SkiaSharp;

public sealed record InkPoint(double X, double Y);
public sealed record InkStyle(string Color, double Width, double Opacity = 1, double Hardness = 1);
public sealed record FrameExposure(int Frame, int Start, int Duration);
public sealed record CanvasObject(Guid Id, string Kind, double X, double Y, double Width, double Height, string? Text = null, string FontFamily = "Arial", double FontSize = 48, string Color = "#161923", string? PngBase64 = null, double Rotation = 0, string EndColor = "#FFFFFF");
public sealed record ProjectFile(int Version, int Width, int Height, double Fps, InkPoint[][][] Frames, int[]? FrameDurations = null, InkStyle[][]? StrokeStyles = null, InkPoint[][]? Background = null, InkStyle[]? BackgroundStyles = null, int[]? FrameStarts = null, FrameExposure[]? ExtraExposures = null, CanvasObject[][]? FrameObjects = null, CanvasObject[]? BackgroundObjects = null, bool[]? ExtendToEnd = null);

public static class ProjectStorage
{
    public static void Validate(ProjectFile project)
    {
        if (project.Version != 1) throw new InvalidDataException("This project version is not supported.");
        if (project.Width != 1280 || project.Height != 720)
            throw new InvalidDataException("This version supports 1280 × 720 projects.");
        if (!double.IsFinite(project.Fps) || project.Fps < 1 || project.Fps > 60 ||
            project.Frames == null || project.Frames.Length is < 1 or > 10000)
            throw new InvalidDataException("Invalid frame count or playback speed.");
        if (project.FrameDurations != null &&
            (project.FrameDurations.Length != project.Frames.Length ||
             project.FrameDurations.Any(duration => duration is < 1 or > 1001000)))
            throw new InvalidDataException("Invalid frame holds.");
        if (project.FrameStarts != null &&
            (project.FrameStarts.Length != project.Frames.Length || project.FrameStarts.Any(start => start is < 0 or > 1000000)))
            throw new InvalidDataException("Invalid frame positions.");
        if (project.ExtraExposures is { } extras &&
            (extras.Length > 100000 || extras.Any(clip => clip == null || clip.Frame < 0 || clip.Frame >= project.Frames.Length || clip.Start is < 0 or > 1000000 || clip.Duration is < 1 or > 1001000)))
            throw new InvalidDataException("Invalid repeated frame exposures.");
        if (project.ExtendToEnd != null && project.ExtendToEnd.Length != project.Frames.Length)
            throw new InvalidDataException("Invalid row hold settings.");
        if (project.FrameObjects != null || project.BackgroundObjects != null)
        {
            var objectFrames = project.FrameObjects;
            var backgroundObjects = project.BackgroundObjects ?? Array.Empty<CanvasObject>();
            if (objectFrames != null && (objectFrames.Length != project.Frames.Length || objectFrames.Any(items => items == null)) ||
                (objectFrames?.Sum(items => items.Length) ?? 0) + backgroundObjects.Length > 10000)
                throw new InvalidDataException("Invalid frame objects.");
            long imageBytes = 0;
            var ids = new HashSet<Guid>();
            foreach (var item in (objectFrames?.SelectMany(items => items) ?? Enumerable.Empty<CanvasObject>()).Concat(backgroundObjects))
            {
                if (item == null || item.Id == Guid.Empty || !ids.Add(item.Id) || item.Kind is not ("Text" or "Image" or "Gradient") ||
                    !double.IsFinite(item.X) || !double.IsFinite(item.Y) || !double.IsFinite(item.Width) || !double.IsFinite(item.Height) || !double.IsFinite(item.Rotation) || Math.Abs(item.Rotation) > 36000 ||
                    item.X < 0 || item.Y < 0 || item.Width < 10 || item.Height < 10 || item.X + item.Width > project.Width + 0.001 || item.Y + item.Height > project.Height + 0.001)
                    throw new InvalidDataException("Invalid object bounds or identity.");
                if (item.Kind == "Text")
                {
                    if (item.Text == null || item.Text.Length > 10000 || item.FontFamily == null || item.FontFamily.Length is < 1 or > 100 ||
                        !double.IsFinite(item.FontSize) || item.FontSize is < 6 or > 300 ||
                        !System.Text.RegularExpressions.Regex.IsMatch(item.Color, "^#[0-9A-Fa-f]{6}$"))
                        throw new InvalidDataException("Invalid text object.");
                }
                else if (item.Kind == "Gradient")
                {
                    if (item.Color == null || item.EndColor == null || !System.Text.RegularExpressions.Regex.IsMatch(item.Color, "^#[0-9A-Fa-f]{6}$") ||
                        !System.Text.RegularExpressions.Regex.IsMatch(item.EndColor, "^#[0-9A-Fa-f]{6}$"))
                        throw new InvalidDataException("Invalid gradient colors.");
                }
                else
                {
                    if (item.PngBase64 == null || item.PngBase64.Length > 24_000_000) throw new InvalidDataException("Invalid image object.");
                    byte[] bytes;
                    try { bytes = Convert.FromBase64String(item.PngBase64); }
                    catch (FormatException) { throw new InvalidDataException("Invalid image encoding."); }
                    imageBytes += bytes.Length;
                    if (imageBytes > 40_000_000 || bytes.Length < 8 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                        throw new InvalidDataException("Invalid embedded PNG image.");
                    using var imageStream = new MemoryStream(bytes);
                    using var codec = SKCodec.Create(imageStream);
                    if (codec == null || codec.Info.Width is < 1 or > 8192 || codec.Info.Height is < 1 or > 8192 || (long)codec.Info.Width * codec.Info.Height > 32_000_000)
                        throw new InvalidDataException("Invalid embedded image dimensions.");
                }
            }
        }
        if (project.StrokeStyles != null &&
            (project.StrokeStyles.Length != project.Frames.Length ||
             project.StrokeStyles.Where((styles, i) => styles == null || styles.Length != project.Frames[i].Length)
                 .Any() || project.StrokeStyles.SelectMany(styles => styles).Any(style =>
                     style == null || style.Width is < 0.5 or > 100 || style.Opacity is < 0.01 or > 1 || !double.IsFinite(style.Opacity) || style.Hardness is < 0 or > 1 || !double.IsFinite(style.Hardness) || !System.Text.RegularExpressions.Regex.IsMatch(style.Color, "^#[0-9A-Fa-f]{6}$"))))
            throw new InvalidDataException("Invalid brush styles.");
        if (project.Background != null && (project.BackgroundStyles == null || project.Background.Length != project.BackgroundStyles.Length))
            throw new InvalidDataException("Invalid background layer.");
        if (project.BackgroundStyles != null && (project.Background == null || project.BackgroundStyles.Any(style =>
                style == null || style.Width is < 0.5 or > 100 || style.Opacity is < 0.01 or > 1 || !double.IsFinite(style.Opacity) || style.Hardness is < 0 or > 1 || !double.IsFinite(style.Hardness) ||
                !System.Text.RegularExpressions.Regex.IsMatch(style.Color, "^#[0-9A-Fa-f]{6}$"))))
            throw new InvalidDataException("Invalid background styles.");
        long points = 0;
        foreach (var frame in project.Frames.Append(project.Background ?? Array.Empty<InkPoint[]>()))
        {
            if (frame == null) throw new InvalidDataException("A frame is missing.");
            foreach (var stroke in frame)
            {
                if (stroke == null || stroke.Length == 0) throw new InvalidDataException("Invalid stroke.");
                points += stroke.Length;
                if (points > 2000000) throw new InvalidDataException("Project exceeds the supported point limit.");
                foreach (var point in stroke)
                    if (point == null || !double.IsFinite(point.X) || !double.IsFinite(point.Y) ||
                        point.X < 0 || point.X > project.Width || point.Y < 0 || point.Y > project.Height)
                        throw new InvalidDataException("Invalid drawing coordinates.");
            }
        }
    }

    public static async Task<ProjectFile> LoadAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        if (stream.Length > 64 * 1024 * 1024) throw new InvalidDataException("Project exceeds the 64 MB size limit.");
        var project = await JsonSerializer.DeserializeAsync<ProjectFile>(stream)
            ?? throw new InvalidDataException("The project is empty.");
        Validate(project);
        return project;
    }

    public static async Task SaveAsync(string path, ProjectFile project)
    {
        Validate(project);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                await JsonSerializer.SerializeAsync(stream, project);
                await stream.FlushAsync();
                if (stream.Length > 64 * 1024 * 1024)
                    throw new InvalidDataException("Project exceeds the 64 MB size limit.");
            }
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
