

namespace Inklapse.Core.Tests;

public class ProjectStorageTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("inklapse-tests").FullName;

    public void Dispose() => Directory.Delete(directory, true);

    [Fact]
    public async Task SavedProjectRoundTrips()
    {
        var path = Path.Combine(directory, "a.inklapse");
        var project = TestProjects.Blank(2) with
        {
            Frames = new[] { new[] { TestProjects.Stroke((1, 2), (3, 4)) }, Array.Empty<InkPoint[]>() },
            StrokeStyles = new[] { new[] { new InkStyle("#112233", 5, 0.5, 0.25, new BrushOptions(Tip: "Star", Spacing: 0.5)) }, Array.Empty<InkStyle>() },
            FrameDurations = new[] { 2, 3 }
        };
        await ProjectStorage.SaveAsync(path, project);
        var loaded = await ProjectStorage.LoadAsync(path);

        Assert.Equal(project.Fps, loaded.Fps);
        Assert.Equal(new[] { 2, 3 }, loaded.FrameDurations);
        Assert.Equal(new InkPoint(3, 4), loaded.Frames[0][0][1]);
        Assert.Equal("Star", loaded.StrokeStyles![0][0].Brush!.Tip);
    }

    [Fact]
    public async Task SaveLeavesNoTemporaryFiles()
    {
        await ProjectStorage.SaveAsync(Path.Combine(directory, "a.inklapse"), TestProjects.Blank());
        Assert.Equal(new[] { "a.inklapse" }, Directory.GetFiles(directory).Select(Path.GetFileName));
    }

    [Fact]
    public async Task SaveRejectsInvalidProjectWithoutTouchingTheFile()
    {
        var path = Path.Combine(directory, "a.inklapse");
        await ProjectStorage.SaveAsync(path, TestProjects.Blank());
        var before = await File.ReadAllBytesAsync(path);

        await Assert.ThrowsAsync<InvalidDataException>(() => ProjectStorage.SaveAsync(path, TestProjects.Blank() with { Fps = 999 }));

        Assert.Equal(before, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task LoadRejectsInvalidContent()
    {
        var path = Path.Combine(directory, "bad.inklapse");
        await File.WriteAllTextAsync(path, "null");
        await Assert.ThrowsAsync<InvalidDataException>(() => ProjectStorage.LoadAsync(path));
    }
}
