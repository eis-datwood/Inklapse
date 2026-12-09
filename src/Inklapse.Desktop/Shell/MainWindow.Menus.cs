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

    private static MenuItem Item(string header, Action action, KeyGesture? gesture = null, Button? enabledLike = null)
    {
        var item = new MenuItem { Header = header, InputGesture = gesture };
        item.Click += (_, _) => action();
        if (enabledLike != null) item.Bind(IsEnabledProperty, enabledLike.GetObservable(IsEnabledProperty));
        return item;
    }

    /// <summary>A menu entry that toggles a checkbox and shows its state with a check mark.</summary>
    private static MenuItem CheckItem(string header, CheckBox source)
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
            Item("_New animation", async () => await FileAction(NewProject), new KeyGesture(Key.N, Primary)),
            Item("_Open…", async () => await FileAction(OpenProject), new KeyGesture(Key.O, Primary)),
            new Separator(),
            Item("_Save", async () => await FileAction(async () => { await SaveProject(false); }), new KeyGesture(Key.S, Primary)),
            Item("Save _as…", async () => await FileAction(async () => { await SaveProject(true); }), new KeyGesture(Key.S, Primary | KeyModifiers.Shift)),
            new Separator(),
            Item("_Export video…", async () => await FileAction(async () => await ExportDialog.Show(this, canvas.ExportProject(CurrentFps), currentPath))),
            Item("E_xit", Close)
        }
    };

    private MenuItem? propertiesItemField;

    /// <summary>Enabled only while an object is selected; refreshed with the other command states.</summary>
    private MenuItem propertiesItem => propertiesItemField ??=
        Item("Object _properties…", inspector.Show, new KeyGesture(Key.Enter, KeyModifiers.Alt));

    private MenuItem BuildEditMenu() => new()
    {
        Header = "_Edit",
        Items =
        {
            Item("_Undo", canvas.Undo, new KeyGesture(Key.Z, Primary), undo),
            Item("_Redo", canvas.Redo, new KeyGesture(Key.Z, Primary | KeyModifiers.Shift), redo),
            new Separator(),
            propertiesItem,
            Item("_Paste image", async () => await PasteImage(), new KeyGesture(Key.V, Primary)),
            Item("_Import image…", async () => await ImportImageAt(canvas.LastDocumentPoint)),
            new Separator(),
            Item("_Clear frame", canvas.ClearDrawing, enabledLike: clear),
            new Separator(),
            Item("_Settings…", () => SettingsWindow.ShowOrActivate(this), new KeyGesture(Key.OemComma, Primary))
        }
    };

    private MenuItem BuildAnimationMenu()
    {
        var previous = Item("_Previous frame", () => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame - 1); });
        var next = Item("_Next frame", () => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame + 1); });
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
                Item("_Play / Stop", playback.Toggle), previous, next, new Separator(),
                Item("_Add blank frame", () => { StopPlayback(); canvas.AddFrame(false); }, enabledLike: addFrame),
                Item("D_uplicate frame", () => { StopPlayback(); canvas.AddFrame(true); }, enabledLike: duplicateFrame),
                Item("_Delete frame", () => { StopPlayback(); canvas.DeleteFrame(); }, enabledLike: deleteFrame),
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
            CheckItem("_Onion skin", onion),
            CheckItem("Edit _background", backgroundMode),
            Item("_History panel", dock.ToggleHistory),
            Item("_Reset panel layout", () => { dock.ResetLayout(); canvas.Focus(); }),
            Item("_Brush settings…", ShowBrushSettings, new KeyGesture(Key.F5)),
            Item("_Fit canvas", canvas.ResetZoom),
            Item("F_ull screen", ToggleFullScreen, new KeyGesture(Key.F11)),
            Item("_Focused editing", ToggleFocus, new KeyGesture(Key.F12))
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
