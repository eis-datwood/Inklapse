namespace Inklapse.Core.Tests;

public class GradientCatalogTests
{
    private static CanvasObject Gradient(string type = "Linear", string? stops = null) =>
        new(Guid.NewGuid(), ObjectKinds.Gradient, 0, 0, 100, 100, Color: "#000000", EndColor: "#FFFFFF", GradientType: type, GradientStops: stops);

    [Fact]
    public void EveryPresetIsValid()
    {
        foreach (var preset in GradientCatalog.Presets.Where(p => p.Colors != null))
        {
            Assert.InRange(preset.Colors!.Length, 2, GradientCatalog.MaxStops);
            Assert.All(preset.Colors, color => Assert.True(HexColor.IsValid(color), preset.Name));
        }
    }

    [Fact]
    public void FirstPresetFollowsTheCurrentColors() => Assert.Null(GradientCatalog.Presets[0].Colors);

    [Fact]
    public void ColorsOfUsesStartAndEndWhenThereAreNoStops() =>
        Assert.Equal(new[] { "#000000", "#FFFFFF" }, GradientCatalog.ColorsOf(Gradient()));

    [Fact]
    public void ColorsOfPrefersStops() =>
        Assert.Equal(new[] { "#FF0000", "#00FF00", "#0000FF" }, GradientCatalog.ColorsOf(Gradient(stops: "#FF0000,#00FF00,#0000FF")));

    [Fact]
    public void FormatStopsOnlyStoresMultiColourGradients()
    {
        Assert.Null(GradientCatalog.FormatStops(new[] { "#000000", "#FFFFFF" }));
        Assert.Equal("#000000,#888888,#FFFFFF", GradientCatalog.FormatStops(new[] { "#000000", "#888888", "#FFFFFF" }));
    }

    [Theory]
    [InlineData("#000000")]
    [InlineData("#000000,red")]
    [InlineData("#000000,#111111,#222222,#333333,#444444,#555555,#666666,#777777,#888888")]
    public void ParseStopsRejectsBadLists(string stops) => Assert.Null(GradientCatalog.ParseStops(stops));

    [Fact]
    public void MirroredRunsOutAndBack() =>
        Assert.Equal(new[] { "a", "b", "c", "b", "a" }, GradientCatalog.Mirrored(new[] { "a", "b", "c" }));

    [Fact]
    public void ValidatorAcceptsGradientTypesAndStops()
    {
        foreach (var type in GradientCatalog.Types)
            ProjectValidator.Validate(TestProjects.Blank() with { FrameObjects = new[] { new[] { Gradient(type, "#FF0000,#00FF00") } } });
    }

    [Theory]
    [InlineData("Spiral", null)]
    [InlineData("Linear", "#FF0000")]
    public void ValidatorRejectsBadGradientSettings(string type, string? stops) =>
        Assert.Throws<InvalidDataException>(() => ProjectValidator.Validate(TestProjects.Blank() with { FrameObjects = new[] { new[] { Gradient(type, stops) } } }));
}
