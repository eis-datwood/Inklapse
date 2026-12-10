namespace Inklapse.Core.Settings;

/// <summary>The "Open Recent" list: newest first, no repeats, a fixed length.</summary>
public static class RecentFiles
{
    public const int Max = 10;

    /// <summary>The list with <paramref name="path"/> moved (or added) to the front, trimmed to <see cref="Max"/>. Paths compare without regard to case, as on Windows.</summary>
    public static List<string> Add(IEnumerable<string> existing, string path) =>
        new[] { path }.Concat(existing.Where(other => !string.Equals(other, path, StringComparison.OrdinalIgnoreCase))).Take(Max).ToList();

    public static List<string> Remove(IEnumerable<string> existing, string path) =>
        existing.Where(other => !string.Equals(other, path, StringComparison.OrdinalIgnoreCase)).ToList();
}
