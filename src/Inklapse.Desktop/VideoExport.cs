using System.Diagnostics;
using System.Globalization;
using SkiaSharp;

namespace Inklapse.Desktop;

public static class VideoExport
{
    public static int DeliveryFrameRate(double animationFps) => animationFps > 30 ? 60 : 30;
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
        var inputFrameRate = project.Fps.ToString(CultureInfo.InvariantCulture);
        var deliveryFrameRate = DeliveryFrameRate(project.Fps).ToString(CultureInfo.InvariantCulture);
        foreach (var arg in new[] { "-y", "-loglevel", "error", "-f", "image2pipe", "-vcodec", "png", "-framerate", inputFrameRate, "-i", "pipe:0", "-vf", "fps=" + deliveryFrameRate, "-an", "-c:v", webm ? "libvpx-vp9" : "libx264", "-crf", crf.ToString(CultureInfo.InvariantCulture), "-pix_fmt", "yuv420p", "-r", deliveryFrameRate, "-fps_mode", "cfr", "-g", (DeliveryFrameRate(project.Fps) * 2).ToString(CultureInfo.InvariantCulture) })
            info.ArgumentList.Add(arg);
        if (webm) { info.ArgumentList.Add("-b:v"); info.ArgumentList.Add("0"); }
        else
        {
            foreach (var arg in new[] { "-profile:v", "baseline", "-bf", "0", "-movflags", "+faststart" })
                info.ArgumentList.Add(arg);
        }
        info.ArgumentList.Add(temp);
        using var process = Process.Start(info) ?? throw new IOException("Could not start FFmpeg.");
        var errors = process.StandardError.ReadToEndAsync();
        var images = new Dictionary<Guid, SKBitmap>();
        try
        {
            using var bitmap = new SKBitmap(width, height);
            using var surface = new SKCanvas(bitmap);
            using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
            var clips = PlaybackTiming.Exposures(project);
            for (var tick = 0; tick < PlaybackTiming.TotalTicks(clips); tick++)
            {
                surface.Clear(SKColors.White);
                surface.Save();
                surface.Scale((float)width / project.Width);
                if (project.Background != null)
                    for (var backgroundIndex = 0; backgroundIndex < project.Background.Length; backgroundIndex++)
                        DrawStroke(project.Background[backgroundIndex], project.BackgroundStyles![backgroundIndex]);
                if (project.BackgroundObjects != null)
                    foreach (var item in project.BackgroundObjects) DrawObject(item);
                foreach (var frameIndex in PlaybackTiming.ActiveFramesAt(tick, clips))
                {
                    for (var strokeIndex = 0; strokeIndex < project.Frames[frameIndex].Length; strokeIndex++)
                    {
                        var stroke = project.Frames[frameIndex][strokeIndex];
                        var style = project.StrokeStyles?[frameIndex][strokeIndex] ?? new InkStyle("#161923", 3);
                        DrawStroke(stroke, style);
                    }
                    if (project.FrameObjects != null)
                        foreach (var item in project.FrameObjects[frameIndex]) DrawObject(item);
                }
                void DrawObject(CanvasObject item)
                {
                    var rect = new SKRect((float)item.X, (float)item.Y, (float)(item.X + item.Width), (float)(item.Y + item.Height));
                    surface.Save();
                    surface.RotateDegrees((float)item.Rotation, rect.MidX, rect.MidY);
                    if (item.Kind == "Image" && item.PngBase64 != null)
                    {
                        if (!images.TryGetValue(item.Id, out var bitmapImage))
                        {
                            bitmapImage = SKBitmap.Decode(Convert.FromBase64String(item.PngBase64)) ?? throw new InvalidDataException("Could not decode embedded image.");
                            images[item.Id] = bitmapImage;
                        }
                        surface.DrawBitmap(bitmapImage, rect);
                    }
                    else if (item.Kind == "Text")
                    {
                        using var typeface = SKTypeface.FromFamilyName(item.FontFamily);
                        using var font = new SKFont(typeface, (float)item.FontSize);
                        paint.Color = SKColor.Parse(item.Color);
                        paint.Style = SKPaintStyle.Fill;
                        surface.Save();
                        surface.ClipRect(rect);
                        var y = (float)(item.Y + item.FontSize);
                        foreach (var line in (item.Text ?? "").Split('\n'))
                        {
                            surface.DrawText(line, (float)item.X, y, font, paint);
                            y += (float)(item.FontSize * 1.2);
                            if (y > rect.Bottom + item.FontSize) break;
                        }
                        surface.Restore();
                    }
                    else if (item.Kind == "Gradient")
                    {
                        using var shader = SKShader.CreateLinearGradient(new SKPoint(rect.Left, rect.Top), new SKPoint(rect.Right, rect.Bottom),
                            new[] { SKColor.Parse(item.Color), SKColor.Parse(item.EndColor) }, null, SKShaderTileMode.Clamp);
                        using var gradientPaint = new SKPaint { IsAntialias = true, Shader = shader };
                        surface.DrawRect(rect, gradientPaint);
                    }
                    surface.Restore();
                }
                void DrawStroke(InkPoint[] stroke, InkStyle style)
                {
                    var color = SKColor.Parse(style.Color);
                    var soft = style.Hardness < 0.99;
                    using var path = new SKPath();
                    path.MoveTo((float)stroke[0].X, (float)stroke[0].Y);
                    for (var i = 1; i < stroke.Length; i++) path.LineTo((float)stroke[i].X, (float)stroke[i].Y);
                    void Layer(double widthFactor, double opacity)
                    {
                        paint.Color = color.WithAlpha((byte)Math.Round(255 * style.Opacity * opacity));
                        paint.StrokeWidth = (float)(style.Width * widthFactor);
                        paint.Style = stroke.Length == 1 ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
                        paint.StrokeJoin = SKStrokeJoin.Round;
                        if (stroke.Length == 1) surface.DrawCircle((float)stroke[0].X, (float)stroke[0].Y, paint.StrokeWidth / 2, paint);
                        else surface.DrawPath(path, paint);
                    }
                    if (soft) { Layer(1, 0.12); Layer(0.76, 0.25); }
                    Layer(soft ? 0.3 + 0.7 * style.Hardness : 1, soft ? 0.63 : 1);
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
            foreach (var image in images.Values) image.Dispose();
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
