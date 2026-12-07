using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace Inklapse.Desktop;

public static class ExportDialog
{
    public static async Task Show(Window owner, ProjectFile project)
    {
        var window = new Window { Title = "Export video", Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var format = new ComboBox { ItemsSource = new[] { "MP4 · H.264", "WebM · VP9" }, SelectedIndex = 0 };
        var resolution = new ComboBox { ItemsSource = new[] { "1280 × 720", "1920 × 1080" }, SelectedIndex = 1 };
        var quality = new ComboBox { ItemsSource = new[] { "High", "Balanced", "Smaller file" }, SelectedIndex = 1 };
        var encoder = new TextBox { Text = "ffmpeg", PlaceholderText = "FFmpeg executable path" };
        var status = new TextBlock { Text = $"Full animation · {project.Fps} FPS · no audio", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var export = new Button { Content = "Export…" };
        var busy = false;
        window.Closing += (_, e) => e.Cancel = busy;
        export.Click += async (_, _) =>
        {
            var webm = format.SelectedIndex == 1;
            var extension = webm ? "webm" : "mp4";
            var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = "Animation." + extension, DefaultExtension = extension, ShowOverwritePrompt = true,
                FileTypeChoices = new[] { new FilePickerFileType(extension) { Patterns = new[] { "*." + extension } } }
            });
            if (file == null) return;
            using (file)
            {
                var path = file.TryGetLocalPath();
                if (path == null) { status.Text = "Choose a local destination."; return; }
                busy = true; export.IsEnabled = false;
                status.Text = "Encoding video…";
                var width = resolution.SelectedIndex == 0 ? 1280 : 1920;
                var crf = new[] { 18, 23, 28 }[quality.SelectedIndex];
                var executable = encoder.Text ?? "ffmpeg";
                try
                {
                    await Task.Run(() => VideoExport.Export(project, path, webm, width, crf, executable));
                    status.Text = "Export complete: " + path;
                }
                catch (Exception ex) { status.Text = "Export failed. Ensure FFmpeg is installed or enter its path. " + ex.Message; }
                finally { busy = false; export.IsEnabled = true; }
            }
        };
        window.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12,
            Children = { new TextBlock { Text = "Export video", FontSize = 24 }, format, resolution, quality,
                new TextBlock { Text = "FFmpeg executable (installed separately)" }, encoder, status, export }
        };
        await window.ShowDialog(owner);
    }
}
