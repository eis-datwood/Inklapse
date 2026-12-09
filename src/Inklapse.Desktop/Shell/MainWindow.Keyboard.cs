using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Inklapse.Desktop.Shell;

/// <summary>Window-wide keyboard shortcuts. Each method handles one family of keys and returns true when it consumed the key.</summary>
public sealed partial class MainWindow
{
    private void WireKeyboard() => AddHandler(KeyDownEvent, async (_, e) => await HandleKeyDown(e), RoutingStrategies.Tunnel);

    private async Task HandleKeyDown(KeyEventArgs e)
    {
        if (fileBusy) return;
        if (HandlePanelKeys(e) || HandleInlineEditorKeys(e) || HandleViewKeys(e) || HandleToolKeys(e) ||
            HandleSelectionKeys(e) || HandleDeleteKeys(e) || HandleHistoryKeys(e))
            return;
        await HandleFileKeys(e);
    }

    private static bool Is(KeyEventArgs e, Key key, KeyModifiers modifiers = KeyModifiers.None) => e.Key == key && e.KeyModifiers == modifiers;

    /// <summary>F5 opens the Brush window; Alt+Enter opens the properties of the selected object.</summary>
    private bool HandlePanelKeys(KeyEventArgs e)
    {
        if (Is(e, Key.F5)) ShowBrushSettings();
        else if (Is(e, Key.OemComma, Primary)) SettingsWindow.ShowOrActivate(this);
        else if (Is(e, Key.Enter, KeyModifiers.Alt) && canvas.SelectedObject != null) inspector.Show();
        else return false;
        e.Handled = true;
        return true;
    }

    /// <summary>While typing in the on-canvas text box only Escape, Ctrl+Enter and Ctrl+S mean anything; every other key goes to the text.</summary>
    private bool HandleInlineEditorKeys(KeyEventArgs e)
    {
        if (!inlineEditor.HasKeyboardFocus) return false;
        var isSave = Is(e, Key.S, Primary);
        if (Is(e, Key.Escape)) { inlineEditor.Cancel(); e.Handled = true; }
        else if (Is(e, Key.Enter, Primary)) { inlineEditor.Commit(); e.Handled = true; }
        else if (isSave) inlineEditor.Commit();
        return e.Handled || !isSave;
    }

    /// <summary>F11 toggles full screen, F12 focused editing; Escape clears a selection, then leaves focused editing, then full screen.</summary>
    private bool HandleViewKeys(KeyEventArgs e)
    {
        if (Is(e, Key.F11)) ToggleFullScreen();
        else if (Is(e, Key.F12)) ToggleFocus();
        else if (Is(e, Key.Escape))
        {
            if (canvas.HasMarqueeSelection) canvas.ClearMarqueeSelection();
            if (focused) ExitFocus();
            else ExitFullScreen();
        }
        else return false;
        e.Handled = true;
        return true;
    }

    private bool HandleToolKeys(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Source is TextBox or NumericUpDown || !UseToolShortcut(e.Key)) return false;
        e.Handled = true;
        return true;
    }

    private bool HandleSelectionKeys(KeyEventArgs e)
    {
        if (!Is(e, Key.D, Primary) || !canvas.HasMarqueeSelection) return false;
        canvas.ClearMarqueeSelection();
        e.Handled = true;
        return true;
    }

    /// <summary>Delete removes the marquee contents, the selected timeline block, or the selected object, depending on focus.</summary>
    private bool HandleDeleteKeys(KeyEventArgs e)
    {
        if (!Is(e, Key.Delete)) return false;
        if (canvas.IsKeyboardFocusWithin && canvas.HasMarqueeSelection) canvas.DeleteMarqueeContents();
        else if (timelineView.IsKeyboardFocusWithin && canvas.CanDeleteSelectedExposure) { StopPlayback(); canvas.DeleteSelectedExposure(); }
        else if (canvas.IsKeyboardFocusWithin && canvas.SelectedObject != null) canvas.DeleteSelectedObject();
        else return false;
        e.Handled = true;
        return true;
    }

    private bool HandleHistoryKeys(KeyEventArgs e)
    {
        var undoKey = Is(e, Key.Z, Primary);
        if (!undoKey && !Is(e, Key.Z, Primary | KeyModifiers.Shift) && !Is(e, Key.Y, Primary)) return false;
        StopPlayback();
        if (undoKey) canvas.Undo();
        else canvas.Redo();
        e.Handled = true;
        return true;
    }

    /// <summary>Paste, New, Save, Save as and Open.</summary>
    private async Task HandleFileKeys(KeyEventArgs e)
    {
        if (Is(e, Key.V, Primary) && canvas.IsKeyboardFocusWithin) { e.Handled = true; await PasteImage(); }
        else if (Is(e, Key.N, Primary)) { e.Handled = true; await FileAction(NewProject); }
        else if (Is(e, Key.S, Primary) || Is(e, Key.S, Primary | KeyModifiers.Shift))
        {
            var saveAs = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            e.Handled = true;
            await FileAction(async () => { await SaveProject(saveAs); });
        }
        else if (Is(e, Key.O, Primary)) { e.Handled = true; await FileAction(OpenProject); }
    }
}
