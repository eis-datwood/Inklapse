namespace Inklapse.Core.Shortcuts;

/// <summary>
/// The gestures actually in force: each action's default, changed by the user's overrides. An override of "" means
/// "no shortcut". Overrides that are damaged, reserved, or unknown are ignored so a bad settings file cannot break typing.
/// </summary>
public sealed class ShortcutMap
{
    private readonly Dictionary<string, string> gestureByAction = new();
    private readonly Dictionary<string, string> actionByGesture = new(StringComparer.OrdinalIgnoreCase);

    public ShortcutMap(IReadOnlyDictionary<string, string>? overrides = null)
    {
        foreach (var action in ShortcutCatalog.All)
        {
            var text = overrides != null && overrides.TryGetValue(action.Id, out var custom) ? Accept(custom, action.Default) : Canonical(action.Default);
            gestureByAction[action.Id] = text;
            if (text != "") actionByGesture.TryAdd(text, action.Id);
        }
    }

    /// <summary>The canonical gesture text for an action, or "" when it has none.</summary>
    public string GestureOf(string actionId) => gestureByAction.GetValueOrDefault(actionId, "");

    /// <summary>The action that owns the gesture, or null when it is free.</summary>
    public string? OwnerOf(ShortcutGesture gesture) => actionByGesture.GetValueOrDefault(gesture.ToString());

    /// <summary>Returns new overrides with <paramref name="gesture"/> given to the action. If another action had it, that one loses it.</summary>
    public static Dictionary<string, string> Assign(IReadOnlyDictionary<string, string>? current, string actionId, ShortcutGesture gesture, out string? displacedActionId)
    {
        var updated = Copy(current);
        displacedActionId = new ShortcutMap(current).OwnerOf(gesture);
        if (displacedActionId == actionId) displacedActionId = null;
        if (displacedActionId != null) Store(updated, displacedActionId, "");
        Store(updated, actionId, gesture.ToString());
        return updated;
    }

    /// <summary>Returns new overrides with the action's shortcut removed (not reset to its default).</summary>
    public static Dictionary<string, string> Unbind(IReadOnlyDictionary<string, string>? current, string actionId)
    {
        var updated = Copy(current);
        Store(updated, actionId, "");
        return updated;
    }

    /// <summary>Returns new overrides with the action back on its default gesture.</summary>
    public static Dictionary<string, string> Reset(IReadOnlyDictionary<string, string>? current, string actionId)
    {
        var updated = Copy(current);
        updated.Remove(actionId);
        return updated;
    }

    private static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string>? source) =>
        source == null ? new() : new Dictionary<string, string>(source);

    /// <summary>Stores a value, dropping the entry when it just repeats the default (so settings only hold real changes).</summary>
    private static void Store(Dictionary<string, string> overrides, string actionId, string value)
    {
        var defaultText = ShortcutCatalog.Find(actionId) is { } action ? Canonical(action.Default) : "";
        if (value == defaultText) overrides.Remove(actionId);
        else overrides[actionId] = value;
    }

    private static string Accept(string text, string fallbackDefault) =>
        text == "" ? "" : ShortcutGesture.TryParse(text, out var gesture) && gesture.IsAssignable ? gesture.ToString() : Canonical(fallbackDefault);

    private static string Canonical(string text) => ShortcutGesture.TryParse(text, out var gesture) ? gesture.ToString() : "";
}
