

namespace Inklapse.Core.Tests;

public class ProjectValidatorTests
{
    private static void AssertInvalid(ProjectFile project) => Assert.Throws<InvalidDataException>(() => ProjectValidator.Validate(project));

    private static CanvasObject ImageObject(byte[] bytes) =>
        new(Guid.NewGuid(), ObjectKinds.Image, 0, 0, 100, 100, PngBase64: Convert.ToBase64String(bytes));

    [Fact]
    public void BlankProjectIsValid() => ProjectValidator.Validate(TestProjects.Blank());

    [Theory]
    [InlineData(2, 1280, 720, 3.0)]
    [InlineData(1, 800, 600, 3.0)]
    [InlineData(1, 1280, 720, 0.0)]
    [InlineData(1, 1280, 720, 61.0)]
    [InlineData(1, 1280, 720, double.NaN)]
    public void RejectsBadHeader(int version, int width, int height, double fps) =>
        AssertInvalid(TestProjects.Blank() with { Version = version, Width = width, Height = height, Fps = fps });

    [Fact]
    public void RejectsNoFrames() => AssertInvalid(TestProjects.Blank() with { Frames = Array.Empty<InkPoint[][]>() });

    [Fact]
    public void RejectsMismatchedFrameDurations() => AssertInvalid(TestProjects.Blank(2) with { FrameDurations = new[] { 1 } });

    [Fact]
    public void RejectsZeroDuration() => AssertInvalid(TestProjects.Blank() with { FrameDurations = new[] { 0 } });

    [Fact]
    public void RejectsExtraExposureForMissingFrame() =>
        AssertInvalid(TestProjects.Blank() with { ExtraExposures = new[] { new FrameExposure(5, 0, 1) } });

    [Fact]
    public void RejectsStrokePointOutsideCanvas()
    {
        var frame = new[] { TestProjects.Stroke((0, 0), (1281, 10)) };
        AssertInvalid(TestProjects.Blank() with { Frames = new[] { frame } });
    }

    [Fact]
    public void RejectsNonFinitePoint()
    {
        var frame = new[] { TestProjects.Stroke((double.NaN, 0)) };
        AssertInvalid(TestProjects.Blank() with { Frames = new[] { frame } });
    }

    [Fact]
    public void RejectsEmptyStroke() =>
        AssertInvalid(TestProjects.Blank() with { Frames = new[] { new[] { Array.Empty<InkPoint>() } } });

    [Fact]
    public void RejectsStyleCountMismatch() =>
        AssertInvalid(TestProjects.Blank() with { StrokeStyles = new[] { new[] { new InkStyle("#000000", 3) } } });

    [Theory]
    [InlineData("red", 3.0, 1.0)]
    [InlineData("#12345", 3.0, 1.0)]
    [InlineData("#000000", 0.1, 1.0)]
    [InlineData("#000000", 3.0, 0.0)]
    public void RejectsBadStrokeStyle(string color, double width, double opacity)
    {
        var frame = new[] { TestProjects.Stroke((1, 1)) };
        AssertInvalid(TestProjects.Blank() with { Frames = new[] { frame }, StrokeStyles = new[] { new[] { new InkStyle(color, width, opacity) } } });
    }

    [Fact]
    public void RejectsOutOfRangeBrushOptions()
    {
        var frame = new[] { TestProjects.Stroke((1, 1)) };
        var style = new InkStyle("#000000", 3, Brush: new BrushOptions(Roundness: 5));
        AssertInvalid(TestProjects.Blank() with { Frames = new[] { frame }, StrokeStyles = new[] { new[] { style } } });
    }

    [Fact]
    public void RejectsBackgroundWithoutStyles() =>
        AssertInvalid(TestProjects.Blank() with { Background = new[] { TestProjects.Stroke((1, 1)) } });

    [Fact]
    public void AcceptsTextObject() =>
        ProjectValidator.Validate(TestProjects.Blank() with { FrameObjects = new[] { new[] { TestProjects.Text() } } });

    [Fact]
    public void RejectsDuplicateObjectIds()
    {
        var id = Guid.NewGuid();
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { TestProjects.Text(id), TestProjects.Text(id) } } });
    }

    [Fact]
    public void AllowsObjectHangingOffThePage() =>
        ProjectValidator.Validate(TestProjects.Blank() with { FrameObjects = new[] { new[] { TestProjects.Text(x: 1250), TestProjects.Text(x: -60) } } });

    [Fact]
    public void RejectsObjectFarBeyondThePasteboard() =>
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { TestProjects.Text(x: 9000) } } });

    [Fact]
    public void RejectsUnknownObjectKind()
    {
        var item = TestProjects.Text() with { Kind = "Video" };
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { item } } });
    }

    [Fact]
    public void RejectsTextObjectWithBadColor()
    {
        var item = TestProjects.Text() with { Color = "blue" };
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { item } } });
    }

    [Fact]
    public void AcceptsImageWithValidPngHeader() =>
        ProjectValidator.Validate(TestProjects.Blank() with { FrameObjects = new[] { new[] { ImageObject(TestProjects.PngHeaderBytes(64, 64)) } } });

    [Fact]
    public void RejectsImageThatIsNotPng() =>
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { ImageObject(new byte[40]) } } });

    [Fact]
    public void RejectsOversizedImageDimensions() =>
        AssertInvalid(TestProjects.Blank() with { FrameObjects = new[] { new[] { ImageObject(TestProjects.PngHeaderBytes(9000, 10)) } } });

    [Fact]
    public void RejectsImageWithBadBase64() =>
        AssertInvalid(TestProjects.Blank() with
        {
            FrameObjects = new[] { new[] { new CanvasObject(Guid.NewGuid(), ObjectKinds.Image, 0, 0, 100, 100, PngBase64: "***") } }
        });
}
