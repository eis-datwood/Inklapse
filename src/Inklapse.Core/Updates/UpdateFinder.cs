using System.Text.Json;
using System.Text.RegularExpressions;

namespace Inklapse.Core.Updates;

/// <summary>A newer release with a downloadable Windows installer.</summary>
public sealed record UpdateInfo(ReleaseVersion Version, string Tag, string Notes, string PageUrl, string AssetName, string DownloadUrl, long Size, string? Sha256);

/// <summary>Picks the newest installer release from the GitHub "list releases" JSON.</summary>
public static partial class UpdateFinder
{
    [GeneratedRegex(@"^Inklapse-.+-win-x64\.msi$", RegexOptions.IgnoreCase)]
    private static partial Regex InstallerName();

    /// <summary>
    /// Returns the newest non-draft release that is newer than <paramref name="current"/> and has a Windows MSI, or null.
    /// Downloads are only accepted from <c>https://github.com/{repository}/releases/download/</c>.
    /// </summary>
    public static UpdateInfo? FindNewer(ReleaseVersion current, string releasesJson, string repository)
    {
        using var document = JsonDocument.Parse(releasesJson);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
        var allowedPrefix = $"https://github.com/{repository}/releases/download/";
        UpdateInfo? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object || Flag(release, "draft")) continue;
            var tag = Text(release, "tag_name");
            if (!ReleaseVersion.TryParse(tag, out var version) || version <= current || (best != null && version <= best.Version)) continue;
            if (FindInstaller(release, allowedPrefix) is not { } asset) continue;
            best = new UpdateInfo(version, tag!, Text(release, "body") ?? "", Text(release, "html_url") ?? "", asset.Name, asset.Url, asset.Size, asset.Sha256);
        }
        return best;
    }

    private static (string Name, string Url, long Size, string? Sha256)? FindInstaller(JsonElement release, string allowedPrefix)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = Text(asset, "name");
            var url = Text(asset, "browser_download_url");
            if (name == null || url == null || !InstallerName().IsMatch(name) || !url.StartsWith(allowedPrefix, StringComparison.Ordinal)) continue;
            var size = asset.TryGetProperty("size", out var sizeElement) && sizeElement.TryGetInt64(out var bytes) ? bytes : 0;
            return (name, url, size, ParseDigest(Text(asset, "digest")));
        }
        return null;
    }

    /// <summary>GitHub reports asset digests as "sha256:&lt;hex&gt;". Returns the lowercase hex, or null if absent or malformed.</summary>
    public static string? ParseDigest(string? digest)
    {
        if (digest == null || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return null;
        var hex = digest["sha256:".Length..].ToLowerInvariant();
        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? hex : null;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Flag(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
