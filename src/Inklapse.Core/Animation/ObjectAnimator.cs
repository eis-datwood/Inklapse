using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>The properties of an object a tween can animate.</summary>
public static class TweenProperties
{
    public const string X = "X", Y = "Y", Width = "Width", Height = "Height", Rotation = "Rotation", Opacity = "Opacity";
    public static readonly string[] All = { X, Y, Width, Height, Rotation, Opacity };
    public static bool IsValid(string name) => Array.IndexOf(All, name) >= 0;
}

/// <summary>The keyframes of one property of one object. Times are timeline ticks (in a clip, ticks from the clip's start).</summary>
public sealed record ObjectTween(string Property, Keyframe[] Keys);

/// <summary>Reads an object's tweens: the object as it looks at a given time, with a parent's motion carried down to its children.</summary>
public static class ObjectAnimator
{
    public const int MaxTweensPerObject = 16, MaxKeysPerTween = 2_000;

    /// <summary>The object with every tweened property set to its value at <paramref name="time"/>. Untweened properties are unchanged.</summary>
    public static CanvasObject At(CanvasObject item, double time)
    {
        if (item.Tweens == null) return item;
        foreach (var tween in item.Tweens)
        {
            if (tween.Keys.Length == 0) continue;
            var value = KeyframeTrack.Evaluate(tween.Keys, time);
            item = tween.Property switch
            {
                TweenProperties.X => item with { X = value },
                TweenProperties.Y => item with { Y = value },
                TweenProperties.Width => item with { Width = Math.Max(1, value) },
                TweenProperties.Height => item with { Height = Math.Max(1, value) },
                TweenProperties.Rotation => item with { Rotation = value },
                TweenProperties.Opacity => item with { Opacity = Math.Clamp(value, 0, 1) },
                _ => item
            };
        }
        return item;
    }

    /// <summary>
    /// Every object at <paramref name="time"/>, with parent motion applied. A child is rotated about its parent's pivot (the parent's centre when it
    /// has none) by the amount the parent has turned from its resting pose and carried by the parent's movement, so an arm follows the body and swings
    /// from the shoulder. Parent loops and missing parents are ignored (the child just moves on its own).
    /// </summary>
    public static CanvasObject[] Pose(IReadOnlyList<CanvasObject> items, double time)
    {
        var byId = items.ToDictionary(item => item.Id);
        var cache = new Dictionary<Guid, CanvasObject>();

        CanvasObject Resolve(CanvasObject item, int depth)
        {
            if (cache.TryGetValue(item.Id, out var done)) return done;
            var posed = At(item, time);
            if (item.Parent is { } parentId && depth < 32 && parentId != item.Id && byId.TryGetValue(parentId, out var parentRest))
            {
                var parentPosed = Resolve(parentRest, depth + 1);
                var (cx, cy) = PivotOf(parentRest);
                var dx = parentPosed.X - parentRest.X;
                var dy = parentPosed.Y - parentRest.Y;
                var turn = (parentPosed.Rotation - parentRest.Rotation) * Math.PI / 180;
                // Turn the child's own centre about the parent's (moved) pivot, then add the parent's movement.
                var childX = posed.X + posed.Width / 2 - cx;
                var childY = posed.Y + posed.Height / 2 - cy;
                var cos = Math.Cos(turn);
                var sin = Math.Sin(turn);
                var nx = cx + childX * cos - childY * sin + dx;
                var ny = cy + childX * sin + childY * cos + dy;
                posed = posed with { X = nx - posed.Width / 2, Y = ny - posed.Height / 2, Rotation = posed.Rotation + (parentPosed.Rotation - parentRest.Rotation) };
            }
            cache[item.Id] = posed;
            return posed;
        }

        return items.Select(item => Resolve(item, 0)).ToArray();
    }

    private static (double X, double Y) PivotOf(CanvasObject item) =>
        (item.PivotX ?? item.X + item.Width / 2, item.PivotY ?? item.Y + item.Height / 2);

    /// <summary>True when the object's tweens are within limits and well formed.</summary>
    public static bool IsValid(CanvasObject item)
    {
        if (item.Parent == item.Id && item.Parent != null) return false;
        if (!double.IsFinite(item.Opacity) || item.Opacity is < 0 or > 1) return false;
        if ((item.PivotX is { } px && !double.IsFinite(px)) || (item.PivotY is { } py && !double.IsFinite(py))) return false;
        if (item.Tweens == null) return true;
        if (item.Tweens.Length > MaxTweensPerObject) return false;
        var seen = new HashSet<string>();
        foreach (var tween in item.Tweens)
        {
            if (tween?.Keys == null || !TweenProperties.IsValid(tween.Property) || !seen.Add(tween.Property)) return false;
            if (tween.Keys.Length > MaxKeysPerTween || tween.Keys.Any(key => key == null) || !KeyframeTrack.IsValid(tween.Keys)) return false;
        }
        return true;
    }
}
