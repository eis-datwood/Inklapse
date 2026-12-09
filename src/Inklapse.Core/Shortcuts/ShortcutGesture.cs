using System.Text;
using System.Text.RegularExpressions;

namespace Inklapse.Core.Shortcuts;

/// <summary>
/// A key plus modifiers, stored as text such as "Ctrl+Shift+Z" or "F7". Key names are the UI toolkit's key names
/// ("Z", "F7", "OemComma"). "Ctrl" means the platform's main command key, which the app maps to Cmd on macOS.
/// </summary>
public readonly partial record struct ShortcutGesture(string Key, bool Ctrl = false, bool Alt = false, bool Shift = false, bool Meta = false)
{
    /// <summary>Escape always leaves full screen, focus mode and selections, so it cannot be reassigned.</summary>
    public const string ReservedKey = "Escape";

    private static readonly string[] ModifierKeys = { "LeftCtrl", "RightCtrl", "LeftShift", "RightShift", "LeftAlt", "RightAlt", "LWin", "RWin", "None" };

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]{0,23}$")]
    private static partial Regex KeyName();

    /// <summary>True when Ctrl, Alt or Meta is held, so the gesture cannot be mistaken for typing text.</summary>
    public bool HasCommandModifier => Ctrl || Alt || Meta;

    /// <summary>False for a bare modifier key, or Escape.</summary>
    public bool IsAssignable =>
        !string.Equals(Key, ReservedKey, StringComparison.OrdinalIgnoreCase) && !ModifierKeys.Contains(Key, StringComparer.OrdinalIgnoreCase);

    public static bool TryParse(string? text, out ShortcutGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        bool ctrl = false, alt = false, shift = false, meta = false;
        foreach (var part in parts[..^1])
        {
            ref var flag = ref Modifier(part, ref ctrl, ref alt, ref shift, ref meta, out var known);
            if (!known || flag) return false;
            flag = true;
        }
        if (!KeyName().IsMatch(parts[^1])) return false;
        gesture = new ShortcutGesture(char.ToUpperInvariant(parts[^1][0]) + parts[^1][1..], ctrl, alt, shift, meta);
        return true;
    }

    private static ref bool Modifier(string name, ref bool ctrl, ref bool alt, ref bool shift, ref bool meta, out bool known)
    {
        known = true;
        switch (name.ToLowerInvariant())
        {
            case "ctrl" or "control" or "cmd": return ref ctrl;
            case "alt": return ref alt;
            case "shift": return ref shift;
            case "meta" or "win": return ref meta;
            default: known = false; return ref ctrl;
        }
    }

    /// <summary>The canonical text, always in the order Ctrl, Alt, Shift, Meta, then the key.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        if (Ctrl) text.Append("Ctrl+");
        if (Alt) text.Append("Alt+");
        if (Shift) text.Append("Shift+");
        if (Meta) text.Append("Meta+");
        return text.Append(Key).ToString();
    }
}
