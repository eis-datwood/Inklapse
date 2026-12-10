using System.Text.Json;
using Inklapse.Desktop.Views;

namespace Inklapse.Desktop.Shell;

/// <summary>
/// Keeps the real strokes and objects of the last Copy in a small file next to the settings. The system clipboard only carries their picture,
/// so Paste checks that the picture on the clipboard is the one this file went with and then brings back the real items, in this window,
/// on another frame, in another animation, or in another running Inklapse.
/// </summary>
public static class ItemsClipboardStorage
{
    private const long MaxBytes = 64L * 1024 * 1024;

    private static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "clipboard.json");

    public static void Save(ItemsClipboard clip)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(clip));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { CrashLog.Write("Could not save the copied items", ex); }
    }

    public static ItemsClipboard? Load()
    {
        try
        {
            if (!File.Exists(FilePath) || new FileInfo(FilePath).Length > MaxBytes) return null;
            return JsonSerializer.Deserialize<ItemsClipboard>(File.ReadAllText(FilePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    /// <summary>Forgets the copied items, so a later image copy is not mistaken for them.</summary>
    public static void Clear()
    {
        try { File.Delete(FilePath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
