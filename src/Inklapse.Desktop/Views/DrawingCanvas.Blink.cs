using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>Blinking: closes the eyes at the playhead and reopens them a few ticks later, once or repeating through the animation.</summary>
public sealed partial class DrawingCanvas
{
    private static bool IsEyeSet(string? name) => name != null && name.StartsWith("Eye", StringComparison.OrdinalIgnoreCase);

    private static bool IsCoverSet(string? name) =>
        name != null && (name.StartsWith("Pupil", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Glint", StringComparison.OrdinalIgnoreCase));

    /// <summary>The part a feature hangs from: its parent, or that parent's parent when the parent is the hidden anchor that keeps a pair together.</summary>
    private Guid? HeadOf(CanvasObject item)
    {
        var parent = item.Parent is { } id ? currentObjects.FirstOrDefault(other => other.Id == id) : null;
        return parent is { Hidden: true } ? parent.Parent : parent?.Id;
    }

    private void KeySwapShown(IReadOnlyList<CanvasObject> members, Guid? shown, int tick)
    {
        var anchor = Active.Shared ? 0 : SelectedExposureStart;
        var hold = new Easing(EasingKinds.Hold);
        foreach (var listed in members)
        {
            var member = currentObjects.FirstOrDefault(item => item.Id == listed.Id);
            if (member == null) continue;
            var tweens = (member.Tweens ?? Array.Empty<ObjectTween>()).ToList();
            var index = tweens.FindIndex(tween => tween.Property == TweenProperties.Opacity);
            var keys = index >= 0 ? tweens[index].Keys : Array.Empty<Keyframe>();
            if (keys.Length == 0 && anchor < tick) keys = new[] { new Keyframe(anchor, member.Opacity, hold) };
            keys = KeyframeTrack.SetKey(keys, new Keyframe(tick, member.Id == shown ? 1.0 : 0.0, hold));
            var track = new ObjectTween(TweenProperties.Opacity, keys);
            if (index >= 0) tweens[index] = track; else tweens.Add(track);
            ReplaceObject(member with { Tweens = tweens.ToArray() }, keyEdits: false);
        }
    }

    /// <summary>
    /// Blinks the eyes from the playhead: each eye switches to its Closed drawing for <paramref name="closedTicks"/> ticks, then back to the drawing it was showing.
    /// With <paramref name="every"/> above zero the blink repeats about that often (a little uneven, so it looks alive) until the animation ends.
    /// The eyes are the selected eyes, the eyes on a selected head, or every eye on the layer when nothing relevant is selected. Returns what happened.
    /// </summary>
    public string AddBlinks(int closedTicks, int every, int? from = null)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        closedTicks = Math.Clamp(closedTicks, 1, 12);
        var swapped = RiggableObjects.Where(item => item.SwapSet != null).ToList();
        var eyeSets = new HashSet<string>();
        foreach (var part in SelectedObjectList)
        {
            if (IsEyeSet(part.SwapSet))
            {
                eyeSets.Add(part.SwapSet!);
                // The other side of a pair hangs from the same anchor.
                foreach (var other in swapped.Where(item => IsEyeSet(item.SwapSet) && part.Parent != null && item.Parent == part.Parent)) eyeSets.Add(other.SwapSet!);
            }
            else foreach (var eye in swapped.Where(item => IsEyeSet(item.SwapSet) && IsDescendantOf(item.Id, part.Id))) eyeSets.Add(eye.SwapSet!);
        }
        if (eyeSets.Count == 0) foreach (var eye in swapped.Where(item => IsEyeSet(item.SwapSet))) eyeSets.Add(eye.SwapSet!);
        if (eyeSets.Count == 0) return "There are no eyes to blink. Add some from Face parts first.";

        var total = PlaybackTiming.TotalTicks(Exposures);
        var start = from ?? CurrentTick;
        if (start + closedTicks >= total) return "Make the frame longer (Hold) or move the playhead earlier: there is no room for a blink here.";

        var posedOpacity = ObjectAnimator.Pose(currentObjects, start).ToDictionary(item => item.Id, item => item.Opacity);
        var eyes = new List<(IReadOnlyList<CanvasObject> Members, Guid Closed, Guid Open)>();
        foreach (var name in eyeSets)
        {
            var members = swapped.Where(item => item.SwapSet == name).ToList();
            var closed = members.FirstOrDefault(item => item.Name?.Contains("Closed", StringComparison.OrdinalIgnoreCase) == true);
            if (closed == null) continue;
            var open = members.FirstOrDefault(item => item.Id != closed.Id && posedOpacity.GetValueOrDefault(item.Id, item.Opacity) > 0.5) ?? members.First(item => item.Id != closed.Id);
            eyes.Add((members, closed.Id, open.Id));
        }
        if (eyes.Count == 0) return "These eyes have no Closed drawing to blink with.";

        // Pupils and glints go with the eyes: hidden while they are closed.
        var heads = swapped.Where(item => eyes.Any(eye => eye.Members.Any(member => member.Id == item.Id))).Select(HeadOf).Where(head => head != null).ToHashSet();
        var covers = swapped.Where(item => IsCoverSet(item.SwapSet) && HeadOf(item) is { } head && heads.Contains(head)).GroupBy(item => item.SwapSet!)
            .Select(group => (Members: (IReadOnlyList<CanvasObject>)group.ToList(), Shown: group.FirstOrDefault(item => posedOpacity.GetValueOrDefault(item.Id, item.Opacity) > 0.5)?.Id)).ToList();

        var times = new List<int> { start };
        var random = new Random(11);
        if (every > 0)
            for (var t = start + (int)Math.Max(closedTicks + 1, every * (0.8 + random.NextDouble() * 0.4)); t + closedTicks < total;
                 t += (int)Math.Max(closedTicks + 1, every * (0.8 + random.NextDouble() * 0.4)))
                times.Add(t);

        FinishStroke();
        foreach (var t in times)
        {
            foreach (var eye in eyes) KeySwapShown(eye.Members, eye.Closed, t);
            foreach (var cover in covers) KeySwapShown(cover.Members, null, t);
            foreach (var eye in eyes) KeySwapShown(eye.Members, eye.Open, t + closedTicks);
            foreach (var cover in covers) KeySwapShown(cover.Members, cover.Shown, t + closedTicks);
        }
        history.Record(times.Count == 1 ? "Blink" : "Blink repeatedly", Capture());
        Changed();
        return times.Count == 1 ? $"Blinked at tick {start} for {closedTicks} ticks." : $"Added {times.Count} blinks from tick {start}, about every {every} ticks.";
    }
}
