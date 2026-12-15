using System.Text.Json;

namespace Inklapse.Core.Settings;

/// <summary>User preferences. Every property has a safe default, so a missing or damaged file never blocks the app.</summary>
public sealed record AppSettings
{
    /// <summary>Timeline frame previews also show the background layer. Off: a preview shows only that frame's own contents.</summary>
    public bool ShowBackgroundInTimelinePreviews { get; init; }

    /// <summary>Simple mode: a few big tools, no side panels and a bare timeline, for young or new users.</summary>
    public bool SimpleMode { get; init; }

    /// <summary>Projects opened or saved lately, newest first, for File ▸ Open Recent.</summary>
    public List<string> RecentFiles { get; init; } = new();

    /// <summary>Shortcut changes only: action id to gesture text, where "" means no shortcut. Anything absent keeps its default.</summary>
    public Dictionary<string, string> Shortcuts { get; init; } = new();
}

/// <summary>Reads and writes <see cref="AppSettings"/> as JSON. Loading never throws; saving is atomic.</summary>
public static class SettingsStorage
{
    private const long MaxFileBytes = 1024 * 1024;

    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxFileBytes) return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public static void Save(string path, AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
