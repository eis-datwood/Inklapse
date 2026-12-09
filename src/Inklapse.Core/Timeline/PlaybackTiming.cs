namespace Inklapse.Core.Timeline;

/// <summary>
/// Pure timeline arithmetic. A project is a set of <see cref="FrameExposure"/> clips on a tick grid;
/// these helpers answer "which frame is visible at tick N" and "what tick is it after T seconds".
/// </summary>
public static class PlaybackTiming
{
    /// <summary>Every clip in the project (primary clips plus repeats), with "extend to end" rows applied, ordered by frame.</summary>
    public static FrameExposure[] Exposures(ProjectFile project)
    {
        var durations = project.FrameDurations ?? Enumerable.Repeat(1, project.Frames.Length).ToArray();
        var starts = project.FrameStarts ?? SequentialStarts(durations);
        var clips = Enumerable.Range(0, project.Frames.Length)
            .Select(i => new FrameExposure(i, starts[i], durations[i]))
            .Concat(project.ExtraExposures ?? Array.Empty<FrameExposure>()).ToArray();
        return ExtendRows(clips, project.ExtendToEnd).OrderBy(clip => clip.Frame).ToArray();
    }

    /// <summary>Stretches the last clip of every flagged frame so it lasts until the end of the timeline.</summary>
    public static FrameExposure[] ExtendRows(FrameExposure[] clips, bool[]? extendToEnd)
    {
        if (extendToEnd == null || !extendToEnd.Any(enabled => enabled)) return clips;
        var end = TotalTicks(clips);
        var result = (FrameExposure[])clips.Clone();
        var lastClipOfFrame = LastClipIndexByFrame(clips, extendToEnd.Length);
        for (var frame = 0; frame < extendToEnd.Length; frame++)
        {
            var last = lastClipOfFrame[frame];
            if (extendToEnd[frame] && last >= 0) result[last] = clips[last] with { Duration = end - clips[last].Start };
        }
        return result;
    }

    private static int[] LastClipIndexByFrame(FrameExposure[] clips, int frameCount)
    {
        var lastByFrame = Enumerable.Repeat(-1, frameCount).ToArray();
        for (var i = 0; i < clips.Length; i++)
        {
            var last = lastByFrame[clips[i].Frame];
            if (last < 0 || clips[i].Start + clips[i].Duration > clips[last].Start + clips[last].Duration)
                lastByFrame[clips[i].Frame] = i;
        }
        return lastByFrame;
    }

    /// <summary>Length of the timeline in ticks (the end of the latest clip).</summary>
    public static int TotalTicks(IReadOnlyList<FrameExposure> clips)
    {
        if (clips.Count == 0) throw new ArgumentException("Invalid timeline.");
        return clips.Max(clip => checked(clip.Start + clip.Duration));
    }

    /// <summary>The frames to draw at a tick, one per frame index, in clip order.</summary>
    public static IEnumerable<int> ActiveFramesAt(int tick, IReadOnlyList<FrameExposure> clips)
    {
        var lastFrame = -1;
        foreach (var clip in clips)
        {
            if (clip.Frame == lastFrame || tick < clip.Start || tick >= clip.Start + clip.Duration) continue;
            lastFrame = clip.Frame;
            yield return clip.Frame;
        }
    }

    /// <summary>The topmost frame at a tick, or -1 when no clip covers it.</summary>
    public static int ClipAt(int tick, IReadOnlyList<FrameExposure> clips)
    {
        var active = -1;
        foreach (var frame in ActiveFramesAt(tick, clips)) active = frame;
        return active;
    }

    /// <summary>The (looping) tick reached after <paramref name="elapsedSeconds"/> of playback that began at <paramref name="startTick"/>.</summary>
    public static int TickAt(double elapsedSeconds, double framesPerSecond, int startTick, IReadOnlyList<FrameExposure> clips)
    {
        if (framesPerSecond <= 0 || !double.IsFinite(elapsedSeconds) || elapsedSeconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        return (int)((startTick + (long)Math.Floor(elapsedSeconds * framesPerSecond)) % TotalTicks(clips));
    }

    /// <summary>Start ticks when frames simply follow one another.</summary>
    public static int[] SequentialStarts(IReadOnlyList<int> durations)
    {
        var starts = new int[durations.Count];
        for (var i = 1; i < starts.Length; i++) starts[i] = checked(starts[i - 1] + durations[i - 1]);
        return starts;
    }
}
