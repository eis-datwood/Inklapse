using System.Text.Json;

namespace Inklapse.Desktop;

public sealed record InkPoint(double X, double Y);
public sealed record InkStyle(string Color, double Width, double Opacity = 1);
public sealed record FrameExposure(int Frame, int Start, int Duration);
public sealed record ProjectFile(int Version, int Width, int Height, double Fps, InkPoint[][][] Frames, int[]? FrameDurations = null, InkStyle[][]? StrokeStyles = null, InkPoint[][]? Background = null, InkStyle[]? BackgroundStyles = null, int[]? FrameStarts = null, FrameExposure[]? ExtraExposures = null);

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
             project.FrameDurations.Any(duration => duration is < 1 or > 1000)))
            throw new InvalidDataException("Invalid frame holds.");
        if (project.FrameStarts != null &&
            (project.FrameStarts.Length != project.Frames.Length || project.FrameStarts.Any(start => start is < 0 or > 1000000)))
            throw new InvalidDataException("Invalid frame positions.");
        if (project.ExtraExposures is { } extras &&
            (extras.Length > 100000 || extras.Any(clip => clip == null || clip.Frame < 0 || clip.Frame >= project.Frames.Length || clip.Start is < 0 or > 1000000 || clip.Duration is < 1 or > 1000)))
            throw new InvalidDataException("Invalid repeated frame exposures.");
        if (project.StrokeStyles != null &&
            (project.StrokeStyles.Length != project.Frames.Length ||
             project.StrokeStyles.Where((styles, i) => styles == null || styles.Length != project.Frames[i].Length)
                 .Any() || project.StrokeStyles.SelectMany(styles => styles).Any(style =>
                     style == null || style.Width is < 0.5 or > 100 || style.Opacity is < 0.01 or > 1 || !double.IsFinite(style.Opacity) || !System.Text.RegularExpressions.Regex.IsMatch(style.Color, "^#[0-9A-Fa-f]{6}$"))))
            throw new InvalidDataException("Invalid brush styles.");
        if (project.Background != null && (project.BackgroundStyles == null || project.Background.Length != project.BackgroundStyles.Length))
            throw new InvalidDataException("Invalid background layer.");
        if (project.BackgroundStyles != null && (project.Background == null || project.BackgroundStyles.Any(style =>
                style == null || style.Width is < 0.5 or > 100 || style.Opacity is < 0.01 or > 1 || !double.IsFinite(style.Opacity) ||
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
