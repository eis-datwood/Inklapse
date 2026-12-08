namespace Inklapse.Desktop;

public static class PlaybackTiming
{
    public static FrameExposure[] Exposures(ProjectFile project)
    {
        var durations = project.FrameDurations ?? Enumerable.Repeat(1, project.Frames.Length).ToArray();
        var starts = project.FrameStarts ?? SequentialStarts(durations);
        var clips = Enumerable.Range(0, project.Frames.Length)
            .Select(i => new FrameExposure(i, starts[i], durations[i]))
            .Concat(project.ExtraExposures ?? Array.Empty<FrameExposure>()).ToArray();
        return ExtendRows(clips, project.ExtendToEnd).OrderBy(clip => clip.Frame).ToArray();
    }

    public static FrameExposure[] ExtendRows(FrameExposure[] clips, bool[]? extendToEnd)
    {
        if (extendToEnd == null || !extendToEnd.Any(enabled => enabled)) return clips;
        var end = TotalTicks(clips);
        var result = (FrameExposure[])clips.Clone();
        var lastByFrame = Enumerable.Repeat(-1, extendToEnd.Length).ToArray();
        for (var i = 0; i < clips.Length; i++)
        {
            var frame = clips[i].Frame;
            var last = lastByFrame[frame];
            if (last < 0 || clips[i].Start + clips[i].Duration > clips[last].Start + clips[last].Duration)
                lastByFrame[frame] = i;
        }
        for (var frame = 0; frame < extendToEnd.Length; frame++)
        {
            if (!extendToEnd[frame]) continue;
            var last = lastByFrame[frame];
            if (last >= 0) result[last] = clips[last] with { Duration = end - clips[last].Start };
        }
        return result;
    }

    public static int TotalTicks(IReadOnlyList<FrameExposure> clips)
    {
        if (clips.Count == 0) throw new ArgumentException("Invalid timeline.");
        return clips.Max(clip => checked(clip.Start + clip.Duration));
    }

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

    public static int ClipAt(int tick, IReadOnlyList<FrameExposure> clips)
    {
        var active = -1;
        foreach (var frame in ActiveFramesAt(tick, clips)) active = frame;
        return active;
    }

    public static int TickAt(double elapsedSeconds, double framesPerSecond, int startTick, IReadOnlyList<FrameExposure> clips)
    {
        if (framesPerSecond <= 0 || !double.IsFinite(elapsedSeconds) || elapsedSeconds < 0) throw new ArgumentOutOfRangeException();
        return (int)((startTick + (long)Math.Floor(elapsedSeconds * framesPerSecond)) % TotalTicks(clips));
    }

    public static int[] SequentialStarts(IReadOnlyList<int> durations)
    {
        var starts = new int[durations.Count];
        for (var i = 1; i < starts.Length; i++) starts[i] = checked(starts[i - 1] + durations[i - 1]);
        return starts;
    }

    public static int TotalTicks(IReadOnlyList<int> starts, IReadOnlyList<int> durations)
    {
        if (starts.Count != durations.Count || starts.Count == 0) throw new ArgumentException("Invalid timeline.");
        return Enumerable.Range(0, starts.Count).Max(i => checked(starts[i] + durations[i]));
    }

    public static int ClipAt(int tick, IReadOnlyList<int> starts, IReadOnlyList<int> durations)
    {
        for (var i = starts.Count - 1; i >= 0; i--)
            if (tick >= starts[i] && tick < starts[i] + durations[i]) return i;
        return -1;
    }

    public static IEnumerable<int> ActiveFramesAt(int tick, IReadOnlyList<int> starts, IReadOnlyList<int> durations)
    {
        if (starts.Count != durations.Count) throw new ArgumentException("Invalid timeline.");
        for (var i = 0; i < starts.Count; i++)
            if (tick >= starts[i] && tick < starts[i] + durations[i]) yield return i;
    }

    public static int TickAt(double elapsedSeconds, double framesPerSecond, int startTick, IReadOnlyList<int> starts, IReadOnlyList<int> durations)
    {
        if (framesPerSecond <= 0 || !double.IsFinite(elapsedSeconds) || elapsedSeconds < 0) throw new ArgumentOutOfRangeException();
        return (int)((startTick + (long)Math.Floor(elapsedSeconds * framesPerSecond)) % TotalTicks(starts, durations));
    }

    public static int ClipAt(double elapsedSeconds, double framesPerSecond, int startTick, IReadOnlyList<int> starts, IReadOnlyList<int> durations)
    {
        return ClipAt(TickAt(elapsedSeconds, framesPerSecond, startTick, starts, durations), starts, durations);
    }

    public static int FrameAt(double elapsedSeconds, double framesPerSecond, int startFrame, IReadOnlyList<int> durations)
    {
        if (durations.Count == 0 || durations.Any(duration => duration < 1) ||
            startFrame < 0 || startFrame >= durations.Count || framesPerSecond <= 0 ||
            !double.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
            throw new ArgumentOutOfRangeException();
        var total = durations.Sum();
        var tick = (long)Math.Floor(elapsedSeconds * framesPerSecond) % total;
        for (var offset = 0; offset < durations.Count; offset++)
        {
            var index = (startFrame + offset) % durations.Count;
            if (tick < durations[index]) return index;
            tick -= durations[index];
        }
        return startFrame;
    }
    public static int FrameAt(double elapsedSeconds, double framesPerSecond, int startFrame, int frameCount)
    {
        if (frameCount < 1 || framesPerSecond <= 0 || elapsedSeconds < 0 ||
            !double.IsFinite(elapsedSeconds) || !double.IsFinite(framesPerSecond))
            throw new ArgumentOutOfRangeException();
        return (int)((startFrame + Math.Floor(elapsedSeconds * framesPerSecond) % frameCount) % frameCount);
    }
}
