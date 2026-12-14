using Avalonia.Input;

namespace Inklapse.Desktop.Shell;

/// <summary>
/// Everything a keyboard shortcut can do. Each action has an id from <see cref="ShortcutCatalog"/>; which key triggers it
/// is the user's choice (see <see cref="ShortcutService"/>), so this file never mentions a key.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>What an action does, and (optionally) when it applies. A shortcut whose <c>When</c> is false is ignored, so the key can fall through.</summary>
    private readonly record struct ShortcutHandler(Func<Task> Run, Func<bool>? When = null);

    private readonly Dictionary<string, ShortcutHandler> actions = new();

    private void Add(string id, Func<Task> run, Func<bool>? when = null) => actions[id] = new ShortcutHandler(run, when);

    private void AddSync(string id, Action run, Func<bool>? when = null) =>
        actions[id] = new ShortcutHandler(() => { run(); return Task.CompletedTask; }, when);

    private void RegisterActions()
    {
        RegisterFileActions();
        RegisterEditActions();
        RegisterAnimationActions();
        RegisterViewActions();
        foreach (var slot in ToolCatalog.Slots)
        {
            var tool = slot;
            AddSync(ShortcutCatalog.ToolId(tool), () => { SelectTool(SlotTool(tool)); canvas.Focus(); });
        }
        AddSync("colors.reset", colors.Reset);
        AddSync("colors.swap", colors.Swap);
    }

    private void RegisterFileActions()
    {
        Add("file.new", () => FileAction(NewProject));
        Add("file.open", () => FileAction(OpenProject));
        Add("file.save", () => FileAction(async () => { await SaveProject(false); }));
        Add("file.saveAs", () => FileAction(async () => { await SaveProject(true); }));
        Add("file.export", () => FileAction(async () => await ExportDialog.Show(this, canvas.ExportProject(CurrentFps), currentPath)));
    }

    private void RegisterEditActions()
    {
        AddSync("edit.undo", Undo);
        AddSync("edit.redo", Redo);
        AddSync("edit.redoAlt", Redo);
        Add("edit.cut", () => CopyRegion(cut: true), () => canvas.IsKeyboardFocusWithin && (canvas.HasMarqueeSelection || canvas.HasItemSelection));
        Add("edit.copy", () => CopyRegion(cut: false), () => canvas.IsKeyboardFocusWithin && (canvas.CanCopyRegion || canvas.HasItemSelection));
        Add("edit.paste", () => PasteImage(), () => canvas.IsKeyboardFocusWithin);
        AddSync("edit.selectAll", canvas.SelectAllRegion, () => canvas.IsKeyboardFocusWithin);
        AddSync("edit.fill", canvas.FillRegion, () => canvas.IsKeyboardFocusWithin && canvas.CanCopyRegion);
        AddSync("edit.makeObject", () => canvas.MakeObjectFromRegion(false), () => canvas.IsKeyboardFocusWithin && canvas.CanCopyRegion);
        AddSync("edit.makeDrawing", canvas.MakeDrawingObject, () => canvas.IsKeyboardFocusWithin && canvas.CanMakeDrawingObject);
        AddSync("edit.releaseDrawing", canvas.ReleaseDrawingObject, () => canvas.IsKeyboardFocusWithin && canvas.CanReleaseDrawingObject);
        canvas.RegionCommandRequested += RunRegionCommand;
        AddSync("edit.delete", DeleteSelection, DeleteApplies);
        AddSync("edit.deselect", canvas.ClearMarqueeSelection, () => canvas.HasMarqueeSelection);
        AddSync("edit.properties", inspector.Show, () => canvas.SelectedObject != null);
        AddSync("edit.settings", () => SettingsWindow.ShowOrActivate(this));
    }

    private void RegisterAnimationActions()
    {
        AddSync("anim.play", playback.Toggle);
        AddSync("anim.previous", PreviousFrame);
        AddSync("anim.next", NextFrame);
        AddSync(ShortcutCatalog.InsertFrame, InsertFrame);
        AddSync("anim.duplicate", DuplicateFrame);
        AddSync("anim.delete", RemoveFrame);
    }

    private void RegisterViewActions()
    {
        AddSync("view.brush", ShowBrushSettings);
        AddSync("view.fullscreen", ToggleFullScreen);
        AddSync("view.focus", ToggleFocus);
        AddSync("view.fit", canvas.ResetZoom);
        AddSync("view.layers", dock.ToggleLayers);
        AddSync("view.history", dock.ToggleHistory);
    }

    // ---- Shared by menus, buttons and shortcuts ----

    /// <summary>The selection buttons in the options bar and the selection's right-click menu.</summary>
    private void RunRegionCommand(string command)
    {
        switch (command)
        {
            case "fill": canvas.FillRegion(); break;
            case "object": canvas.MakeObjectFromRegion(false); break;
            case "moveobject": canvas.MakeObjectFromRegion(true); break;
            case "cut": _ = CopyRegion(cut: true); break;
            case "copy": _ = CopyRegion(cut: false); break;
            case "delete": canvas.DeleteMarqueeContents(); break;
            case "deselect": canvas.ClearMarqueeSelection(); break;
        }
        canvas.Focus();
    }

    private void Undo() { StopPlayback(); canvas.Undo(); }
    private void Redo() { StopPlayback(); canvas.Redo(); }
    private void PreviousFrame() { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame - 1); }
    private void NextFrame() { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame + 1); }

    /// <summary>Inserts a blank frame after the current one and selects it.</summary>
    private void InsertFrame() { StopPlayback(); canvas.AddFrame(false); }
    private void DuplicateFrame() { StopPlayback(); canvas.AddFrame(true); }
    private void RemoveFrame() { StopPlayback(); canvas.DeleteFrame(); }

    /// <summary>Delete means the marquee contents, the selected timeline block, or the selected object, depending on where focus is.</summary>
    private bool DeleteApplies() =>
        canvas.IsKeyboardFocusWithin && (canvas.HasMarqueeSelection || canvas.SelectedObject != null || canvas.HasItemSelection || canvas.CanDeleteNode) ||
        timelineView.IsKeyboardFocusWithin && canvas.CanDeleteSelectedExposure;

    private void DeleteSelection()
    {
        if (canvas.IsKeyboardFocusWithin && canvas.CanDeleteNode) canvas.DeleteSelectedNode();
        else if (canvas.IsKeyboardFocusWithin && canvas.HasMarqueeSelection) canvas.DeleteMarqueeContents();
        else if (timelineView.IsKeyboardFocusWithin && canvas.CanDeleteSelectedExposure) { StopPlayback(); canvas.DeleteSelectedExposure(); }
        else if (canvas.IsKeyboardFocusWithin && canvas.HasItemSelection) canvas.DeleteSelectedItems();
        else if (canvas.IsKeyboardFocusWithin && canvas.SelectedObject != null) canvas.DeleteSelectedObject();
    }
}
