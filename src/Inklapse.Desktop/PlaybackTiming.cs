namespace Inklapse.Desktop;

public static class PlaybackTiming
{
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
