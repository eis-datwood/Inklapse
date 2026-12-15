using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop.Shell;

/// <summary>The menu bar.</summary>
public sealed partial class MainWindow
{
    private Menu BuildMenu() => new()
    {
        Background = Brush.Parse("#1D2028"), Padding = new Thickness(12, 2),
        Items = { BuildFileMenu(), BuildEditMenu(), BuildAnimationMenu(), BuildViewMenu(), BuildHelpMenu() }
    };

    private readonly List<(MenuItem Item, string ActionId)> shortcutItems = new();

    /// <summary>A menu entry. When it has a shortcut action it shows the user's current key, and follows changes to it.</summary>
    private MenuItem Item(string header, Action action, string? shortcutId = null, Button? enabledLike = null)
    {
        var item = new MenuItem { Header = header };
        if (shortcutId != null)
        {
            item.InputGesture = ShortcutService.MenuGesture(shortcutId);
            shortcutItems.Add((item, shortcutId));
        }
        item.Click += (_, _) => action();
        if (enabledLike != null) item.Bind(IsEnabledProperty, enabledLike.GetObservable(IsEnabledProperty));
        return item;
    }

    private void RefreshMenuGestures()
    {
        foreach (var (item, id) in shortcutItems) item.InputGesture = ShortcutService.MenuGesture(id);
    }

    /// <summary>A menu entry that toggles a checkbox and shows its state with a check mark.</summary>
    private MenuItem CheckItem(string header, CheckBox source)
    {
        var item = Item(header, () => source.IsChecked = source.IsChecked != true);
        var mark = new CheckBox { IsChecked = source.IsChecked, IsHitTestVisible = false, Focusable = false };
        item.Icon = mark;
        source.IsCheckedChanged += (_, _) => mark.IsChecked = source.IsChecked;
        return item;
    }

    private MenuItem BuildFileMenu() => new()
    {
        Header = "_File",
        Items =
        {
            Item("_New animation", async () => await FileAction(NewProject), "file.new"),
            Item("_Open…", async () => await FileAction(OpenProject), "file.open"),
            BuildRecentMenu(),
            new Separator(),
            Item("_Save", async () => await FileAction(async () => { await SaveProject(false); }), "file.save"),
            Item("Save _as…", async () => await FileAction(async () => { await SaveProject(true); }), "file.saveAs"),
            new Separator(),
            Item("_Export animation…", async () => await FileAction(async () => await ExportDialog.Show(this, canvas.ExportProject(CurrentFps), currentPath)), "file.export"),
            Item("E_xit", Close)
        }
    };

    private MenuItem? propertiesItemField;

    /// <summary>Enabled only while an object is selected; refreshed with the other command states.</summary>
    private MenuItem propertiesItem => propertiesItemField ??=
        Item("Object _properties…", inspector.Show, "edit.properties");

    /// <summary>File ▸ Open Recent: the last projects opened or saved, newest first, rebuilt each time the submenu opens.</summary>
    private MenuItem BuildRecentMenu()
    {
        var menu = new MenuItem { Header = "Open _Recent", IsEnabled = SettingsService.Current.RecentFiles.Count > 0 };
        void Fill()
        {
            menu.Items.Clear();
            var recent = SettingsService.Current.RecentFiles;
            menu.IsEnabled = recent.Count > 0;
            for (var i = 0; i < recent.Count; i++)
            {
                var path = recent[i];
                var item = new MenuItem { Header = $"{(i < 9 ? "_" : "")}{i + 1}  {Path.GetFileName(path)}" };
                ToolTip.SetTip(item, path);
                item.Click += async (_, _) => await FileAction(() => OpenRecent(path));
                menu.Items.Add(item);
            }
            if (recent.Count == 0) return;
            menu.Items.Add(new Separator());
            var clear = new MenuItem { Header = "_Clear recent list" };
            clear.Click += (_, _) => SettingsService.Update(settings => settings with { RecentFiles = new List<string>() });
            menu.Items.Add(clear);
        }
        SettingsService.Changed += Fill;
        Fill();
        return menu;
    }

    private async Task OpenRecent(string path)
    {
        if (!File.Exists(path))
        {
            SettingsService.Update(settings => settings with { RecentFiles = RecentFiles.Remove(settings.RecentFiles, path) });
            await EditorDialog.Show(this, "Could not open project", $"{path} no longer exists, so it was removed from the recent list.", "OK");
            return;
        }
        await OpenProjectPath(path);
    }

    private MenuItem BuildEditMenu() => new()
    {
        Header = "_Edit",
        Items =
        {
            Item("_Undo", Undo, "edit.undo", undo),
            Item("_Redo", Redo, "edit.redo", redo),
            new Separator(),
            propertiesItem,
            Item("Cu_t", async () => await CopyRegion(cut: true), "edit.cut"),
            Item("_Copy", async () => await CopyRegion(cut: false), "edit.copy"),
            Item("_Paste", async () => await PasteImage(), "edit.paste"),
            Item("Select _all", canvas.SelectAllRegion, "edit.selectAll"),
            Item("_Fill selection", canvas.FillRegion, "edit.fill"),
            Item("Copy selection to new _object", () => canvas.MakeObjectFromRegion(false), "edit.makeObject"),
            Item("Make strokes into an o_bject", canvas.MakeDrawingObject, "edit.makeDrawing"),
            Item("Release object to _strokes", canvas.ReleaseDrawingObject, "edit.releaseDrawing"),
            Item("Duplicate _rig", () => canvas.DuplicateRig(swapView: false)),
            Item("Duplicate as swap _view", () => canvas.DuplicateRig(swapView: true)),
            Item("S_how selected view here", canvas.ShowSelectedView),
            Item("_Import image…", async () => await ImportImageAt(canvas.LastDocumentPoint)),
            new Separator(),
            Item("_Clear frame", canvas.ClearDrawing, enabledLike: clear),
            new Separator(),
            Item("_Settings…", () => SettingsWindow.ShowOrActivate(this), "edit.settings")
        }
    };

    private MenuItem BuildAnimationMenu()
    {
        var previous = Item("_Previous frame", PreviousFrame, "anim.previous");
        var next = Item("_Next frame", NextFrame, "anim.next");
        void UpdateFrameItems()
        {
            previous.IsEnabled = canvas.SelectedFrame > 0;
            next.IsEnabled = canvas.SelectedFrame + 1 < canvas.FrameCount;
        }
        canvas.DrawingChanged += UpdateFrameItems;
        UpdateFrameItems();
        return new MenuItem
        {
            Header = "_Animation",
            Items =
            {
                Item("_Play / Stop", playback.Toggle, "anim.play"), previous, next, new Separator(),
                Item("_Insert new frame", InsertFrame, ShortcutCatalog.InsertFrame, addFrame),
                Item("D_uplicate frame", DuplicateFrame, "anim.duplicate", duplicateFrame),
                Item("_Delete frame", RemoveFrame, "anim.delete", deleteFrame),
                new Separator(),
                Item("Extend all rows to end (once)", () => { StopPlayback(); canvas.ExtendAllRowsToEndOnce(); })
            }
        };
    }

    private MenuItem BuildViewMenu() => new()
    {
        Header = "_View",
        Items =
        {
            Item("_Simple mode (on / off)", ToggleSimpleMode),
            CheckItem("_Onion skin", onion),
            CheckItem("Edit _background", backgroundMode),
            Item("_Layers panel", dock.ToggleLayers, "view.layers"),
            Item("_Parts panel", dock.ShowParts),
            Item("P_roperties panel", dock.ShowProperties),
            Item("_History panel", dock.ToggleHistory, "view.history"),
            Item("_Reset panel layout", () => { dock.ResetLayout(); canvas.Focus(); }),
            Item("_Brush settings…", ShowBrushSettings, "view.brush"),
            Item("_Characters panel", dock.ShowCharacters),
            Item("_Fit canvas", canvas.ResetZoom, "view.fit"),
            Item("F_ull screen", ToggleFullScreen, "view.fullscreen"),
            Item("_Focused editing", ToggleFocus, "view.focus")
        }
    };

    private MenuItem BuildHelpMenu() => new()
    {
        Header = "_Help",
        Items =
        {
            Item("Check for _updates…", async () => await CheckForUpdates(userInitiated: true)),
            Item("_About Inklapse", async () => await EditorDialog.Show(this, "About Inklapse",
                $"Version {DisplayedVersion()}\n\nPackaged Windows builds include FFmpeg under GPLv3. License and source information are in the licenses folder beside the app.", "OK"))
        }
    };

    private static string DisplayedVersion()
    {
        var informational = typeof(App).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "development";
        var version = informational.Split('+')[0];
#if DEBUG
        var revision = informational.Split('+').Skip(1).FirstOrDefault();
        return $"{version} (development build{(revision == null ? "" : $" {revision[..Math.Min(7, revision.Length)]}")})";
#else
        return version;
#endif
    }
}
