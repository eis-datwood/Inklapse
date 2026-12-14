using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Timeline;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Keyframing from the canvas. The playhead (<see cref="CurrentTick"/>) can sit on any tick; with Auto-key on, moving, resizing or turning an
/// object records keys for those properties at the playhead, and a property that already has keys keeps recording whether Auto-key is on or not.
/// The first key of a property also records the object's earlier value at the start of its frame (or tick 0 on a shared layer), so one edit
/// makes a tween from where it was to where you put it.
/// </summary>
public sealed partial class DrawingCanvas
{
    private int? editTick;

    /// <summary>When on, edits to an object's position, size and rotation are recorded as keyframes at the playhead.</summary>
    public bool AutoKey { get; set; }

    /// <summary>The easing given to keys the canvas records.</summary>
    public Easing KeyEasing { get; set; } = Easing.EaseInOut;

    /// <summary>The tick the canvas shows: the playhead while playing, otherwise the scrubbed tick, or the start of the selected frame.</summary>
    public int CurrentTick
    {
        get
        {
            if (IsPlaying) return PlaybackTick;
            // The scrubbed tick counts while the selected row is showing there; otherwise the playhead sits at the selected block's start.
            return editTick is { } tick && Exposures.Any(clip => clip.Frame == SelectedFrame && tick >= clip.Start && tick < clip.Start + clip.Duration)
                ? tick : GetExposure(SelectedExposure).Start;
        }
    }

    private static readonly string[] Animatable = { TweenProperties.X, TweenProperties.Y, TweenProperties.Width, TweenProperties.Height, TweenProperties.Rotation, TweenProperties.Opacity };

    private static double ValueOf(CanvasObject item, string property) => property switch
    {
        TweenProperties.X => item.X,
        TweenProperties.Y => item.Y,
        TweenProperties.Width => item.Width,
        TweenProperties.Height => item.Height,
        TweenProperties.Rotation => item.Rotation,
        _ => item.Opacity
    };

    /// <summary>
    /// Moves the playhead to <paramref name="tick"/> and shows the frame that is on screen there, so you can scrub through the animation and edit at
    /// any moment. Objects on shared layers stay selected; others belong to their frame.
    /// </summary>
    public void ScrubTo(int tick)
    {
        tick = Math.Clamp(tick, 0, Math.Max(0, PlaybackTiming.TotalTicks(Exposures) - 1));
        FinishStroke();
        // Rows overlap in time, so several are on screen at a tick: stay on the selected row when it is showing, otherwise move to the first that is.
        var active = PlaybackTiming.ActiveFramesAt(tick, Exposures).ToArray();
        int? target = active.Contains(SelectedFrame) ? SelectedFrame : active.Cast<int?>().FirstOrDefault();
        if (target is { } onScreen)
        {
            var exposure = Enumerable.Range(0, ExposureCount)
                .Where(id => GetExposure(id) is var clip && clip.Frame == onScreen && tick >= clip.Start && tick < clip.Start + clip.Duration)
                .DefaultIfEmpty(SelectedExposure).First();
            if (onScreen != SelectedFrame)
            {
                SelectedFrame = onScreen;
                SelectedObjectId = null;
                marqueeSelection = null;
                PlaybackFrameIndex = onScreen;
            }
            SelectedExposure = exposure;
        }
        editTick = tick;
        Changed();
    }

    /// <summary>The ticks at which the selected object has keys.</summary>
    public IReadOnlyList<int> SelectedKeyTicks => KeyTicksOf(SelectedObject);

    private static int[] KeyTicksOf(CanvasObject? item) =>
        item?.Tweens?.SelectMany(tween => tween.Keys).Select(key => (int)Math.Round(key.Time)).Distinct().OrderBy(tick => tick).ToArray() ?? Array.Empty<int>();

    /// <summary>
    /// The key markers for the timeline ruler: the selected object's keys, and the keys of every other animated object on screen, so the
    /// markers stay visible when nothing is selected.
    /// </summary>
    public IReadOnlyList<(int Tick, bool Selected)> KeyMarkers
    {
        get
        {
            var selected = KeyTicksOf(SelectedObject).ToHashSet();
            var others = new HashSet<int>();
            foreach (var layer in layers)
            {
                var slot = layer.Shared ? 0 : SelectedFrame;
                if (!layer.Visible || slot < 0 || slot >= layer.Objects.Count) continue;
                foreach (var item in layer.Objects[slot])
                    if (item.Id != SelectedObjectId) foreach (var tick in KeyTicksOf(item)) others.Add(tick);
            }
            return selected.Select(tick => (tick, true)).Concat(others.Where(tick => !selected.Contains(tick)).Select(tick => (tick, false))).OrderBy(marker => marker.Item1).ToArray();
        }
    }

    /// <summary>True when the selected object has a track for <paramref name="property"/>.</summary>
    public bool SelectedHasTrack(string property) => SelectedObject?.Tweens?.Any(tween => tween.Property == property) == true;

    /// <summary>Turns an edit of an object into keys: each animatable property that changed and is keyed (or all, with Auto-key) gets a key at the playhead.</summary>
    private CanvasObject KeyEdits(CanvasObject old, CanvasObject edited)
    {
        // A drag builds its edits from the object as it was when the drag began, so its tweens are stale after the first move; the keys
        // recorded so far live on the stored object.
        var tweens = old.Tweens?.ToList() ?? new List<ObjectTween>();
        var tick = CurrentTick;
        var anchor = Active.Shared ? 0 : SelectedExposureStart;
        var changed = false;
        foreach (var property in Animatable)
        {
            var before = ValueOf(old, property);
            var after = ValueOf(edited, property);
            if (Math.Abs(after - before) < 1e-9) continue;
            var existing = tweens.FindIndex(tween => tween.Property == property);
            if (existing < 0 && !AutoKey) continue;
            var keys = existing >= 0 ? tweens[existing].Keys : Array.Empty<Keyframe>();
            if (keys.Length == 0 && anchor < tick) keys = new[] { new Keyframe(anchor, before, KeyEasing) };
            var easing = keys.FirstOrDefault(key => key.Time == tick)?.Easing ?? KeyEasing;
            keys = KeyframeTrack.SetKey(keys, new Keyframe(tick, after, easing));
            var track = new ObjectTween(property, keys);
            if (existing >= 0) tweens[existing] = track; else tweens.Add(track);
            changed = true;
        }
        return edited with { Tweens = changed || tweens.Count > 0 ? tweens.ToArray() : null };
    }

    /// <summary>Removes the selected object's keys at the playhead (every property), dropping tracks left with none.</summary>
    public void RemoveKeysAtPlayhead()
    {
        if (SelectedObject is not { Tweens: { } tweens } item) return;
        var tick = CurrentTick;
        var left = tweens.Select(tween => tween with { Keys = KeyframeTrack.RemoveKey(tween.Keys, tick) }).Where(tween => tween.Keys.Length > 0).ToArray();
        if (left.Length == tweens.Length && left.Zip(tweens).All(pair => pair.First.Keys.Length == pair.Second.Keys.Length)) return;
        FinishStroke();
        ReplaceObject(item with { Tweens = left.Length == 0 ? null : left }, keyEdits: false);
        history.Record("Remove keys", Capture());
        Changed();
    }

    /// <summary>Removes all animation from the selected object, leaving it as it looks at the playhead.</summary>
    public void ClearSelectedAnimation()
    {
        if (SelectedObject is not { Tweens: not null } item) return;
        FinishStroke();
        ReplaceObject(ObjectAnimator.At(item, CurrentTick) with { Tweens = null }, keyEdits: false);
        history.Record("Clear animation", Capture());
        Changed();
    }

    /// <summary>
    /// A keyed property's stored value is only a fallback; keep it equal to what the playhead shows so every editing path (handles, drags, the
    /// properties bar) starts from the value the user sees.
    /// </summary>
    private void SyncAnimatedBases()
    {
        var tick = CurrentTick;
        foreach (var layer in layers)
        {
            var slot = layer.Shared ? 0 : SelectedFrame;
            if (slot < 0 || slot >= layer.Objects.Count) continue;
            var items = layer.Objects[slot];
            for (var i = 0; i < items.Count; i++)
                if (items[i].Tweens != null) items[i] = ObjectAnimator.At(items[i], tick);
        }
    }
}
