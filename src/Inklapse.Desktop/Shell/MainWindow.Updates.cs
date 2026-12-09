using Avalonia.Threading;

namespace Inklapse.Desktop.Shell;

/// <summary>Update checks: once quietly at startup (release builds) and on demand from Help → Check for updates.</summary>
public sealed partial class MainWindow
{
    private const string InstallChoice = "Download and install";
    private bool updateInProgress;

    private void ScheduleStartupUpdateCheck()
    {
#if !DEBUG
        Opened += async (_, _) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            await CheckForUpdates(userInitiated: false);
        };
#endif
    }

    /// <summary>
    /// Asks GitHub for a newer release and offers to install it. Automatic checks stay silent when there is nothing new
    /// or the network is unavailable; manual checks always report the outcome.
    /// </summary>
    private async Task CheckForUpdates(bool userInitiated)
    {
        if (updateInProgress || fileBusy) return;
        updateInProgress = true;
        try
        {
            using var service = new UpdateService();
            UpdateInfo? update;
            try { update = await service.CheckAsync(); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                if (userInitiated) await EditorDialog.Show(this, "Could not check for updates", $"Inklapse could not reach GitHub.\n\n{ex.Message}", "OK");
                return;
            }
            if (update == null)
            {
                if (userInitiated) await EditorDialog.Show(this, "You're up to date", $"Inklapse {UpdateService.CurrentVersion} is the newest release.", "OK");
                return;
            }
            await OfferUpdate(service, update);
        }
        finally { updateInProgress = false; }
    }

    private async Task OfferUpdate(UpdateService service, UpdateInfo update)
    {
        var notes = update.Notes.Length > 500 ? update.Notes[..500] + "…" : update.Notes;
        var choice = await EditorDialog.Show(this, "Update available",
            $"Inklapse {update.Version} is available. You have {UpdateService.CurrentVersion}.\n\n{notes}\n\nInstalling closes Inklapse and runs the installer.",
            "Later", "View release", InstallChoice);
        if (choice == "View release" && update.PageUrl.StartsWith("https://github.com/", StringComparison.Ordinal)) UpdateService.OpenReleasePage(update.PageUrl);
        if (choice != InstallChoice || !await ConfirmDiscard()) return;

        var path = await DownloadInstaller(service, update);
        if (path == null) return;
        UpdateService.RunInstaller(path);
        closeApproved = true;
        Close();
    }

    /// <summary>Downloads with a progress window. Returns null if the user cancelled or the download failed (after telling them).</summary>
    private async Task<string?> DownloadInstaller(UpdateService service, UpdateInfo update)
    {
        var progress = new DownloadProgressWindow($"Downloading Inklapse {update.Version}");
        progress.Show(this);
        try
        {
            return await service.DownloadAsync(update, progress.Progress, progress.Token);
        }
        catch (OperationCanceledException) { return null; }
        catch (Exception ex)
        {
            progress.Close();
            await EditorDialog.Show(this, "Update failed", ex.Message, "OK");
            return null;
        }
        finally { progress.Close(); }
    }
}
