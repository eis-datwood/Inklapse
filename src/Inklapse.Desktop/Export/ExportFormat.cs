namespace Inklapse.Desktop.Export;

/// <summary>What an animation can be exported as.</summary>
public enum ExportFormat { Mp4, WebM, Gif }

public static class ExportFormats
{
    public static string Extension(ExportFormat format) => format switch { ExportFormat.WebM => "webm", ExportFormat.Gif => "gif", _ => "mp4" };

    public static string Label(ExportFormat format) => format switch
    {
        ExportFormat.WebM => "WebM · VP9",
        ExportFormat.Gif => "Animated GIF",
        _ => "MP4 · H.264"
    };
}
