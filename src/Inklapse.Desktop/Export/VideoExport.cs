using Inklapse.Core.Animation;
using System.Diagnostics;
using System.Globalization;
using SkiaSharp;

namespace Inklapse.Desktop.Export;

public static class VideoExport
{
    public static int DeliveryFrameRate(double animationFps) => animationFps > 30 ? 60 : 30;

    /// <summary>GIF viewers handle fast GIFs badly, so a GIF plays at the animation's own speed, but never faster than this.</summary>
    public const double MaxGifFrameRate = 25;

    public static double GifFrameRate(double animationFps) => Math.Min(animationFps, MaxGifFrameRate);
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
    /// <summary>The Skia equivalent of <see cref="GradientBrushes"/>, so exported video matches the canvas.</summary>
    private static SKShader GradientShader(CanvasObject item, SKRect rect)
    {
        var colors = GradientCatalog.ColorsOf(item);
        if (item.GradientType == "Reflected") colors = GradientCatalog.Mirrored(colors);
        var skColors = colors.Select(SKColor.Parse).ToArray();
        var center = new SKPoint(rect.MidX, rect.MidY);
        switch (item.GradientType)
        {
            case "Radial":
                return SKShader.CreateRadialGradient(new SKPoint(0, 0), 1f, skColors, null, SKShaderTileMode.Clamp,
                    SKMatrix.CreateScale(rect.Width / 2, rect.Height / 2).PostConcat(SKMatrix.CreateTranslation(center.X, center.Y)));
            case "Angle":
                return SKShader.CreateSweepGradient(center, skColors, null, SKShaderTileMode.Clamp, 0, 360,
                    SKMatrix.CreateRotationDegrees(-90, center.X, center.Y));
            default:
                return SKShader.CreateLinearGradient(new SKPoint(rect.Left, rect.Top), new SKPoint(rect.Right, rect.Bottom), skColors, null, SKShaderTileMode.Clamp);
        }
    }

    /// <summary>
    /// Renders one frame's lines at the project's size and reports which pixels are drawn (not transparent). Fills and gradient
    /// objects are left out, so the paint bucket can flood the area they cover.
    /// </summary>
    public static bool[] RenderLineMask(ProjectFile project, int frameIndex)
    {
        using var bitmap = new SKBitmap(project.Width, project.Height);
        using var surface = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        var images = new Dictionary<Guid, SKBitmap>();
        try
        {
            new FrameRenderer(project, surface, paint, images, linesOnly: true).DrawLines(frameIndex);
            return bitmap.Pixels.Select(pixel => pixel.Alpha >= 24).ToArray();
        }
        finally
        {
            foreach (var image in images.Values) image.Dispose();
        }
    }

    private static readonly Dictionary<Guid, SKBitmap> layerImages = new();

    /// <summary>
    /// Draws one layer on its own onto a transparent canvas scaled to fit the page, with its opacity and mask applied but not its blend
    /// mode (the screen applies that when it lays the picture over the page).
    /// </summary>
    public static void DrawLayerOnly(SKCanvas canvas, ProjectLayer layer, int width, int height, IReadOnlyList<int> frames, float scale, bool ignoreMask, double tick = 0)
    {
        if (layerImages.Count > 64) { foreach (var image in layerImages.Values) image.Dispose(); layerImages.Clear(); }
        var content = ignoreMask
            ? layer.Content.Select(part => part with { Objects = part.Objects.Where(item => item.Kind != ObjectKinds.Mask).ToArray() }).ToArray()
            : layer.Content;
        var single = layer with { BlendMode = BlendModes.Normal, Content = content, Visible = true };
        var project = new ProjectFile(ProjectLayers.CurrentVersion, width, height, 1, Array.Empty<InkPoint[][]>(), Layers: new[] { single });
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        canvas.Clear(SKColors.Transparent);
        canvas.Save();
        canvas.Scale(scale);
        new FrameRenderer(project, canvas, paint, layerImages) { Tick = tick }.DrawSingleLayer(frames);
        canvas.Restore();
    }

    public static Task Export(ProjectFile project, string path, bool webm, int width, int crf, string encoder) =>
        Export(project, path, webm ? ExportFormat.WebM : ExportFormat.Mp4, width, crf, encoder);

    public static async Task Export(ProjectFile project, string path, ExportFormat format, int width, int crf, string encoder)
    {
        ProjectStorage.Validate(project);
        var height = width * 9 / 16;
        var temp = path + "." + Guid.NewGuid().ToString("N") + "." + ExportFormats.Extension(format);
        var info = BuildEncoderStartInfo(project, encoder, format, crf, temp);
        using var process = Process.Start(info) ?? throw new IOException("Could not start FFmpeg.");
        var errors = process.StandardError.ReadToEndAsync();
        var images = new Dictionary<Guid, SKBitmap>();
        try
        {
            await PipeFrames(project, process, images, width, height);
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

    // ---- FFmpeg process setup ----

    /// <summary>Builds the ffmpeg command line: PNG frames in on stdin, H.264 (mp4) or VP9 (webm) out to <paramref name="output"/>.</summary>
    private static ProcessStartInfo BuildEncoderStartInfo(ProjectFile project, string encoder, ExportFormat format, int crf, string output)
    {
        var info = new ProcessStartInfo(encoder) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true };
        if (format == ExportFormat.Gif) return AddGifArguments(info, project, output);
        var webm = format == ExportFormat.WebM;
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
        info.ArgumentList.Add(output);
        return info;
    }

    /// <summary>
    /// An animated GIF that loops forever. GIFs hold only 256 colours, so ffmpeg first builds the best palette for this
    /// animation (palettegen over every pixel, so large unchanging backgrounds keep their colours), then uses it (paletteuse) with light ordered dithering.
    /// </summary>
    private static ProcessStartInfo AddGifArguments(ProcessStartInfo info, ProjectFile project, string output)
    {
        var rate = GifFrameRate(project.Fps).ToString(CultureInfo.InvariantCulture);
        var filter = $"fps={rate},split[a][b];[a]palettegen=stats_mode=full[palette];[b][palette]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle";
        foreach (var arg in new[] { "-y", "-loglevel", "error", "-f", "image2pipe", "-vcodec", "png", "-framerate", project.Fps.ToString(CultureInfo.InvariantCulture), "-i", "pipe:0",
                                    "-an", "-vf", filter, "-loop", "0", "-f", "gif", output })
            info.ArgumentList.Add(arg);
        return info;
    }

    /// <summary>Renders every timeline tick and writes each frame as a PNG to the encoder's stdin.</summary>
    private static async Task PipeFrames(ProjectFile project, Process process, Dictionary<Guid, SKBitmap> images, int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var surface = new SKCanvas(bitmap);
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round };
        var renderer = new FrameRenderer(project, surface, paint, images);
        var clips = PlaybackTiming.Exposures(project);
        for (var tick = 0; tick < PlaybackTiming.TotalTicks(clips); tick++)
        {
            renderer.DrawTick(tick, clips, width);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            var png = data.ToArray();
            await process.StandardInput.BaseStream.WriteAsync(png);
        }
    }

    // ---- Frame rendering ----

    /// <summary>Draws one timeline tick (background, then every active frame's strokes and objects) onto a Skia canvas.</summary>
    private sealed class FrameRenderer(ProjectFile project, SKCanvas surface, SKPaint paint, Dictionary<Guid, SKBitmap> images, bool linesOnly = false)
    {
        /// <summary>Draws just the lines (strokes, text, images) of one frame on a transparent surface, for the paint bucket.</summary>
        public void DrawLines(int frameIndex)
        {
            surface.Clear(SKColors.Transparent);
            DrawLayers(new[] { frameIndex });
        }

        /// <summary>Draws the project's layers over whatever the canvas already holds (the on-screen blended and masked layers use it for one layer).</summary>
        public void DrawSingleLayer(IEnumerable<int> activeFrames) => DrawLayers(activeFrames);

        /// <summary>The timeline tick being drawn: animated objects are posed for it.</summary>
        public double Tick { get; set; }

        public void DrawTick(int tick, FrameExposure[] clips, int outputWidth)
        {
            surface.Clear(SKColors.White);
            Tick = tick;
            surface.Save();
            surface.Scale((float)outputWidth / project.Width);
            DrawLayers(PlaybackTiming.ActiveFramesAt(tick, clips));
            surface.Restore();
        }

        /// <summary>
        /// Draws every visible layer, bottom to top. A shared layer shows its one drawing; any other layer shows the content of each
        /// frame that is on screen. A layer's opacity fades it as a whole.
        /// </summary>
        private void DrawLayers(IEnumerable<int> activeFrames)
        {
            var frames = activeFrames.ToArray();
            foreach (var layer in ProjectLayers.Of(project))
            {
                if (!layer.Visible) continue;
                var blend = BlendMapping.ToSkia(layer.BlendMode);
                var grouped = layer.Opacity < 0.999 || blend != SKBlendMode.SrcOver;
                using var fade = new SKPaint { Color = new SKColor(255, 255, 255, (byte)Math.Round(255 * layer.Opacity)), BlendMode = blend };
                if (grouped) surface.SaveLayer(fade);
                foreach (var frame in layer.Shared ? new[] { 0 } : frames) DrawContent(layer.Content[frame]);
                if (grouped) surface.Restore();
            }
        }

        /// <summary>Draws one drawing of a layer, cut by the layer's mask when it has one (the mask starts fully visible).</summary>
        private void DrawContent(LayerContent content)
        {
            var masks = content.Objects.Where(item => item.Kind == ObjectKinds.Mask).ToList();
            if (masks.Count == 0) { DrawLayer(content.Strokes, index => content.Styles[index], content.Objects); return; }
            surface.SaveLayer();
            DrawLayer(content.Strokes, index => content.Styles[index], content.Objects);
            using var keep = new SKPaint { BlendMode = SKBlendMode.DstIn };
            surface.SaveLayer(keep);
            surface.Clear(SKColors.White);
            foreach (var mask in masks) EraseRenderer.Apply(surface, mask, mask.MaskReveal);
            surface.Restore();
            surface.Restore();
        }

        /// <summary>
        /// Draws one layer bottom to top: objects behind everything, then the strokes with other objects slotted in where they were
        /// added, then objects in front. Eraser marks are applied in the order they were made: each cuts away only what existed at the
        /// time, so strokes drawn after an erase stay visible.
        /// </summary>
        private void DrawLayer(InkPoint[][] strokes, Func<int, InkStyle> styleOf, IEnumerable<CanvasObject>? items)
        {
            var all = ObjectAnimator.Pose((items ?? Enumerable.Empty<CanvasObject>()).ToList(), Tick).ToList();
            posed = all;
            var objects = all.Where(item => !ObjectKinds.IsMark(item.Kind) && (!linesOnly || IsLine(item, strokes.Length))).ToList();
            var marks = all.Where(item => item.Kind == ObjectKinds.Erase)
                .OrderBy(mark => ErasePath.StrokesAffected(mark.EraseAfterStrokes, strokes.Length)).ToList();

            DrawObjectsAt(objects, strokes.Length, 0);
            if (marks.Count > 0) surface.SaveLayer();
            var next = 0;
            for (var index = 0; index < strokes.Length; index++)
            {
                while (next < marks.Count && ErasePath.StrokesAffected(marks[next].EraseAfterStrokes, strokes.Length) <= index) EraseRenderer.Apply(surface, marks[next++]);
                if (index > 0) DrawObjectsAt(objects, strokes.Length, index);
                DrawStroke(strokes[index], styleOf(index));
            }
            while (next < marks.Count) EraseRenderer.Apply(surface, marks[next++]);
            if (strokes.Length > 0) DrawObjectsAt(objects, strokes.Length, strokes.Length);
            if (marks.Count > 0) surface.Restore();
        }

        /// <summary>For the paint bucket: only things that act as lines count. Fills and gradients never do, and neither do images behind the strokes.</summary>
        private static bool IsLine(CanvasObject item, int strokeCount) =>
            item.Kind == ObjectKinds.Text || (item.Kind == ObjectKinds.Image && ObjectKinds.StackPosition(item, strokeCount) > 0);

        private void DrawObjectsAt(List<CanvasObject> objects, int strokeCount, int position)
        {
            foreach (var item in objects.Where(item => ObjectKinds.StackPosition(item, strokeCount) == position)) DrawObject(item);
        }

        // ---- Objects (image / text / gradient) ----

        private List<CanvasObject> posed = new();

        /// <summary>Limits drawing to where the parent shape is, for a shape clipped to its parent. The clip is set up in the parent's space and the transform put back.</summary>
        private bool PushParentClip(CanvasObject item)
        {
            if (!item.ClipToParent || item.Parent is not { } parentId) return false;
            var parent = posed.FirstOrDefault(other => other.Id == parentId);
            if (parent is not { Kind: ObjectKinds.Shape, Nodes: not null } || parent.SourceWidth <= 0 || parent.SourceHeight <= 0) return false;
            surface.Save();
            var saved = surface.TotalMatrix;
            surface.RotateDegrees((float)parent.Rotation, (float)(parent.X + parent.Width / 2), (float)(parent.Y + parent.Height / 2));
            surface.Translate((float)parent.X, (float)parent.Y);
            surface.Scale((float)(parent.Width / parent.SourceWidth), (float)(parent.Height / parent.SourceHeight));
            using (var path = ShapePath(parent)) surface.ClipPath(path, SKClipOperation.Intersect, true);
            surface.SetMatrix(saved);
            return true;
        }

        private void DrawObject(CanvasObject item)
        {
            if (item.Hidden) return;
            var clipped = PushParentClip(item);
            try { DrawObjectBody(item); }
            finally { if (clipped) surface.Restore(); }
        }

        private void DrawObjectBody(CanvasObject item)
        {
            if (linesOnly && item.Kind == ObjectKinds.Gradient) return;
            var rect = new SKRect((float)item.X, (float)item.Y, (float)(item.X + item.Width), (float)(item.Y + item.Height));
            surface.Save();
            surface.RotateDegrees((float)item.Rotation, rect.MidX, rect.MidY);
            // An object faded by its Opacity tween is drawn as a group so overlapping parts do not show through each other.
            using var fade = new SKPaint { Color = new SKColor(255, 255, 255, (byte)Math.Round(255 * item.Opacity)) };
            if (item.Opacity < 0.999) surface.SaveLayer(fade);
            if (item.Kind is ObjectKinds.Image or ObjectKinds.Fill && item.PngBase64 != null) DrawImageObject(item, rect);
            else if (item.Kind == "Text") DrawTextObject(item, rect);
            else if (item.Kind == "Gradient") DrawGradientObject(item, rect);
            else if (item.Kind == ObjectKinds.Drawing && item.Strokes != null && item.Styles != null && item.SourceWidth > 0 && item.SourceHeight > 0)
            {
                // Strokes in the object's own space, scaled to its box.
                surface.Save();
                surface.Translate(rect.Left, rect.Top);
                surface.Scale((float)(item.Width / item.SourceWidth), (float)(item.Height / item.SourceHeight));
                for (var i = 0; i < item.Strokes.Length; i++) DrawStroke(item.Strokes[i], item.Styles[i]);
                surface.Restore();
            }
            else if (item.Kind == ObjectKinds.Shape && item.Nodes != null && item.SourceWidth > 0 && item.SourceHeight > 0)
                DrawShapeObject(item, rect);
            if (item.Opacity < 0.999) surface.Restore();
            surface.Restore();
        }

        /// <summary>Draws a Bezier shape: its path in the object's own space scaled to the box, filled and then outlined.</summary>
        private static SKPath ShapePath(CanvasObject item) => PathOf(item.Nodes!, item.PathClosed);

        private static SKPath PathOf(PathNode[] nodes, bool closed)
        {
            var path = new SKPath();
            path.MoveTo((float)nodes[0].X, (float)nodes[0].Y);
            for (var s = 0; s < BezierShapes.SegmentCount(nodes, closed); s++)
            {
                var a = nodes[s];
                var b = nodes[(s + 1) % nodes.Length];
                if (a.OutX == 0 && a.OutY == 0 && b.InX == 0 && b.InY == 0) path.LineTo((float)b.X, (float)b.Y);
                else path.CubicTo((float)(a.X + a.OutX), (float)(a.Y + a.OutY), (float)(b.X + b.InX), (float)(b.Y + b.InY), (float)b.X, (float)b.Y);
            }
            if (closed) path.Close();
            return path;
        }

        private void DrawShapeObject(CanvasObject item, SKRect rect)
        {
            using var path = ShapePath(item);
            surface.Save();
            surface.Translate(rect.Left, rect.Top);
            surface.Scale(rect.Width / (float)item.SourceWidth, rect.Height / (float)item.SourceHeight);
            if (item.FillColor != null)
            {
                paint.Style = SKPaintStyle.Fill;
                paint.Color = SKColor.Parse(item.FillColor);
                paint.PathEffect = null;
                surface.DrawPath(path, paint);
            }
            if (BezierShapes.IsTapered(item))
            {
                // A tapered stroke is a filled polygon whose width changes along its length.
                var polygon = BezierShapes.TaperedStroke(item.Nodes!, item.StrokeWidth, item.TaperStart, item.TaperEnd);
                if (polygon.Count > 2)
                {
                    using var taper = new SKPath();
                    taper.MoveTo((float)polygon[0].X, (float)polygon[0].Y);
                    foreach (var p in polygon.Skip(1)) taper.LineTo((float)p.X, (float)p.Y);
                    taper.Close();
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = SKColor.Parse(item.StrokeColor!);
                    surface.DrawPath(taper, paint);
                }
            }
            else if (item.StrokeColor != null && item.StrokeWidth > 0)
            {
                paint.Style = SKPaintStyle.Stroke;
                paint.Color = SKColor.Parse(item.StrokeColor);
                paint.StrokeWidth = (float)item.StrokeWidth;
                paint.StrokeJoin = SKStrokeJoin.Round;
                paint.StrokeCap = SKStrokeCap.Round;
                surface.DrawPath(path, paint);
            }
            if (item.Layers != null)
                foreach (var layer in item.Layers)
                {
                    using var layerPath = PathOf(layer.Nodes, layer.Closed);
                    var alpha = (byte)Math.Clamp(Math.Round(layer.Opacity * 255), 0, 255);
                    if (layer.Fill != null)
                    {
                        paint.Style = SKPaintStyle.Fill;
                        paint.Color = SKColor.Parse(layer.Fill).WithAlpha(alpha);
                        paint.PathEffect = null;
                        surface.DrawPath(layerPath, paint);
                    }
                    if (layer.Stroke != null && layer.StrokeWidth > 0)
                    {
                        paint.Style = SKPaintStyle.Stroke;
                        paint.Color = SKColor.Parse(layer.Stroke).WithAlpha(alpha);
                        paint.StrokeWidth = (float)layer.StrokeWidth;
                        paint.StrokeJoin = SKStrokeJoin.Round;
                        paint.StrokeCap = SKStrokeCap.Round;
                        surface.DrawPath(layerPath, paint);
                    }
                }
            surface.Restore();
        }

        /// <summary>Draws an embedded PNG, decoding it once and caching it by object id.</summary>
        private void DrawImageObject(CanvasObject item, SKRect rect)
        {
            if (!images.TryGetValue(item.Id, out var bitmapImage))
            {
                bitmapImage = SKBitmap.Decode(Convert.FromBase64String(item.PngBase64!)) ?? throw new InvalidDataException("Could not decode embedded image.");
                images[item.Id] = bitmapImage;
            }
            surface.DrawBitmap(bitmapImage, rect);
        }

        /// <summary>Draws multi-line text clipped to the object's rectangle.</summary>
        private void DrawTextObject(CanvasObject item, SKRect rect)
        {
            using var typeface = SKTypeface.FromFamilyName(item.FontFamily);
            using var font = new SKFont(typeface, (float)item.FontSize);
            paint.Color = SKColor.Parse(item.Color);
            paint.Style = SKPaintStyle.Fill;
            surface.Save();
            surface.ClipRect(rect);
            if (item.Vertical)
            {
                foreach (var (glyph, centre, top) in TextLayout.VerticalGlyphs(item.Text, item.X + item.Width, item.Y, item.FontSize))
                    surface.DrawText(glyph, (float)(centre - font.MeasureText(glyph) / 2), (float)(top + item.FontSize), font, paint);
            }
            else
            {
                foreach (var (line, top) in TextLayout.Lines(item.Text, item.Y, item.FontSize))
                {
                    if (top > rect.Bottom) break;
                    surface.DrawText(line, (float)item.X, (float)(top + item.FontSize), font, paint);
                }
            }
            surface.Restore();
        }

        private void DrawGradientObject(CanvasObject item, SKRect rect)
        {
            using var shader = GradientShader(item, rect);
            using var gradientPaint = new SKPaint { IsAntialias = true, Shader = shader };
            surface.DrawRect(rect, gradientPaint);
        }

        // ---- Strokes ----

        private void DrawStroke(InkPoint[] stroke, InkStyle style)
        {
            if (style.Brush != null) DrawBrushStroke(stroke, style);
            else DrawPlainStroke(stroke, style);
        }

        /// <summary>Draws a dab-based brush stroke into an opacity layer, then applies any texture masks to that layer.</summary>
        private void DrawBrushStroke(InkPoint[] stroke, InkStyle style)
        {
            var dabs = BrushEngine.Generate(stroke.Select(p => (p.X, p.Y)).ToList(), style);
            using var layer = new SKPaint { Color = new SKColor(255, 255, 255, (byte)Math.Round(255 * BrushEngine.GroupOpacity(style))) };
            surface.SaveLayer(layer);
            foreach (var dab in dabs) DrawDab(dab, style);
            ApplyTextureMasks(style);
            surface.Restore();
        }

        /// <summary>Draws one brush dab: a custom outline shape, or a (soft) radial-gradient circle.</summary>
        private void DrawDab(Stamp dab, InkStyle style)
        {
            surface.Save();
            surface.Translate((float)dab.X, (float)dab.Y);
            surface.RotateDegrees((float)dab.Angle);
            surface.Scale((float)(dab.Diameter / 2), (float)(dab.Diameter / 2 * dab.Roundness));
            var dabColor = new SKColor(dab.R, dab.G, dab.B, (byte)Math.Round(255 * dab.Alpha));
            if (dab.Shape != 0) DrawShapeDab(dab, dabColor);
            else DrawRoundDab(style, dabColor);
            surface.Restore();
        }

        private void DrawShapeDab(Stamp dab, SKColor dabColor)
        {
            using var shapePath = new SKPath();
            var outline = BrushCatalog.ShapePoints(dab.Shape)!;
            shapePath.MoveTo((float)outline[0].X, (float)outline[0].Y);
            for (var p = 1; p < outline.Length; p++) shapePath.LineTo((float)outline[p].X, (float)outline[p].Y);
            shapePath.Close();
            using var solid = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = dabColor };
            surface.DrawPath(shapePath, solid);
        }

        private void DrawRoundDab(InkStyle style, SKColor dabColor)
        {
            var edge = (float)Math.Clamp(style.Hardness, 0, 0.98);
            using var shader = SKShader.CreateRadialGradient(new SKPoint(0, 0), 1f,
                new[] { dabColor, dabColor, dabColor.WithAlpha(0) }, new[] { 0f, edge, 1f }, SKShaderTileMode.Clamp);
            using var dabPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Shader = style.Hardness >= 0.99 ? null : shader, Color = dabColor };
            surface.DrawCircle(0, 0, 1, dabPaint);
        }

        /// <summary>Multiplies the current layer by each tiled texture mask (DstIn blend).</summary>
        private void ApplyTextureMasks(InkStyle style)
        {
            foreach (var maskData in TextureMasks.For(style.Brush))
            {
                using var maskBitmap = new SKBitmap(new SKImageInfo(TextureMasks.Size, TextureMasks.Size, SKColorType.Alpha8, SKAlphaType.Premul));
                System.Runtime.InteropServices.Marshal.Copy(maskData, 0, maskBitmap.GetPixels(), maskData.Length);
                using var maskShader = SKShader.CreateBitmap(maskBitmap, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat);
                using var maskPaint = new SKPaint { Shader = maskShader, BlendMode = SKBlendMode.DstIn };
                surface.DrawRect(0, 0, project.Width, project.Height, maskPaint);
            }
        }

        /// <summary>Draws a plain pen stroke; soft strokes are built from two faint wide layers plus a core layer.</summary>
        private void DrawPlainStroke(InkPoint[] stroke, InkStyle style)
        {
            var color = SKColor.Parse(style.Color);
            var soft = style.Hardness < 0.99;
            using var path = new SKPath();
            path.MoveTo((float)stroke[0].X, (float)stroke[0].Y);
            for (var i = 1; i < stroke.Length; i++) path.LineTo((float)stroke[i].X, (float)stroke[i].Y);
            if (style.Dash != null && stroke.Length > 1) { DrawDashedStroke(stroke, style, color); return; }
            if (soft) { DrawStrokeLayer(stroke, path, color, style, 1, 0.12); DrawStrokeLayer(stroke, path, color, style, 0.76, 0.25); }
            DrawStrokeLayer(stroke, path, color, style, soft ? 0.3 + 0.7 * style.Hardness : 1, soft ? 0.63 : 1);
        }

        /// <summary>Dashed and dotted outlines: each side is spaced so a mark sits at every corner, exactly as on screen.</summary>
        private void DrawDashedStroke(InkPoint[] stroke, InkStyle style, SKColor color)
        {
            paint.Color = color.WithAlpha((byte)Math.Round(255 * style.Opacity));
            paint.StrokeWidth = (float)style.Width;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeJoin = SKStrokeJoin.Round;
            foreach (var piece in DashPlanner.Plan(stroke.Select(p => (p.X, p.Y)).ToList(), style.Width, style.Dash!))
            {
                using var path = new SKPath();
                path.MoveTo((float)piece.Points[0].X, (float)piece.Points[0].Y);
                for (var i = 1; i < piece.Points.Count; i++) path.LineTo((float)piece.Points[i].X, (float)piece.Points[i].Y);
                if (piece.Closed) path.Close();
                using var effect = SKPathEffect.CreateDash(piece.Intervals.Select(length => (float)length).ToArray(), 0);
                paint.PathEffect = effect;
                surface.DrawPath(path, paint);
            }
            paint.PathEffect = null;
        }

        private void DrawStrokeLayer(InkPoint[] stroke, SKPath path, SKColor color, InkStyle style, double widthFactor, double opacity)
        {
            paint.Color = color.WithAlpha((byte)Math.Round(255 * style.Opacity * opacity));
            paint.StrokeWidth = (float)(style.Width * widthFactor);
            paint.Style = stroke.Length == 1 ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
            paint.StrokeJoin = SKStrokeJoin.Round;
            if (stroke.Length == 1) surface.DrawCircle((float)stroke[0].X, (float)stroke[0].Y, paint.StrokeWidth / 2, paint);
            else surface.DrawPath(path, paint);
        }
    }
}
