namespace Inklapse.Desktop;

public static class PlaybackTiming
{
    public static int FrameAt(double elapsedSeconds, double framesPerSecond, int startFrame, int frameCount)
    {
        if (frameCount < 1 || framesPerSecond <= 0 || elapsedSeconds < 0 ||
            !double.IsFinite(elapsedSeconds) || !double.IsFinite(framesPerSecond))
            throw new ArgumentOutOfRangeException();
        return (int)((startFrame + Math.Floor(elapsedSeconds * framesPerSecond) % frameCount) % frameCount);
    }
}
