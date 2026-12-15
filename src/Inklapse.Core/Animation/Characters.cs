using System.Text.Json;
using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// A saved animation of a character: its length in ticks and, for each part (by part name), the tweens that move it. Times start at 0, so a clip can
/// start on any frame. Position and rotation keys are offsets from the part's rest pose (X, Y, Rotation), so the clip works wherever the character
/// is placed; other properties are absolute.
/// </summary>
public sealed record AnimationClip(string Name, double Length, Dictionary<string, ObjectTween[]> Parts);

/// <summary>A reusable rigged character: its parts (objects with parents and pivots, in their rest pose) and the clips (walk, wave, ...) made for them.</summary>
public sealed record Character(string Name, CanvasObject[] Parts, AnimationClip[] Clips);

public static class CharacterRules
{
    public const int MaxParts = 500, MaxClips = 200, MaxNameLength = 80;

    public static bool IsValid(Character character)
    {
        if (character?.Parts == null || character.Clips == null || !IsName(character.Name)) return false;
        if (character.Parts.Length is 0 or > MaxParts || character.Clips.Length > MaxClips) return false;
        var names = new HashSet<string>();
        var ids = new HashSet<Guid>();
        foreach (var part in character.Parts)
            if (part == null || part.Id == Guid.Empty || !ids.Add(part.Id) || !IsName(part.Name) || !names.Add(part.Name!) || !ObjectAnimator.IsValid(part)) return false;
        foreach (var clip in character.Clips)
        {
            if (clip?.Parts == null || !IsName(clip.Name) || !double.IsFinite(clip.Length) || clip.Length <= 0) return false;
            foreach (var (name, tweens) in clip.Parts)
            {
                if (!names.Contains(name) || tweens == null) return false;
                if (!ObjectAnimator.IsValid(character.Parts[0] with { Tweens = tweens, Parent = null, PivotX = null, PivotY = null })) return false;
            }
        }
        return true;
    }

    private static bool IsName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength;

    /// <summary>
    /// Builds a character from objects in a project: their rest poses become the parts (parents outside the set are dropped, unnamed or repeated
    /// names are made unique), and any animation they carry becomes a clip called <paramref name="clipName"/>.
    /// </summary>
    public static Character? FromObjects(string name, IReadOnlyList<CanvasObject> objects, string clipName = "Animation")
    {
        var items = objects.Where(item => !ObjectKinds.IsMark(item.Kind)).Take(MaxParts).ToList();
        if (items.Count == 0 || !IsName(name)) return null;
        var ids = items.Select(item => item.Id).ToHashSet();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var renamed = new List<CanvasObject>();
        foreach (var item in items)
        {
            var baseName = string.IsNullOrWhiteSpace(item.Name) ? item.Kind : item.Name!.Trim();
            var unique = baseName;
            for (var n = 2; !used.Add(unique); n++) unique = $"{baseName} {n}";
            renamed.Add(item with { Name = unique });
        }
        var parts = renamed.Select(item => ObjectAnimator.Rest(item) with
        {
            Tweens = null, Group = null,
            Parent = item.Parent is { } parent && ids.Contains(parent) ? parent : null
        }).ToArray();
        var clip = ClipOps.Capture(renamed, clipName);
        return new Character(name.Trim(), parts, clip == null ? Array.Empty<AnimationClip>() : new[] { clip });
    }

    /// <summary>
    /// Copies parts to start another view of them (a 3/4 turn, a side view, an outfit). The copies get new ids with their parent links following, keep their
    /// names (so every saved clip still fits them), and go under <paramref name="group"/>. A swap view shares a swap set with each original, named
    /// "<paramref name="family"/>/part name", and starts hidden; a plain copy is moved by (<paramref name="dx"/>, <paramref name="dy"/>) and shows.
    /// Returns the originals (given their swap sets, for a swap view) followed by the copies.
    /// </summary>
    public static (CanvasObject[] Originals, CanvasObject[] Copies) DuplicateRig(IReadOnlyList<CanvasObject> parts, string group, string family, bool swapView, double dx, double dy)
    {
        var map = parts.ToDictionary(part => part.Id, _ => Guid.NewGuid());
        string SetOf(CanvasObject part) => $"{family}/{(string.IsNullOrWhiteSpace(part.Name) ? part.Kind : part.Name)}";
        var originals = parts.Select(part => swapView && part.SwapSet == null ? part with { SwapSet = SetOf(part) } : part).ToArray();
        var copies = parts.Select(part => part with
        {
            Id = map[part.Id], Group = group, Tweens = null,
            Parent = part.Parent is { } parent && map.TryGetValue(parent, out var mapped) ? mapped : null,
            X = swapView ? part.X : part.X + dx, Y = swapView ? part.Y : part.Y + dy,
            SwapSet = swapView ? part.SwapSet ?? SetOf(part) : null,
            Opacity = swapView ? 0 : part.Opacity
        }).ToArray();
        return (originals, copies);
    }

    /// <summary>
    /// A fresh copy of the character's parts for dropping into a layer: new ids with parents following, moved so the whole is centred on
    /// (<paramref name="centreX"/>, <paramref name="centreY"/>) and kept inside the page, grouped under <paramref name="group"/>, and drawn in front.
    /// </summary>
    public static CanvasObject[] Instantiate(Character character, double centreX, double centreY, double pageWidth, double pageHeight, string? group)
    {
        var map = character.Parts.ToDictionary(part => part.Id, _ => Guid.NewGuid());
        var left = character.Parts.Min(p => p.X);
        var top = character.Parts.Min(p => p.Y);
        var right = character.Parts.Max(p => p.X + p.Width);
        var bottom = character.Parts.Max(p => p.Y + p.Height);
        var dx = Math.Clamp(centreX - (left + right) / 2, -left, pageWidth - right);
        var dy = Math.Clamp(centreY - (top + bottom) / 2, -top, pageHeight - bottom);
        return character.Parts.Select(part => part with
        {
            Id = map[part.Id], X = part.X + dx, Y = part.Y + dy, Group = group, Tweens = null,
            Parent = part.Parent is { } parent && map.TryGetValue(parent, out var mapped) ? mapped : null,
            StackAfter = part.Kind is ObjectKinds.Gradient or ObjectKinds.Image or ObjectKinds.Drawing ? ObjectKinds.InFront : part.StackAfter
        }).ToArray();
    }

    /// <summary>The character's parts posed for <paramref name="clip"/> at <paramref name="time"/> ticks into it (looping when <paramref name="loop"/>).</summary>
    public static CanvasObject[] Pose(Character character, AnimationClip clip, double time, bool loop = false)
    {
        if (loop && clip.Length > 0) time %= clip.Length;
        var applied = ClipOps.Apply(character.Parts, clip, 0);
        return ObjectAnimator.Pose(applied, time);
    }
}

/// <summary>Capturing a stretch of animation as a clip and laying a clip onto objects at any tick, speed, direction and repeat count.</summary>
public static class ClipOps
{
    private static double RestOffset(CanvasObject rest, string property) => property switch
    {
        TweenProperties.X => rest.X,
        TweenProperties.Y => rest.Y,
        TweenProperties.Rotation => rest.Rotation,
        _ => 0
    };

    /// <summary>
    /// A clip of the animation on <paramref name="objects"/> between <paramref name="from"/> and <paramref name="to"/> (default: from the first key to the last),
    /// starting at time 0. Returns null when nothing in range is animated.
    /// </summary>
    public static AnimationClip? Capture(IReadOnlyList<CanvasObject> objects, string name, double? from = null, double? to = null)
    {
        var animated = objects.Where(item => item.Tweens is { Length: > 0 } && !string.IsNullOrWhiteSpace(item.Name)).ToList();
        var times = animated.SelectMany(item => item.Tweens!).SelectMany(tween => tween.Keys).Select(key => key.Time).ToList();
        if (times.Count == 0) return null;
        var start = from ?? times.Min();
        var end = to ?? times.Max();
        if (end <= start) return null;
        var parts = new Dictionary<string, ObjectTween[]>();
        foreach (var item in animated)
        {
            var rest = ObjectAnimator.Rest(item);
            var tweens = new List<ObjectTween>();
            foreach (var tween in item.Tweens!)
            {
                var offset = RestOffset(rest, tween.Property);
                var keys = new List<Keyframe> { new(0, KeyframeTrack.Evaluate(tween.Keys, start) - offset, EasingAt(tween.Keys, start)) };
                keys.AddRange(tween.Keys.Where(key => key.Time > start && key.Time < end).Select(key => new Keyframe(Math.Round(key.Time - start, 3), key.Value - offset, key.Easing)));
                keys.Add(new Keyframe(Math.Round(end - start, 3), KeyframeTrack.Evaluate(tween.Keys, end) - offset));
                tweens.Add(new ObjectTween(tween.Property, keys.ToArray()));
            }
            parts[item.Name!] = tweens.ToArray();
        }
        return new AnimationClip(name, Math.Round(end - start, 3), parts);
    }

    private static Easing? EasingAt(Keyframe[] keys, double time)
    {
        Keyframe? before = null;
        foreach (var key in keys) if (key.Time <= time) before = key; else break;
        return before?.Easing;
    }

    /// <summary>
    /// Lays <paramref name="clip"/> onto the objects whose names match its parts, starting at <paramref name="startTick"/>. <paramref name="speed"/> 2 plays it twice as fast;
    /// <paramref name="repeats"/> plays it that many times in a row; <paramref name="reversed"/> plays it backwards. Keys already on those properties inside the
    /// clip's time span are replaced; keys outside it stay.
    /// </summary>
    public static CanvasObject[] Apply(IReadOnlyList<CanvasObject> objects, AnimationClip clip, double startTick, double speed = 1, int repeats = 1, bool reversed = false)
    {
        speed = Math.Clamp(speed, 0.05, 20);
        repeats = Math.Clamp(repeats, 1, 200);
        var span = clip.Length * repeats / speed;
        return objects.Select(item =>
        {
            if (item.Name == null || !clip.Parts.TryGetValue(item.Name, out var tweens)) return item;
            var rest = ObjectAnimator.Rest(item);
            var merged = (item.Tweens ?? Array.Empty<ObjectTween>()).ToDictionary(tween => tween.Property, tween => tween.Keys);
            foreach (var tween in tweens)
            {
                var offset = RestOffset(rest, tween.Property);
                var keys = merged.TryGetValue(tween.Property, out var existing)
                    ? existing.Where(key => key.Time < startTick - 1e-6 || key.Time > startTick + span + 1e-6).ToArray()
                    : Array.Empty<Keyframe>();
                for (var cycle = 0; cycle < repeats; cycle++)
                    foreach (var key in tween.Keys)
                    {
                        var local = reversed ? clip.Length - key.Time : key.Time;
                        var time = Math.Round(startTick + (cycle * clip.Length + local) / speed, 3);
                        // A repeat starts the instant the last one ends: nudge its first key a thousandth of a tick on, so the last pose is still reached.
                        if (cycle > 0 && keys.Any(existing => Math.Abs(existing.Time - time) < 1e-6)) time = Math.Round(time + 0.001, 3);
                        keys = KeyframeTrack.SetKey(keys, new Keyframe(time, key.Value + offset, key.Easing));
                    }
                merged[tween.Property] = keys;
            }
            return item with { Tweens = merged.Select(pair => new ObjectTween(pair.Key, pair.Value)).ToArray() };
        }).ToArray();
    }

    /// <summary>
    /// A pose: how the objects look at <paramref name="tick"/> (offsets of position and rotation from rest, and opacity), saved as a one-tick clip. Laying it
    /// onto a character puts every part into that pose from the playhead on. Parts that are at rest and fully visible are left out.
    /// </summary>
    public static AnimationClip? CapturePose(IReadOnlyList<CanvasObject> objects, string name, double tick)
    {
        var parts = new Dictionary<string, ObjectTween[]>();
        foreach (var item in objects)
        {
            if (string.IsNullOrWhiteSpace(item.Name)) continue;
            var rest = ObjectAnimator.Rest(item);
            var now = ObjectAnimator.At(item, tick);
            var tweens = new List<ObjectTween>();
            void Hold(string property, double value) => tweens.Add(new ObjectTween(property, new[] { new Keyframe(0, value, new Easing(EasingKinds.Hold)), new Keyframe(1, value) }));
            if (Math.Abs(now.X - rest.X) > 1e-6) Hold(TweenProperties.X, now.X - rest.X);
            if (Math.Abs(now.Y - rest.Y) > 1e-6) Hold(TweenProperties.Y, now.Y - rest.Y);
            if (Math.Abs(now.Rotation - rest.Rotation) > 1e-6) Hold(TweenProperties.Rotation, now.Rotation - rest.Rotation);
            if (item.SwapSet != null || Math.Abs(now.Opacity - 1) > 1e-6) Hold(TweenProperties.Opacity, now.Opacity);
            if (tweens.Count > 0) parts[item.Name!] = tweens.ToArray();
        }
        return parts.Count == 0 ? null : new AnimationClip(name, 1, parts);
    }

    /// <summary>The ticks a clip occupies when laid down with these settings.</summary>
    public static double Duration(AnimationClip clip, double speed = 1, int repeats = 1) => clip.Length * Math.Clamp(repeats, 1, 200) / Math.Clamp(speed, 0.05, 20);
}

/// <summary>The user's character library: one JSON file of characters, kept between sessions and between animations.</summary>
public static class CharacterLibrary
{
    private const long MaxBytes = 128L * 1024 * 1024;

    public static Character[] Load(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes) return Array.Empty<Character>();
            var characters = JsonSerializer.Deserialize<Character[]>(File.ReadAllText(path));
            return characters?.Where(CharacterRules.IsValid).ToArray() ?? Array.Empty<Character>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return Array.Empty<Character>(); }
    }

    public static void Save(string path, IEnumerable<Character> characters)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(characters.ToArray()));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>The library with <paramref name="character"/> added, or replacing the one with the same name (case-insensitive).</summary>
    public static Character[] Upsert(IEnumerable<Character> library, Character character) =>
        library.Where(c => !string.Equals(c.Name, character.Name, StringComparison.OrdinalIgnoreCase)).Append(character)
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public static Character[] Remove(IEnumerable<Character> library, string name) =>
        library.Where(c => !string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
}
