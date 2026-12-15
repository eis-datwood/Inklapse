namespace Inklapse.Core.Tests;

public sealed class SettingsStorageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "inklapse-settings-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    [Fact]
    public void Missing_file_gives_defaults_with_background_previews_off()
    {
        Assert.False(SettingsStorage.Load(FilePath).ShowBackgroundInTimelinePreviews);
    }

    [Fact]
    public void Saved_settings_round_trip()
    {
        SettingsStorage.Save(FilePath, new AppSettings { ShowBackgroundInTimelinePreviews = true });
        Assert.True(SettingsStorage.Load(FilePath).ShowBackgroundInTimelinePreviews);
    }

    [Fact]
    public void Damaged_file_gives_defaults()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, "{ not json");
        Assert.False(SettingsStorage.Load(FilePath).ShowBackgroundInTimelinePreviews);
    }

    [Fact]
    public void Simple_mode_is_off_by_default_and_remembered()
    {
        Assert.False(SettingsStorage.Load(FilePath).SimpleMode);
        SettingsStorage.Save(FilePath, new AppSettings { SimpleMode = true });
        Assert.True(SettingsStorage.Load(FilePath).SimpleMode);
    }
}
