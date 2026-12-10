using Inklapse.Core.Settings;

namespace Inklapse.Core.Tests;

public class RecentFilesTests
{
    [Fact]
    public void Newest_goes_first_and_repeats_move_up()
    {
        var list = RecentFiles.Add(RecentFiles.Add(new List<string>(), @"C:\a.inklapse"), @"C:\b.inklapse");
        Assert.Equal(new[] { @"C:\b.inklapse", @"C:\a.inklapse" }, list);
        Assert.Equal(new[] { @"C:\A.INKLAPSE", @"C:\b.inklapse" }, RecentFiles.Add(list, @"C:\A.INKLAPSE"));
    }

    [Fact]
    public void The_list_is_capped_and_entries_can_be_removed()
    {
        var list = new List<string>();
        for (var i = 0; i < 15; i++) list = RecentFiles.Add(list, $@"C:\f{i}.inklapse");
        Assert.Equal(RecentFiles.Max, list.Count);
        Assert.Equal(@"C:\f14.inklapse", list[0]);
        Assert.DoesNotContain(@"C:\f14.inklapse", RecentFiles.Remove(list, @"C:\F14.inklapse"));
    }

    [Fact]
    public void Settings_keep_the_recent_list()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            SettingsStorage.Save(path, new AppSettings { RecentFiles = new List<string> { @"C:\a.inklapse" } });
            Assert.Equal(new[] { @"C:\a.inklapse" }, SettingsStorage.Load(path).RecentFiles);
        }
        finally { File.Delete(path); }
    }
}
