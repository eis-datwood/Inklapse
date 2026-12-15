using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>
/// What the timeline's face rows (Eyes, Brows, Mouth...) can do: list a feature's drawings, put one on a tick, move a key to another tick, delete a key.
/// A row covers every swap set of the feature on a head (both eyes), so each edit applies to all of them together.
/// </summary>
public sealed partial class DrawingCanvas
{
    private List<List<CanvasObject>>? SetsOfLane(Guid laneId)
    {
        var member = currentObjects.FirstOrDefault(item => item.Id == laneId);
        if (member?.SwapSet == null) return null;
        var feature = FeatureOf(member.SwapSet) ?? member.SwapSet;
        var head = HeadOf(member);
        return RiggableObjects.Where(item => item.SwapSet != null && (FeatureOf(item.SwapSet) ?? item.SwapSet) == feature && HeadOf(item) == head)
            .GroupBy(item => item.SwapSet!).Select(group => group.ToList()).ToList();
    }

    /// <summary>The drawings a face row can show.</summary>
    public IReadOnlyList<string> LaneDrawings(Guid laneId) => SetsOfLane(laneId) is { Count: > 0 } sets ? DrawingLabels(sets[0]) : Array.Empty<string>();

    /// <summary>Shows the drawing called <paramref name="label"/> from <paramref name="tick"/> on, on every swap set in the row.</summary>
    public void LaneSetKey(Guid laneId, int tick, string label)
    {
        if (!CanEditItems || IsPlaying || tick < 0 || SetsOfLane(laneId) is not { } sets) return;
        var changed = false;
        FinishStroke();
        foreach (var set in sets)
        {
            var index = DrawingLabels(set).ToList().FindIndex(item => item.Equals(label, StringComparison.OrdinalIgnoreCase));
            if (index < 0) continue;
            KeySwapShown(set, set[index].Id, tick);
            changed = true;
        }
        if (!changed) return;
        history.Record($"Face key: {label}", Capture());
        Changed();
    }

    private static Keyframe[] WithoutTick(Keyframe[] keys, int tick) => keys.Where(key => (int)Math.Round(key.Time) != tick).ToArray();

    private void EditOpacityKeys(Guid laneId, Func<Keyframe[], Keyframe[]> edit, string label)
    {
        if (!CanEditItems || IsPlaying || SetsOfLane(laneId) is not { } sets) return;
        FinishStroke();
        foreach (var member in sets.SelectMany(set => set))
        {
            if (member.Tweens == null) continue;
            var tweens = member.Tweens.ToList();
            var index = tweens.FindIndex(tween => tween.Property == TweenProperties.Opacity);
            if (index < 0) continue;
            var keys = edit(tweens[index].Keys);
            if (keys.Length == 0) tweens.RemoveAt(index); else tweens[index] = tweens[index] with { Keys = keys };
            ReplaceObject(member with { Tweens = tweens.Count == 0 ? null : tweens.ToArray() }, keyEdits: false);
        }
        history.Record(label, Capture());
        Changed();
    }

    /// <summary>Removes the key at <paramref name="tick"/> from every drawing in the row.</summary>
    public void LaneDeleteKey(Guid laneId, int tick) => EditOpacityKeys(laneId, keys => WithoutTick(keys, tick), "Delete face key");

    /// <summary>Moves the key at <paramref name="from"/> to <paramref name="to"/> on every drawing in the row (replacing anything already there).</summary>
    public void LaneMoveKey(Guid laneId, int from, int to)
    {
        var total = PlaybackTiming.TotalTicks(Exposures);
        if (to < 0 || to >= Math.Max(total, from + 1) || from == to) return;
        EditOpacityKeys(laneId, keys =>
        {
            var moving = keys.Where(key => (int)Math.Round(key.Time) == from).ToList();
            if (moving.Count == 0) return keys;
            var rest = WithoutTick(keys, from);
            foreach (var key in moving) rest = KeyframeTrack.SetKey(rest, key with { Time = to });
            return rest;
        }, "Move face key");
    }
}
