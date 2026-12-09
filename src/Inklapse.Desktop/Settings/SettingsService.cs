namespace Inklapse.Desktop.Settings;

/// <summary>The app's live settings: read <see cref="Current"/>, change it with <see cref="Update"/>, listen to <see cref="Changed"/>.</summary>
public static class SettingsService
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "settings.json");

    public static AppSettings Current { get; private set; } = SettingsStorage.Load(FilePath);

    public static event Action? Changed;

    /// <summary>Applies the change, saves it, and tells listeners. A failed save keeps the setting for this session.</summary>
    public static void Update(Func<AppSettings, AppSettings> change)
    {
        Current = change(Current);
        try { SettingsStorage.Save(FilePath, Current); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { CrashLog.Write("Could not save settings", ex); }
        Changed?.Invoke();
    }
}
