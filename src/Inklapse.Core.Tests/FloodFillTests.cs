namespace Inklapse.Core.Tests;

public sealed class FloodFillTests
{
    private const int Size = 20;

    /// <summary>A square outline from (5,5) to (14,14), one pixel thick. Optionally with a gap in the top edge.</summary>
    private static bool[] Box(int gapAt = -1)
    {
        var lines = new bool[Size * Size];
        for (var i = 5; i <= 14; i++)
        {
            lines[5 * Size + i] = lines[14 * Size + i] = true;
            lines[i * Size + 5] = lines[i * Size + 14] = true;
        }
        if (gapAt >= 0) lines[5 * Size + gapAt] = false;
        return lines;
    }

    private static int Count(FillRegion region) => region.Mask.Count(set => set);

    [Fact]
    public void Inside_a_closed_box_fills_only_the_interior_plus_overlap()
    {
        var region = FloodFill.Fill(Box(), Size, Size, 9, 9)!;
        // Interior is 8x8; growing by the overlap reaches under the outline but not outside it.
        Assert.True(region.X >= 5 - FloodFill.Overlap && region.X <= 6 - 0);
        Assert.True(region.Width <= 8 + 2 * FloodFill.Overlap);
        Assert.False(region.Width >= Size);
    }

    [Fact]
    public void Outside_a_closed_box_fills_the_rest_of_the_page()
    {
        var region = FloodFill.Fill(Box(), Size, Size, 1, 1)!;
        Assert.Equal(Size, region.Width);
        Assert.Equal(Size, region.Height);
    }

    [Fact]
    public void A_gap_leaks_unless_gap_closing_covers_it()
    {
        Assert.Equal(Size, FloodFill.Fill(Box(gapAt: 9), Size, Size, 9, 9)!.Width);
        Assert.True(FloodFill.Fill(Box(gapAt: 9), Size, Size, 9, 9, gapClosing: 2)!.Width < Size);
    }

    [Fact]
    public void Clicking_a_line_fills_nothing()
    {
        Assert.Null(FloodFill.Fill(Box(), Size, Size, 5, 9));
    }

    [Fact]
    public void Out_of_range_start_fills_nothing()
    {
        Assert.Null(FloodFill.Fill(Box(), Size, Size, -1, 3));
        Assert.Null(FloodFill.Fill(Box(), Size, Size, 3, Size));
    }

    [Fact]
    public void Mask_matches_its_bounding_box()
    {
        var region = FloodFill.Fill(Box(), Size, Size, 9, 9)!;
        Assert.Equal(region.Width * region.Height, region.Mask.Length);
        Assert.True(Count(region) > 0);
    }

    [Fact]
    public void Wrong_sized_mask_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => FloodFill.Fill(new bool[5], Size, Size, 1, 1));
    }
}
