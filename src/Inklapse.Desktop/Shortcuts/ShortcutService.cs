using Avalonia.Controls;
using Avalonia.Input;

namespace Inklapse.Desktop.Shortcuts;

/// <summary>
/// Turns key presses into shortcut action ids using the user's current bindings, and shows bindings as text.
/// "Ctrl" in a stored gesture means the platform's main command key: Control on Windows and Linux, Command on macOS.
/// </summary>
public static class ShortcutService
{
    private const KeyModifiers Relevant = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta;
    private static readonly KeyModifiers PrimaryKey = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    /// <summary>The platform's main command modifier (Ctrl, or Cmd on macOS).</summary>
    public static KeyModifiers PrimaryModifier => PrimaryKey;

    private static readonly KeyModifiers OtherKey = OperatingSystem.IsMacOS() ? KeyModifiers.Control : KeyModifiers.Meta;

    private static ShortcutMap map = new(SettingsService.Current.Shortcuts);
    private static Dictionary<(Key, KeyModifiers), string> lookup = BuildLookup();

    static ShortcutService()
    {
        SettingsService.Changed += () => { map = new ShortcutMap(SettingsService.Current.Shortcuts); lookup = BuildLookup(); };
    }

    /// <summary>The bindings currently in force.</summary>
    public static ShortcutMap Current => map;

    /// <summary>The action bound to this key press, or null.</summary>
    public static string? Find(KeyEventArgs e) => lookup.GetValueOrDefault((e.Key, e.KeyModifiers & Relevant));

    /// <summary>The gesture the user just pressed, or null for a press of no key at all.</summary>
    public static ShortcutGesture? FromEvent(KeyEventArgs e)
    {
        if (e.Key == Key.None) return null;
        var modifiers = e.KeyModifiers;
        return new ShortcutGesture(e.Key.ToString(), modifiers.HasFlag(PrimaryKey), modifiers.HasFlag(KeyModifiers.Alt),
            modifiers.HasFlag(KeyModifiers.Shift), modifiers.HasFlag(OtherKey));
    }

    /// <summary>
    /// True when the key is plain typing going into a text or number field (a letter, digit or symbol with no Ctrl/Alt),
    /// so single-key shortcuts must not steal it. Function keys and Ctrl/Alt combinations still work in text fields.
    /// </summary>
    public static bool IsTextEntry(KeyEventArgs e) =>
        e.Source is TextBox or NumericUpDown && !e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Alt) &&
        !e.KeyModifiers.HasFlag(KeyModifiers.Meta) && e.Key is not (>= Key.F1 and <= Key.F24);

    /// <summary>The binding as a menu gesture, or null when the action has no shortcut.</summary>
    public static KeyGesture? MenuGesture(string actionId) =>
        TryResolve(map.GestureOf(actionId), out var key, out var modifiers) ? new KeyGesture(key, modifiers) : null;

    /// <summary>The binding as text for menus and tooltips, such as "Ctrl+Shift+Z"; empty when unbound.</summary>
    public static string Display(string actionId) => DisplayGesture(map.GestureOf(actionId));

    public static string DisplayGesture(string gestureText)
    {
        if (!ShortcutGesture.TryParse(gestureText, out var gesture)) return "";
        var parts = new List<string>();
        if (gesture.Ctrl) parts.Add(OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl");
        if (gesture.Alt) parts.Add("Alt");
        if (gesture.Shift) parts.Add("Shift");
        if (gesture.Meta) parts.Add(OperatingSystem.IsMacOS() ? "Ctrl" : "Win");
        parts.Add(KeyText(gesture.Key));
        return string.Join('+', parts);
    }

    private static string KeyText(string key) => key switch
    {
        "OemComma" => ",", "OemPeriod" => ".", "OemMinus" => "-", "OemPlus" => "+", "OemQuestion" => "/", "OemSemicolon" => ";",
        "OemOpenBrackets" => "[", "OemCloseBrackets" => "]", "OemTilde" => "`", "OemQuotes" => "'", "OemPipe" => "\\",
        "Return" => "Enter", "Back" => "Backspace", "Prior" => "Page Up", "Next" => "Page Down",
        _ when key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1]) => key[1].ToString(),
        _ => key
    };

    private static Dictionary<(Key, KeyModifiers), string> BuildLookup()
    {
        var result = new Dictionary<(Key, KeyModifiers), string>();
        foreach (var action in ShortcutCatalog.All)
            if (TryResolve(map.GestureOf(action.Id), out var key, out var modifiers)) result.TryAdd((key, modifiers), action.Id);
        return result;
    }

    private static bool TryResolve(string gestureText, out Key key, out KeyModifiers modifiers)
    {
        key = Key.None;
        modifiers = KeyModifiers.None;
        if (!ShortcutGesture.TryParse(gestureText, out var gesture) || !Enum.TryParse(gesture.Key, true, out key)) return false;
        if (gesture.Ctrl) modifiers |= PrimaryKey;
        if (gesture.Alt) modifiers |= KeyModifiers.Alt;
        if (gesture.Shift) modifiers |= KeyModifiers.Shift;
        if (gesture.Meta) modifiers |= OtherKey;
        return true;
    }
}
