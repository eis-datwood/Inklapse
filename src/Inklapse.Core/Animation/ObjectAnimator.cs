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

/// <summary>
/// Reads an object's tweens: the object as it looks at a given time, with joint-and-bone motion carried from parents to children.
/// </summary>
/// <remarks>
/// An object's rest pose is its value before its first key. Its <c>Parent</c> is the part it hangs from, and its pivot (<c>PivotX</c>/<c>PivotY</c>,
/// an offset from the rest centre; the centre when unset) is the joint it turns about: a forearm's pivot is its elbow. Turning an object swings it
/// about that joint, and everything hanging from it follows.
/// </remarks>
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

    /// <summary>The object in its rest pose: every tweened property at its first key's value.</summary>
    public static CanvasObject Rest(CanvasObject item) => At(item, double.NegativeInfinity);

    /// <summary>A rotation followed by a shift: a point q goes to Rot(Angle)·q + (X, Y).</summary>
    private readonly record struct Rigid(double Angle, double X, double Y)
    {
        public static readonly Rigid Identity = new(0, 0, 0);

        public (double X, double Y) Apply(double x, double y)
        {
            var cos = Math.Cos(Angle);
            var sin = Math.Sin(Angle);
            return (x * cos - y * sin + X, x * sin + y * cos + Y);
        }

        /// <summary>The motion that does <paramref name="inner"/> first and then this one.</summary>
        public Rigid After(Rigid inner)
        {
            var (x, y) = Apply(inner.X, inner.Y);
            return new Rigid(Angle + inner.Angle, x, y);
        }
    }

    /// <summary>
    /// Every object at <paramref name="time"/>, with parent motion applied. Parent loops and missing parents are ignored (the child just
    /// moves on its own). Objects keep their order.
    /// </summary>
    public static CanvasObject[] Pose(IReadOnlyList<CanvasObject> items, double time)
    {
        var byId = new Dictionary<Guid, CanvasObject>();
        foreach (var item in items) byId[item.Id] = item;
        var done = new Dictionary<Guid, (CanvasObject Posed, Rigid World)>();

        (CanvasObject Posed, Rigid World) Resolve(CanvasObject item, int depth)
        {
            if (done.TryGetValue(item.Id, out var known)) return known;
            var rest = Rest(item);
            var now = At(item, time);
            var restCentreX = rest.X + rest.Width / 2;
            var restCentreY = rest.Y + rest.Height / 2;
            var pivotX = restCentreX + (item.PivotX ?? 0);
            var pivotY = restCentreY + (item.PivotY ?? 0);
            var turn = (now.Rotation - rest.Rotation) * Math.PI / 180;
            var shiftX = now.X - rest.X;
            var shiftY = now.Y - rest.Y;

            // Its own motion: turn about the joint, with the joint carried by the shift.
            var own = new Rigid(turn, 0, 0);
            var (rx, ry) = own.Apply(pivotX, pivotY);
            own = new Rigid(turn, pivotX + shiftX - rx, pivotY + shiftY - ry);

            var parentWorld = Rigid.Identity;
            if (item.Parent is { } parentId && depth < 32 && parentId != item.Id && byId.TryGetValue(parentId, out var parent))
                parentWorld = Resolve(parent, depth + 1).World;
            var world = parentWorld.After(own);

            // The centre as the object itself would have it (position and size tweens), taken back to rest space, then carried by the whole chain.
            var (cx, cy) = world.Apply(now.X + now.Width / 2 - shiftX, now.Y + now.Height / 2 - shiftY);
            var posed = now with
            {
                X = cx - now.Width / 2,
                Y = cy - now.Height / 2,
                Rotation = now.Rotation + parentWorld.Angle * 180 / Math.PI
            };
            return done[item.Id] = (posed, world);
        }

        return items.Select(item => Resolve(item, 0).Posed).ToArray();
    }

    /// <summary>True when the object's tweens are within limits and well formed.</summary>
    public static bool IsValid(CanvasObject item)
    {
        if (item.Parent == item.Id && item.Parent != null) return false;
        if (!double.IsFinite(item.Opacity) || item.Opacity is < 0 or > 1) return false;
        if ((item.PivotX is { } px && (!double.IsFinite(px) || Math.Abs(px) > 10_000)) || (item.PivotY is { } py && (!double.IsFinite(py) || Math.Abs(py) > 10_000))) return false;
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
