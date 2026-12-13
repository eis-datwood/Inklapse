namespace Inklapse.Core.Animation;

/// <summary>A value at a time (in timeline ticks). <see cref="Easing"/> shapes the segment that starts at this key and ends at the next.</summary>
public sealed record Keyframe(double Time, double Value, Easing? Easing = null);

/// <summary>
/// One animated property: keyframes sorted by time. Before the first key the value is the first key's, after the last it is the last key's.
/// Every tween method (simple two-key tween, motion path timing, graph editing) reads and writes these tracks.
/// </summary>
public static class KeyframeTrack
{
    /// <summary>The value at <paramref name="time"/>. Returns <paramref name="fallback"/> when the track is empty.</summary>
    public static double Evaluate(IReadOnlyList<Keyframe> keys, double time, double fallback = 0)
    {
        if (keys.Count == 0) return fallback;
        if (time <= keys[0].Time) return keys[0].Value;
        if (time >= keys[^1].Time) return keys[^1].Value;
        var next = 1;
        while (keys[next].Time <= time) next++;
        var a = keys[next - 1];
        var b = keys[next];
        var span = b.Time - a.Time;
        if (span <= 0) return b.Value;
        var eased = (a.Easing ?? Easing.Linear).Apply((time - a.Time) / span);
        return a.Value + (b.Value - a.Value) * eased;
    }

    /// <summary>Returns the keys with <paramref name="key"/> added, or replacing the key already at that time. Keeps the list sorted.</summary>
    public static Keyframe[] SetKey(IReadOnlyList<Keyframe> keys, Keyframe key) =>
        keys.Where(k => k.Time != key.Time).Append(key).OrderBy(k => k.Time).ToArray();

    public static Keyframe[] RemoveKey(IReadOnlyList<Keyframe> keys, double time) => keys.Where(k => k.Time != time).ToArray();

    /// <summary>The simple "Tween" action: two keys, start to end, with one easing.</summary>
    public static Keyframe[] TwoKeys(double startTime, double startValue, double endTime, double endValue, Easing? easing = null) =>
        new[] { new Keyframe(startTime, startValue, easing), new Keyframe(endTime, endValue) };

    /// <summary>True when the keys are finite, strictly increasing in time, and every easing is well formed.</summary>
    public static bool IsValid(IReadOnlyList<Keyframe> keys)
    {
        for (var i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (!double.IsFinite(key.Time) || !double.IsFinite(key.Value)) return false;
            if (key.Easing is { IsValid: false }) return false;
            if (i > 0 && key.Time <= keys[i - 1].Time) return false;
        }
        return true;
    }
}
