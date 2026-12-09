using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace Inklapse.Desktop.Dialogs;

public static class ExportDialog
{
    private static readonly ExportFormat[] Formats = { ExportFormat.Mp4, ExportFormat.WebM, ExportFormat.Gif };
    private static readonly int[] VideoWidths = { 1280, 1920 };
    private static readonly int[] GifWidths = { 480, 640, 960, 1280 };

    public static async Task Show(Window owner, ProjectFile project, string? projectPath = null)
    {
        var window = new Window { Title = "Export animation", Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var format = new ComboBox { ItemsSource = Formats.Select(ExportFormats.Label).ToArray(), SelectedIndex = 0 };
        var resolution = new ComboBox();
        var quality = new ComboBox { ItemsSource = new[] { "High", "Balanced", "Smaller file" }, SelectedIndex = 1 };
        var duration = PlaybackTiming.TotalTicks(PlaybackTiming.Exposures(project)) / project.Fps;
        var status = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var export = new Button { Content = "Export…" };
        var busy = false;
        var baseName = projectPath == null ? "Animation" : Path.GetFileNameWithoutExtension(projectPath);
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "Animation";

        ExportFormat Chosen() => Formats[Math.Max(0, format.SelectedIndex)];
        int[] Widths() => Chosen() == ExportFormat.Gif ? GifWidths : VideoWidths;
        void ShowChoices()
        {
            var gif = Chosen() == ExportFormat.Gif;
            resolution.ItemsSource = Widths().Select(width => $"{width} × {width * 9 / 16}").ToArray();
            resolution.SelectedIndex = 1;
            quality.IsEnabled = !gif;
            status.Text = gif
                ? $"{duration:0.##} seconds · plays at {VideoExport.GifFrameRate(project.Fps):0.##} frames per second and loops · 256 colours · no audio"
                : $"{duration:0.##} seconds · {project.Fps} FPS animation → {VideoExport.DeliveryFrameRate(project.Fps)} FPS video · no audio";
        }
        format.SelectionChanged += (_, _) => ShowChoices();
        ShowChoices();

        window.Closing += (_, e) => e.Cancel = busy;
        export.Click += async (_, _) =>
        {
            var chosen = Chosen();
            var extension = ExportFormats.Extension(chosen);
            var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = baseName + "." + extension, DefaultExtension = extension, ShowOverwritePrompt = true,
                FileTypeChoices = new[] { new FilePickerFileType(extension) { Patterns = new[] { "*." + extension } } }
            });
            if (file == null) return;
            using (file)
            {
                var path = file.TryGetLocalPath();
                if (path == null) { status.Text = "Choose a local destination."; return; }
                busy = true; export.IsEnabled = false;
                status.Text = chosen == ExportFormat.Gif ? "Encoding GIF…" : "Encoding video…";
                var width = Widths()[Math.Max(0, resolution.SelectedIndex)];
                var crf = new[] { 18, 23, 28 }[Math.Max(0, quality.SelectedIndex)];
                try
                {
                    var executable = VideoExport.ResolveEncoder();
                    await Task.Run(() => VideoExport.Export(project, path, chosen, width, crf, executable));
                    status.Text = "Export complete: " + path;
                }
                catch (Exception ex) { status.Text = "Export failed. " + ex.Message; }
                finally { busy = false; export.IsEnabled = true; }
            }
        };
        window.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12,
            Children = { new TextBlock { Text = "Export animation", FontSize = 24 }, format, resolution, quality, status, export }
        };
        await window.ShowDialog(owner);
    }
}
