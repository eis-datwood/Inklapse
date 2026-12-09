

namespace Inklapse.Core.Tests;

public class PlaybackTimingTests
{
    private static FrameExposure[] Clips(params (int Frame, int Start, int Duration)[] clips) =>
        clips.Select(c => new FrameExposure(c.Frame, c.Start, c.Duration)).ToArray();

    [Fact]
    public void SequentialStartsAccumulateDurations() =>
        Assert.Equal(new[] { 0, 2, 3, 6 }, PlaybackTiming.SequentialStarts(new[] { 2, 1, 3, 1 }));

    [Fact]
    public void ExposuresDefaultToOneTickPerFrame()
    {
        var exposures = PlaybackTiming.Exposures(TestProjects.Blank(3));
        Assert.Equal(new[] { new FrameExposure(0, 0, 1), new FrameExposure(1, 1, 1), new FrameExposure(2, 2, 1) }, exposures);
    }

    [Fact]
    public void ExposuresIncludeRepeatedClipsOrderedByFrame()
    {
        var project = TestProjects.Blank(2) with { ExtraExposures = new[] { new FrameExposure(0, 5, 2) } };
        var exposures = PlaybackTiming.Exposures(project);
        Assert.Equal(new[] { 0, 0, 1 }, exposures.Select(e => e.Frame));
        Assert.Equal(7, PlaybackTiming.TotalTicks(exposures));
    }

    [Fact]
    public void TotalTicksIsEndOfLatestClip() =>
        Assert.Equal(10, PlaybackTiming.TotalTicks(Clips((0, 0, 3), (1, 6, 4))));

    [Fact]
    public void TotalTicksRejectsEmptyTimeline() =>
        Assert.Throws<ArgumentException>(() => PlaybackTiming.TotalTicks(Array.Empty<FrameExposure>()));

    [Fact]
    public void ExtendRowsStretchesLastClipOfFlaggedFrameToTheEnd()
    {
        var extended = PlaybackTiming.ExtendRows(Clips((0, 0, 2), (1, 2, 8)), new[] { true, false });
        Assert.Equal(new FrameExposure(0, 0, 10), extended[0]);
        Assert.Equal(new FrameExposure(1, 2, 8), extended[1]);
    }

    [Fact]
    public void ExtendRowsOnlyExtendsTheLatestClipOfAFrame()
    {
        var extended = PlaybackTiming.ExtendRows(Clips((0, 0, 2), (0, 4, 1), (1, 5, 5)), new[] { true, false });
        Assert.Equal(new FrameExposure(0, 0, 2), extended[0]);
        Assert.Equal(new FrameExposure(0, 4, 6), extended[1]);
    }

    [Fact]
    public void ExtendRowsDoesNothingWithoutFlags()
    {
        var clips = Clips((0, 0, 2));
        Assert.Same(clips, PlaybackTiming.ExtendRows(clips, new[] { false }));
        Assert.Same(clips, PlaybackTiming.ExtendRows(clips, null));
    }

    [Fact]
    public void ActiveFramesAtReturnsOverlappingFramesOncePerFrame()
    {
        var clips = Clips((0, 0, 4), (1, 2, 4), (1, 3, 4));
        Assert.Equal(new[] { 0 }, PlaybackTiming.ActiveFramesAt(1, clips));
        Assert.Equal(new[] { 0, 1 }, PlaybackTiming.ActiveFramesAt(3, clips));
        Assert.Empty(PlaybackTiming.ActiveFramesAt(9, clips));
    }

    [Fact]
    public void ClipAtReturnsTopmostFrameOrMinusOne()
    {
        var clips = Clips((0, 0, 4), (1, 2, 4));
        Assert.Equal(0, PlaybackTiming.ClipAt(0, clips));
        Assert.Equal(1, PlaybackTiming.ClipAt(3, clips));
        Assert.Equal(-1, PlaybackTiming.ClipAt(20, clips));
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(1.0, 3)]
    [InlineData(2.0, 6)]
    [InlineData(3.0, 9)]
    [InlineData(4.0, 2)]
    public void TickAtLoopsAroundTheTimeline(double seconds, int expected) =>
        Assert.Equal(expected, PlaybackTiming.TickAt(seconds, 3, 0, Clips((0, 0, 10))));

    [Fact]
    public void TickAtStartsFromTheGivenTick() =>
        Assert.Equal(7, PlaybackTiming.TickAt(1, 3, 4, Clips((0, 0, 10))));

    [Theory]
    [InlineData(-1.0, 3.0)]
    [InlineData(double.NaN, 3.0)]
    [InlineData(1.0, 0.0)]
    public void TickAtRejectsInvalidInput(double seconds, double fps) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PlaybackTiming.TickAt(seconds, fps, 0, Clips((0, 0, 10))));
}
