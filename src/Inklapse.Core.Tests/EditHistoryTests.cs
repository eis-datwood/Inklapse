

namespace Inklapse.Core.Tests;

public class EditHistoryTests
{
    [Fact]
    public void StartsWithInitialState()
    {
        var history = new EditHistory<int>(7);
        Assert.Equal(7, history.Current);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Equal(new[] { "0. New drawing" }, history.Labels);
    }

    [Fact]
    public void RecordAdvancesAndMoveToWalksTheTimeline()
    {
        var history = new EditHistory<int>(0);
        history.Record("a", 1);
        history.Record("b", 2);
        history.MoveTo(1);
        Assert.Equal(1, history.Current);
        Assert.True(history.CanUndo);
        Assert.True(history.CanRedo);
    }

    [Fact]
    public void RecordingAfterUndoDropsRedoHistory()
    {
        var history = new EditHistory<int>(0);
        history.Record("a", 1);
        history.Record("b", 2);
        history.MoveTo(0);
        history.Record("c", 3);
        Assert.Equal(2, history.Count);
        Assert.False(history.CanRedo);
        Assert.Equal(3, history.Current);
    }

    [Fact]
    public void KeepsAtMostOneHundredEntriesDroppingTheOldest()
    {
        var history = new EditHistory<int>(0);
        for (var i = 1; i <= 150; i++) history.Record($"e{i}", i);
        Assert.Equal(100, history.Count);
        Assert.Equal(150, history.Current);
        Assert.Equal(99, history.Position);
        history.MoveTo(0);
        Assert.Equal(51, history.Current);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void MoveToRejectsOutOfRangePositions(int position) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new EditHistory<int>(0).MoveTo(position));
}
