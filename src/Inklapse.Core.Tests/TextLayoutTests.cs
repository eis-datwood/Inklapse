using Inklapse.Core.Tools;

namespace Inklapse.Core.Tests;

public class TextLayoutTests
{
    [Fact]
    public void Horizontal_lines_step_down_by_the_line_height()
    {
        var lines = TextLayout.Lines("a\nb", 10, 50).ToList();
        Assert.Equal(new[] { ("a", 10.0), ("b", 70.0) }, lines);
    }

    [Fact]
    public void Vertical_text_stacks_characters_and_starts_new_columns_to_the_left()
    {
        var glyphs = TextLayout.VerticalGlyphs("ab\nc", 300, 20, 50).ToList();
        Assert.Equal(3, glyphs.Count);
        Assert.Equal(("a", 270.0, 20.0), glyphs[0]);
        Assert.Equal("b", glyphs[1].Glyph);
        Assert.Equal(270.0, glyphs[1].CentreX);
        Assert.True(glyphs[1].Top > glyphs[0].Top);
        Assert.Equal("c", glyphs[2].Glyph);
        Assert.Equal(210.0, glyphs[2].CentreX);
        Assert.Equal(20.0, glyphs[2].Top);
    }

    [Fact]
    public void Surrogate_pairs_stay_together()
    {
        Assert.Single(TextLayout.VerticalGlyphs("\U0001F600", 100, 0, 40));
    }
}
