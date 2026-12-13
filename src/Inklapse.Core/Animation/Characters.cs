using System.Text.Json;
using Inklapse.Core.Model;

namespace Inklapse.Core.Animation;

/// <summary>
/// A saved animation of a character: its length in ticks and, for each part (by part id), the tweens that move it. Times start at 0, so the clip
/// can be dropped on any frame and played from there.
/// </summary>
public sealed record AnimationClip(string Name, double Length, Dictionary<Guid, ObjectTween[]> Parts);

/// <summary>A reusable rigged character: its parts (objects with parents and pivots at rest) and the clips (walk, wave, ...) made for them.</summary>
public sealed record Character(string Name, CanvasObject[] Parts, AnimationClip[] Clips);

public static class CharacterRules
{
    public const int MaxParts = 500, MaxClips = 200, MaxNameLength = 80;

    public static bool IsValid(Character character)
    {
        if (character?.Parts == null || character.Clips == null || !IsName(character.Name)) return false;
        if (character.Parts.Length is 0 or > MaxParts || character.Clips.Length > MaxClips) return false;
        var ids = new HashSet<Guid>();
        foreach (var part in character.Parts)
            if (part == null || part.Id == Guid.Empty || !ids.Add(part.Id) || !ObjectAnimator.IsValid(part)) return false;
        foreach (var clip in character.Clips)
        {
            if (clip?.Parts == null || !IsName(clip.Name) || !double.IsFinite(clip.Length) || clip.Length <= 0) return false;
            foreach (var (id, tweens) in clip.Parts)
            {
                if (!ids.Contains(id) || tweens == null) return false;
                if (!ObjectAnimator.IsValid(character.Parts[0] with { Tweens = tweens, Parent = null })) return false;
            }
        }
        return true;
    }

    private static bool IsName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength;

    /// <summary>The character's parts posed for <paramref name="clip"/> at <paramref name="time"/> ticks into it (looping when <paramref name="loop"/>).</summary>
    public static CanvasObject[] Pose(Character character, AnimationClip clip, double time, bool loop = false)
    {
        if (loop && clip.Length > 0) time %= clip.Length;
        var animated = character.Parts
            .Select(part => clip.Parts.TryGetValue(part.Id, out var tweens) ? part with { Tweens = tweens } : part).ToArray();
        return ObjectAnimator.Pose(animated, time);
    }

    /// <summary>A copy of the character for dropping into a project: every part gets a fresh id, with parents and clip tracks following.</summary>
    public static Character WithFreshIds(Character character)
    {
        var map = character.Parts.ToDictionary(part => part.Id, _ => Guid.NewGuid());
        return character with
        {
            Parts = character.Parts.Select(part => part with { Id = map[part.Id], Parent = part.Parent is { } p && map.TryGetValue(p, out var np) ? np : null }).ToArray(),
            Clips = character.Clips.Select(clip => clip with { Parts = clip.Parts.ToDictionary(pair => map[pair.Key], pair => pair.Value) }).ToArray()
        };
    }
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
