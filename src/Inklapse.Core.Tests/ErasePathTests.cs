namespace Inklapse.Core.Tests;

public sealed class ErasePathTests
{
    [Fact]
    public void Encoded_points_round_trip()
    {
        var text = ErasePath.Encode(new[] { (1.0, 2.5), (30.0, 40.0) });
        var parsed = ErasePath.Parse(text)!;
        Assert.Equal(2, parsed.Length);
        Assert.Equal((1.0, 2.5), parsed[0]);
        Assert.Equal((30.0, 40.0), parsed[1]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1,2;oops")]
    [InlineData("1,2,3")]
    [InlineData("NaN,1")]
    [InlineData("1,2;")]
    public void Damaged_paths_are_rejected(string? text)
    {
        Assert.Null(ErasePath.Parse(text));
    }

    [Fact]
    public void Too_many_points_are_rejected()
    {
        var text = string.Join(';', Enumerable.Repeat("1,1", ErasePath.MaxPoints + 1));
        Assert.Null(ErasePath.Parse(text));
    }

    [Theory]
    [InlineData(5, 10, 5)]
    [InlineData(20, 10, 10)]
    [InlineData(-3, 10, 0)]
    public void Strokes_affected_stays_inside_the_layer(int stored, int count, int expected)
    {
        Assert.Equal(expected, ErasePath.StrokesAffected(stored, count));
    }

    [Fact]
    public void Erase_objects_validate_and_bad_ones_do_not()
    {
        var good = new CanvasObject(Guid.NewGuid(), ObjectKinds.Erase, 0, 0, 1280, 720, EraseRadius: 12, EraseHardness: 1, ErasePoints: "10,10;20,20", EraseAfterStrokes: 0);
        var bad = good with { EraseRadius = 0 };
        Assert.True(Valid(good));
        Assert.False(Valid(bad));
        Assert.False(Valid(good with { ErasePoints = "x" }));
        Assert.False(Valid(good with { EraseHardness = 2 }));
    }

    [Fact]
    public void Region_cuts_are_two_corners_of_a_known_shape()
    {
        var cut = new CanvasObject(Guid.NewGuid(), ObjectKinds.Erase, 0, 0, 1280, 720, EraseRadius: 1, EraseHardness: 1, ErasePoints: "100,100;300,200", EraseShape: ObjectKinds.RegionEllipse);
        Assert.True(Valid(cut));
        Assert.True(Valid(cut with { EraseShape = ObjectKinds.RegionRectangle }));
        Assert.False(Valid(cut with { EraseShape = "Star" }));
        Assert.False(Valid(cut with { ErasePoints = "100,100" }));
        Assert.False(Valid(cut with { ErasePoints = "1,1;2,2;3,3" }));
        Assert.False(Valid(cut with { Kind = ObjectKinds.Mask }));
    }

    [Fact]
    public void Type_mask_cuts_carry_their_text()
    {
        var cut = new CanvasObject(Guid.NewGuid(), ObjectKinds.Erase, 100, 100, 300, 100, "Hello", "Arial", 48, "#E03C3C", EraseRadius: 1, EraseHardness: 1, ErasePoints: "100,100;400,200", EraseShape: ObjectKinds.RegionText);
        Assert.True(Valid(cut));
        Assert.True(Valid(cut with { Vertical = true }));
        Assert.False(Valid(cut with { Text = null }));
        Assert.False(Valid(cut with { FontSize = 2 }));
        Assert.False(Valid(cut with { Kind = ObjectKinds.Mask }));
        Assert.False(Valid(cut with { ErasePoints = "100,100" }));
    }

    [Fact]
    public void Stroke_dashes_are_limited_to_the_known_line_types()
    {
        bool StyleValid(string? dash)
        {
            var project = new ProjectFile(1, 1280, 720, 12, new[] { new[] { new[] { new InkPoint(10, 10), new InkPoint(50, 50) } } },
                StrokeStyles: new[] { new[] { new InkStyle("#112233", 4, Dash: dash) } });
            try { ProjectStorage.Validate(project); return true; }
            catch (InvalidDataException) { return false; }
        }
        Assert.True(StyleValid(null));
        Assert.True(StyleValid(StrokeDashes.Dashed));
        Assert.True(StyleValid(StrokeDashes.Dotted));
        Assert.False(StyleValid("Wavy"));
    }

    private static bool Valid(CanvasObject erase)
    {
        var project = new ProjectFile(1, 1280, 720, 12, new[] { Array.Empty<InkPoint[]>() },
            FrameObjects: new[] { new[] { erase } });
        try { ProjectStorage.Validate(project); return true; }
        catch (InvalidDataException) { return false; }
    }
}
