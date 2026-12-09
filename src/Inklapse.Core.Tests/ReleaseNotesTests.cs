namespace Inklapse.Core.Tests;

public sealed class ReleaseNotesTests
{
    [Fact]
    public void Bold_markers_and_backticks_are_removed()
    {
        Assert.Equal("Press Ctrl+, for Settings", ReleaseNotes.ToPlainText("Press **Ctrl+,** for `Settings`"));
    }

    [Fact]
    public void List_items_become_bullets()
    {
        Assert.Equal("• one\n• two", ReleaseNotes.ToPlainText("- one\n* two"));
    }

    [Fact]
    public void Links_keep_their_text_only()
    {
        Assert.Equal("See the archive here", ReleaseNotes.ToPlainText("See the [archive](https://example.com/a) here"));
    }

    [Fact]
    public void Headings_lose_their_hashes_and_blank_runs_collapse()
    {
        Assert.Equal("New\n\nBody", ReleaseNotes.ToPlainText("## New\r\n\r\n\r\n\r\nBody"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_notes_give_empty_text(string? notes)
    {
        Assert.Equal("", ReleaseNotes.ToPlainText(notes));
    }
}
