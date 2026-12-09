

namespace Inklapse.Core.Tests;

public class BrushEngineTests
{
    private static readonly (double X, double Y)[] Line = { (0, 0), (100, 0) };

    private static InkStyle Style(BrushOptions? options = null, double width = 10) => new("#336699", width, Brush: options ?? new BrushOptions());

    [Fact]
    public void PlainPenProducesNoDabs() => Assert.Empty(BrushEngine.Generate(Line, new InkStyle("#000000", 5)));

    [Fact]
    public void EmptyPathProducesNoDabs() => Assert.Empty(BrushEngine.Generate(Array.Empty<(double, double)>(), Style()));

    [Fact]
    public void SinglePointProducesOneDabAtThatPoint()
    {
        var dab = Assert.Single(BrushEngine.Generate(new[] { (5.0, 6.0) }, Style()));
        Assert.Equal((5.0, 6.0), (dab.X, dab.Y));
    }

    [Fact]
    public void DabsAreSpacedByWidthTimesSpacing()
    {
        var dabs = BrushEngine.Generate(Line, Style(new BrushOptions(Spacing: 0.5), width: 10));
        Assert.Equal(21, dabs.Count);
        Assert.Equal(5, dabs[1].X - dabs[0].X, 6);
    }

    [Fact]
    public void GenerationIsDeterministic()
    {
        var options = new BrushOptions(ShapeDynamics: true, SizeJitter: 1, AngleJitter: 1, Scattering: true, Scatter: 2, Count: 3);
        Assert.Equal(BrushEngine.Generate(Line, Style(options)), BrushEngine.Generate(Line, Style(options)));
    }

    [Fact]
    public void ScatteringEmitsCountDabsPerStep()
    {
        var plain = BrushEngine.Generate(Line, Style()).Count;
        var scattered = BrushEngine.Generate(Line, Style(new BrushOptions(Scattering: true, Count: 4))).Count;
        Assert.Equal(plain * 4, scattered);
    }

    [Fact]
    public void FollowDirectionRotatesDabsAlongThePath()
    {
        var down = new[] { (0.0, 0.0), (0.0, 100.0) };
        var dabs = BrushEngine.Generate(down, Style(new BrushOptions(ShapeDynamics: true, FollowDirection: true)));
        Assert.All(dabs.Skip(1), dab => Assert.Equal(90, dab.Angle, 6));
    }

    [Fact]
    public void ShapeDynamicsRespectsMinimumDiameter()
    {
        var options = new BrushOptions(ShapeDynamics: true, SizeJitter: 1, MinDiameter: 0.5);
        var dabs = BrushEngine.Generate(Line, Style(options, width: 10));
        Assert.All(dabs, dab => Assert.InRange(dab.Diameter, 5, 10));
    }

    [Fact]
    public void BuildUpFoldsOpacityIntoEachDab()
    {
        var style = Style(new BrushOptions(BuildUp: true)) with { Opacity = 0.4 };
        Assert.All(BrushEngine.Generate(Line, style), dab => Assert.Equal(0.4, dab.Alpha, 6));
        Assert.Equal(1, BrushEngine.GroupOpacity(style));
    }

    [Fact]
    public void GroupOpacityIsStyleOpacityWithoutBuildUp() =>
        Assert.Equal(0.4, BrushEngine.GroupOpacity(Style() with { Opacity = 0.4 }));

    [Fact]
    public void ColorDynamicsShiftsHueButKeepsTheBaseColorOtherwise()
    {
        var plain = BrushEngine.Generate(Line, Style());
        Assert.All(plain, dab => Assert.Equal((0x33, 0x66, 0x99), (dab.R, dab.G, dab.B)));
        var shifted = BrushEngine.Generate(Line, Style(new BrushOptions(ColorDynamics: true, HueJitter: 1)));
        Assert.Contains(shifted, dab => (dab.R, dab.G, dab.B) != (0x33, 0x66, 0x99));
    }

    [Fact]
    public void TipSelectsTheStampShape()
    {
        var dabs = BrushEngine.Generate(Line, Style(new BrushOptions(Tip: "Star")));
        Assert.All(dabs, dab => Assert.Equal(Array.IndexOf(BrushCatalog.Tips, "Star"), dab.Shape));
    }

    [Fact]
    public void DualBrushAddsSmallerSecondaryDabs()
    {
        var single = BrushEngine.Generate(Line, Style()).Count;
        var dual = BrushEngine.Generate(Line, Style(new BrushOptions(DualBrush: true, DualSize: 0.5, DualSpacing: 1)));
        Assert.True(dual.Count > single);
        Assert.Contains(dual, dab => dab.Diameter < 10);
    }

    [Fact]
    public void SmoothingKeepsTheStartAndStaysInsideThePath()
    {
        var bent = new[] { (0.0, 0.0), (50.0, 50.0), (100.0, 0.0) };
        var dabs = BrushEngine.Generate(bent, Style(new BrushOptions(Smoothing: 1)));
        Assert.Equal((0.0, 0.0), (dabs[0].X, dabs[0].Y));
        Assert.All(dabs, dab => Assert.InRange(dab.Y, 0, 50));
    }

    [Fact]
    public void VeryLongStrokesAreCappedAtTwentyThousandDabs()
    {
        var dabs = BrushEngine.Generate(new[] { (0.0, 0.0), (1_000_000.0, 0.0) }, Style(new BrushOptions(Spacing: 0.02), width: 1));
        Assert.InRange(dabs.Count, 1, 20_001);
    }
}
