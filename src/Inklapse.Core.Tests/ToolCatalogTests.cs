

namespace Inklapse.Core.Tests;

public class ToolCatalogTests
{
    [Theory]
    [InlineData(DrawingTool.EllipticalMarquee, DrawingTool.Marquee)]
    [InlineData(DrawingTool.HardPencil, DrawingTool.Pencil)]
    [InlineData(DrawingTool.Star, DrawingTool.Rectangle)]
    [InlineData(DrawingTool.PaintBucket, DrawingTool.Gradient)]
    [InlineData(DrawingTool.Text, DrawingTool.Text)]
    public void GroupOfMapsVariantsToTheirSlot(DrawingTool tool, DrawingTool group) => Assert.Equal(group, ToolCatalog.GroupOf(tool));

    [Fact]
    public void EveryToolHasInfoAndBelongsToASlot()
    {
        foreach (var tool in Enum.GetValues<DrawingTool>())
        {
            Assert.Equal(tool, ToolCatalog.Info(tool).Tool);
            Assert.Contains(ToolCatalog.GroupOf(tool), ToolCatalog.Slots);
        }
    }

    [Fact]
    public void SlotOwnerComesFirstInItsVariants()
    {
        foreach (var slot in ToolCatalog.Slots) Assert.Equal(slot, ToolCatalog.Variants(slot)[0].Tool);
    }

    [Fact]
    public void OnlyMarqueeBrushEraserGradientTypeAndShapeSlotsHaveFlyouts() =>
        Assert.Equal(
            new[] { DrawingTool.Marquee, DrawingTool.Pencil, DrawingTool.Eraser, DrawingTool.Gradient, DrawingTool.Text, DrawingTool.Rectangle },
            ToolCatalog.Slots.Where(ToolCatalog.HasFlyout));

    [Theory]
    [InlineData('v', DrawingTool.Select)]
    [InlineData('B', DrawingTool.Pencil)]
    [InlineData('u', DrawingTool.Rectangle)]
    [InlineData('z', DrawingTool.Zoom)]
    public void FromShortcutIsCaseInsensitive(char key, DrawingTool expected) => Assert.Equal(expected, ToolCatalog.FromShortcut(key));

    [Fact]
    public void FromShortcutReturnsNullForUnusedKeys() => Assert.Null(ToolCatalog.FromShortcut('q'));
}
