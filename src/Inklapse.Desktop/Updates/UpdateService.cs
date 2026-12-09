using System.Diagnostics;
using System.Security.Cryptography;

namespace Inklapse.Desktop.Updates;

/// <summary>Looks for a newer GitHub release, downloads its installer, verifies it and starts it.</summary>
public sealed class UpdateService : IDisposable
{
    public const string Repository = "eis-datwood/Inklapse";
    private static readonly Uri ReleasesUri = new($"https://api.github.com/repos/{Repository}/releases?per_page=30");

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public UpdateService()
    {
        // GitHub rejects API calls without a User-Agent; this identifies only the app, never the user.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Inklapse-Updater");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    /// <summary>The version of the running app, read from its assembly (for example "0.1.0-preview.6").</summary>
    public static ReleaseVersion CurrentVersion
    {
        get
        {
            var informational = typeof(UpdateService).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion;
            return ReleaseVersion.TryParse(informational, out var version) ? version : default;
        }
    }

    /// <summary>Returns the newest release newer than this app, or null when up to date.</summary>
    public async Task<UpdateInfo?> CheckAsync(CancellationToken cancel = default)
    {
        var json = await http.GetStringAsync(ReleasesUri, cancel);
        return UpdateFinder.FindNewer(CurrentVersion, json, Repository);
    }

    /// <summary>Downloads the installer to a temporary folder and checks its SHA-256 against the release's published digest.</summary>
    public async Task<string> DownloadAsync(UpdateInfo update, IProgress<double> progress, CancellationToken cancel = default)
    {
        var folder = Path.Combine(Path.GetTempPath(), "Inklapse-update");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, Path.GetFileName(update.AssetName));
        try
        {
            using var response = await http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? update.Size;
            await using (var source = await response.Content.ReadAsStreamAsync(cancel))
            await using (var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancel)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancel);
                    done += read;
                    if (total > 0) progress.Report((double)done / total);
                }
            }
            await VerifyAsync(path, update.Sha256, cancel);
            return path;
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }

    private static async Task VerifyAsync(string path, string? expectedSha256, CancellationToken cancel)
    {
        if (expectedSha256 == null) return;
        await using var stream = File.OpenRead(path);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancel)).ToLowerInvariant();
        if (actual != expectedSha256) throw new InvalidDataException("The downloaded installer does not match the checksum published with the release.");
    }

    /// <summary>Starts the Windows Installer on the downloaded MSI. The caller should close the app straight afterwards.</summary>
    public static void RunInstaller(string msiPath) =>
        Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{msiPath}\"") { UseShellExecute = true });

    public static void OpenReleasePage(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public void Dispose() => http.Dispose();
}
