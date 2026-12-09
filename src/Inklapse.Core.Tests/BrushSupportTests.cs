

namespace Inklapse.Core.Tests;

public class BrushOptionsValidatorTests
{
    [Fact]
    public void NullAndDefaultOptionsAreValid()
    {
        Assert.True(BrushOptionsValidator.IsValid(null));
        Assert.True(BrushOptionsValidator.IsValid(new BrushOptions()));
    }

    [Theory]
    [MemberData(nameof(InvalidOptions))]
    public void RejectsOutOfRangeValues(BrushOptions options) => Assert.False(BrushOptionsValidator.IsValid(options));

    public static IEnumerable<object[]> InvalidOptions() => new[]
    {
        new BrushOptions(Roundness: 0),
        new BrushOptions(Spacing: 5),
        new BrushOptions(Count: 0),
        new BrushOptions(Count: 17),
        new BrushOptions(Scatter: double.NaN),
        new BrushOptions(Smoothing: 2),
        new BrushOptions(Tip: "Banana"),
        new BrushOptions(TexturePattern: "Nope"),
        new BrushOptions(TextureScale: 1),
        new BrushOptions(NoiseAmount: 2),
        new BrushOptions(DualCount: 20),
        new BrushOptions(Angle: 1000),
    }.Select(o => new object[] { o });

    [Fact]
    public void EveryCatalogTipAndPatternIsValid()
    {
        foreach (var tip in BrushCatalog.Tips) Assert.True(BrushOptionsValidator.IsValid(new BrushOptions(Tip: tip)));
        foreach (var pattern in BrushCatalog.Patterns) Assert.True(BrushOptionsValidator.IsValid(new BrushOptions(TexturePattern: pattern)));
    }
}

public class BrushCatalogTests
{
    [Fact]
    public void RoundTipHasNoOutline() => Assert.Null(BrushCatalog.ShapePoints(0));

    [Fact]
    public void EveryOtherTipHasAnOutlineWithinTheUnitSquare()
    {
        for (byte shape = 1; shape < BrushCatalog.Tips.Length; shape++)
        {
            var outline = BrushCatalog.ShapePoints(shape);
            Assert.NotNull(outline);
            Assert.True(outline!.Length >= 3);
            Assert.All(outline, p => Assert.InRange(Math.Max(Math.Abs(p.X), Math.Abs(p.Y)), 0, 1.0001));
        }
    }

    [Fact]
    public void StarAlternatesOuterAndInnerRadius()
    {
        var star = BrushCatalog.ShapePoints(3)!;
        Assert.Equal(10, star.Length);
        Assert.Equal(1, Math.Sqrt(star[0].X * star[0].X + star[0].Y * star[0].Y), 6);
        Assert.Equal(0.45, Math.Sqrt(star[1].X * star[1].X + star[1].Y * star[1].Y), 6);
    }
}

public class TextureMasksTests
{
    [Fact]
    public void MasksAreSquareTiles() => Assert.Equal(TextureMasks.Size * TextureMasks.Size, TextureMasks.Build("Grain", 12, 0.5, false).Length);

    [Fact]
    public void ZeroDepthLetsAllPaintThrough() =>
        Assert.All(TextureMasks.Build("Canvas", 12, 0, false), value => Assert.Equal(255, value));

    [Fact]
    public void FullDepthRemovesSomePaint() =>
        Assert.Contains(TextureMasks.Build("Dots", 12, 1, false), value => value < 128);

    [Fact]
    public void InvertingFlipsTheMask() =>
        Assert.NotEqual(TextureMasks.Build("Hatch", 12, 1, false), TextureMasks.Build("Hatch", 12, 1, true));

    [Fact]
    public void SameSettingsReuseTheCachedMask() =>
        Assert.Same(TextureMasks.Build("Paper", 20, 0.5, false), TextureMasks.Build("Paper", 20, 0.5, false));

    [Theory]
    [InlineData("Grain")]
    [InlineData("Canvas")]
    [InlineData("Paper")]
    [InlineData("Dots")]
    [InlineData("Hatch")]
    public void EveryPatternRenders(string pattern) => Assert.NotEmpty(TextureMasks.Build(pattern, 16, 0.8, false));

    [Fact]
    public void ForReturnsOneMaskPerEnabledEffect()
    {
        Assert.Empty(TextureMasks.For(null));
        Assert.Empty(TextureMasks.For(new BrushOptions()));
        Assert.Single(TextureMasks.For(new BrushOptions(Texture: true)));
        Assert.Equal(2, TextureMasks.For(new BrushOptions(Texture: true, Noise: true)).Count);
    }
}

public class ColorMathTests
{
    [Theory]
    [InlineData(255, 0, 0, 0)]
    [InlineData(0, 255, 0, 120)]
    [InlineData(0, 0, 255, 240)]
    public void ToHsvReportsHue(byte r, byte g, byte b, int hue) => Assert.Equal(hue, ColorMath.ToHsv((r, g, b)).H, 6);

    [Fact]
    public void ShiftingBy120DegreesRotatesRedToGreen() => Assert.Equal(((byte)0, (byte)255, (byte)0), ColorMath.ShiftHue((255, 0, 0), 120));

    [Fact]
    public void ShiftingByNegativeDegreesWraps() => Assert.Equal(((byte)0, (byte)0, (byte)255), ColorMath.ShiftHue((255, 0, 0), -120));

    [Theory]
    [InlineData(10, 200, 30)]
    [InlineData(255, 255, 255)]
    [InlineData(0, 0, 0)]
    public void HsvRoundTripPreservesColor(byte r, byte g, byte b)
    {
        var (h, s, v) = ColorMath.ToHsv((r, g, b));
        Assert.Equal((r, g, b), ColorMath.FromHsv(h, s, v));
    }
}

public class HexColorTests
{
    [Theory]
    [InlineData("#000000", true)]
    [InlineData("#aBc123", true)]
    [InlineData("000000", false)]
    [InlineData("#12345", false)]
    [InlineData("#GGGGGG", false)]
    [InlineData(null, false)]
    public void IsValid(string? value, bool expected) => Assert.Equal(expected, HexColor.IsValid(value));

    [Fact]
    public void ParseAndFormatRoundTrip()
    {
        var (r, g, b) = HexColor.Parse("#336699");
        Assert.Equal("#336699", HexColor.Format(r, g, b));
    }

    [Fact]
    public void ParseRejectsInvalidInput() => Assert.Throws<FormatException>(() => HexColor.Parse("blue"));
}

public class PngHeaderTests
{
    [Fact]
    public void ReadsSize()
    {
        Assert.True(PngHeader.TryReadSize(TestProjects.PngHeaderBytes(640, 480), out var width, out var height));
        Assert.Equal((640, 480), (width, height));
    }

    [Fact]
    public void RejectsTruncatedOrNonPngData()
    {
        Assert.False(PngHeader.TryReadSize(new byte[10], out _, out _));
        Assert.False(PngHeader.TryReadSize(new byte[40], out _, out _));
    }

    [Fact]
    public void RejectsHeaderWithoutIhdrChunk()
    {
        var bytes = TestProjects.PngHeaderBytes(1, 1);
        bytes[12] = (byte)'X';
        Assert.False(PngHeader.TryReadSize(bytes, out _, out _));
    }
}
