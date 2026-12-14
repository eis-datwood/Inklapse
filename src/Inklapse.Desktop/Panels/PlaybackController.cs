using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Inklapse.Desktop.Panels;

/// <summary>Plays the animation on the stage: advances the playhead from a stopwatch and keeps the Play/Stop button in sync.</summary>
public sealed class PlaybackController
{
    private readonly DrawingCanvas canvas;
    private readonly TimelineView timeline;
    private readonly Func<double> framesPerSecond;
    private readonly Action stateChanged;
    private readonly System.Diagnostics.Stopwatch clock = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private int startTick;

    public PlaybackController(DrawingCanvas canvas, TimelineView timeline, Func<double> framesPerSecond, Action stateChanged)
    {
        this.canvas = canvas;
        this.timeline = timeline;
        this.framesPerSecond = framesPerSecond;
        this.stateChanged = stateChanged;
        PlayButton = new Button { Content = "Play", Background = Brush.Parse("#6258DC"), MinWidth = 72 };
        PlayButton.Click += (_, _) => Toggle();
        timer.Tick += (_, _) => Advance();
    }

    public Button PlayButton { get; }

    public void Toggle()
    {
        if (canvas.IsPlaying) Stop();
        else Start();
    }

    public void Start()
    {
        canvas.CompleteStroke();
        // Play from the playhead (like most video and animation apps); from the start when it is at the end.
        startTick = canvas.CurrentTick < PlaybackTiming.TotalTicks(canvas.Exposures) ? canvas.CurrentTick : 0;
        canvas.PlaybackTick = startTick;
        canvas.IsPlaying = true;
        timeline.SetPlayheadTick(startTick);
        PlayButton.Content = "Stop";
        clock.Restart();
        timer.Start();
        canvas.InvalidateVisual();
        stateChanged();
    }

    public void Stop()
    {
        timer.Stop();
        clock.Stop();
        // Pausing leaves the playhead where playback got to, so the next Play carries on from there (or from wherever you move it).
        var stoppedAt = canvas.IsPlaying ? canvas.PlaybackTick : (int?)null;
        canvas.IsPlaying = false;
        if (stoppedAt is { } tick) canvas.ScrubTo(tick);
        canvas.PlaybackFrameIndex = canvas.SelectedFrame;
        timeline.SetPlayheadTick(canvas.CurrentTick);
        PlayButton.Content = "Play";
        canvas.InvalidateVisual();
        stateChanged();
    }

    /// <summary>Stops the timer without touching the UI; for use while the window closes.</summary>
    public void Shutdown()
    {
        timer.Stop();
        clock.Stop();
    }

    private void Advance()
    {
        var clips = canvas.Exposures;
        var tick = PlaybackTiming.TickAt(clock.Elapsed.TotalSeconds, framesPerSecond(), startTick, clips);
        if (tick == canvas.PlaybackTick) return;
        canvas.PlaybackTick = tick;
        canvas.PlaybackFrameIndex = PlaybackTiming.ClipAt(tick, clips);
        canvas.InvalidateVisual();
        timeline.SetPlayheadTick(tick);
    }
}
