using System.Diagnostics;
using System.Globalization;
using SkiaSharp;

namespace Inklapse.Desktop;

public static class VideoExport
{
    public static string BundledEncoderPath => Path.Combine(AppContext.BaseDirectory, "tools", OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
    public static string ResolveEncoder()
    {
        if (File.Exists(BundledEncoderPath)) return BundledEncoderPath;
        if (System.Environment.GetEnvironmentVariable("PATH") is { } path)
        {
            var executable = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
            foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(directory, executable);
                if (File.Exists(candidate)) return candidate;
            }
        }
        throw new FileNotFoundException("FFmpeg is unavailable in this build. Install it for development, or use a packaged Inklapse release.", BundledEncoderPath);
    }
    public static async Task Export(ProjectFile project, string path, bool webm, int width, int crf, string encoder)
    {
        ProjectStorage.Validate(project);
        var height = width * 9 / 16;
        var temp = path + "." + Guid.NewGuid().ToString("N") + (webm ? ".webm" : ".mp4");
        var info = new ProcessStartInfo(encoder) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true };
        foreach (var arg in new[] { "-y", "-loglevel", "error", "-f", "image2pipe", "-vcodec", "png", "-framerate", project.Fps.ToString(CultureInfo.InvariantCulture), "-i", "pipe:0", "-an", "-c:v", webm ? "libvpx-vp9" : "libx264", "-crf", crf.ToString(), "-pix_fmt", "yuv420p" })
            info.ArgumentList.Add(arg);
        if (webm) { info.ArgumentList.Add("-b:v"); info.ArgumentList.Add("0"); }
        else { info.ArgumentList.Add("-movflags"); info.ArgumentList.Add("+faststart"); }
        info.ArgumentList.Add(temp);
        using var process = Process.Start(info) ?? throw new IOException("Could not start FFmpeg.");
        var errors = process.StandardError.ReadToEndAsync();
        try
        {
            using var bitmap = new SKBitmap(width, height);
            using var surface = new SKCanvas(bitmap);
            using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
            var durations = project.FrameDurations ?? Enumerable.Repeat(1, project.Frames.Length).ToArray();
            var starts = project.FrameStarts ?? PlaybackTiming.SequentialStarts(durations);
            for (var tick = 0; tick < PlaybackTiming.TotalTicks(starts, durations); tick++)
            {
                surface.Clear(SKColors.White);
                surface.Save();
                surface.Scale((float)width / project.Width);
                if (project.Background != null)
                    for (var backgroundIndex = 0; backgroundIndex < project.Background.Length; backgroundIndex++)
                        DrawStroke(project.Background[backgroundIndex], project.BackgroundStyles![backgroundIndex]);
                foreach (var frameIndex in PlaybackTiming.ActiveFramesAt(tick, starts, durations))
                {
                    for (var strokeIndex = 0; strokeIndex < project.Frames[frameIndex].Length; strokeIndex++)
                    {
                        var stroke = project.Frames[frameIndex][strokeIndex];
                        var style = project.StrokeStyles?[frameIndex][strokeIndex] ?? new InkStyle("#161923", 3);
                        DrawStroke(stroke, style);
                    }
                }
                void DrawStroke(InkPoint[] stroke, InkStyle style)
                {
                    paint.Color = SKColor.Parse(style.Color).WithAlpha((byte)Math.Round(255 * style.Opacity));
                    paint.StrokeWidth = (float)style.Width;
                    if (stroke.Length == 1) surface.DrawCircle((float)stroke[0].X, (float)stroke[0].Y, (float)style.Width / 2, paint);
                    for (var i = 1; i < stroke.Length; i++)
                        surface.DrawLine((float)stroke[i-1].X, (float)stroke[i-1].Y, (float)stroke[i].X, (float)stroke[i].Y, paint);
                }
                surface.Restore();
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                var png = data.ToArray();
                await process.StandardInput.BaseStream.WriteAsync(png);
            }
            process.StandardInput.Close();
            await process.WaitForExitAsync();
            var error = await errors;
            if (process.ExitCode != 0) throw new IOException("FFmpeg failed: " + error);
            File.Move(temp, path, true);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
