namespace Inklapse.Core.Shortcuts;

/// <summary>One command the user can bind a key to. <c>Default</c> is the gesture text, or empty when it has no default key.</summary>
public sealed record ShortcutAction(string Id, string Name, string Category, string Default);

/// <summary>Every customizable shortcut, in the order the Settings page lists them.</summary>
public static class ShortcutCatalog
{
    public const string FileCategory = "File";
    public const string EditCategory = "Edit";
    public const string AnimationCategory = "Animation";
    public const string ViewCategory = "View";
    public const string ColorsCategory = "Colors";
    public const string ToolsCategory = "Tools";

    public const string InsertFrame = "anim.addFrame";

    /// <summary>The id of the action that selects a toolbox slot's tool.</summary>
    public static string ToolId(DrawingTool slot) => "tool." + slot;

    public static IReadOnlyList<ShortcutAction> All { get; } = Build();

    public static ShortcutAction? Find(string id) => All.FirstOrDefault(action => action.Id == id);

    private static List<ShortcutAction> Build()
    {
        var actions = new List<ShortcutAction>
        {
            new("file.new", "New animation", FileCategory, "Ctrl+N"),
            new("file.open", "Open…", FileCategory, "Ctrl+O"),
            new("file.save", "Save", FileCategory, "Ctrl+S"),
            new("file.saveAs", "Save as…", FileCategory, "Ctrl+Shift+S"),
            new("file.export", "Export animation…", FileCategory, ""),

            new("edit.undo", "Undo", EditCategory, "Ctrl+Z"),
            new("edit.redo", "Redo", EditCategory, "Ctrl+Shift+Z"),
            new("edit.redoAlt", "Redo (alternate)", EditCategory, "Ctrl+Y"),
            new("edit.cut", "Cut marquee", EditCategory, "Ctrl+X"),
            new("edit.copy", "Copy marquee", EditCategory, "Ctrl+C"),
            new("edit.paste", "Paste", EditCategory, "Ctrl+V"),
            new("edit.selectAll", "Select all (marquee)", EditCategory, "Ctrl+A"),
            new("edit.makeObject", "Copy selection to new object", EditCategory, "Ctrl+J"),
            new("edit.makeDrawing", "Make selected strokes into an object", EditCategory, "Ctrl+Shift+J"),
            new("edit.releaseDrawing", "Release object back to strokes", EditCategory, "Ctrl+Alt+J"),
            new("edit.fill", "Fill selection with foreground color", EditCategory, "Alt+Back"),
            new("edit.delete", "Delete selection", EditCategory, "Delete"),
            new("edit.deselect", "Deselect marquee", EditCategory, "Ctrl+D"),
            new("edit.properties", "Object properties", EditCategory, "Alt+Enter"),
            new("edit.settings", "Settings", EditCategory, "Ctrl+OemComma"),

            new("anim.play", "Play / stop", AnimationCategory, "Space"),
            new("anim.previous", "Previous frame", AnimationCategory, ""),
            new("anim.next", "Next frame", AnimationCategory, ""),
            new(InsertFrame, "Insert new frame", AnimationCategory, "F7"),
            new("anim.duplicate", "Duplicate frame", AnimationCategory, ""),
            new("anim.delete", "Delete frame", AnimationCategory, ""),

            new("view.brush", "Brush settings", ViewCategory, "F5"),
            new("view.fullscreen", "Full screen", ViewCategory, "F11"),
            new("view.focus", "Focused editing", ViewCategory, "F12"),
            new("view.fit", "Fit canvas", ViewCategory, ""),
            new("view.layers", "Layers panel", ViewCategory, ""),
            new("view.history", "History panel", ViewCategory, ""),

            new("colors.reset", "Reset colors", ColorsCategory, "D"),
            new("colors.swap", "Swap colors", ColorsCategory, "X"),
        };
        foreach (var slot in ToolCatalog.Slots)
        {
            var info = ToolCatalog.Info(slot);
            actions.Add(new ShortcutAction(ToolId(slot), info.FlyoutName, ToolsCategory, info.Shortcut));
        }
        return actions;
    }
}
