using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Inklapse.Desktop.Shell;

/// <summary>Window-wide keyboard handling. Escape is fixed; every other shortcut is looked up in the user's bindings.</summary>
public sealed partial class MainWindow
{
    private void WireKeyboard()
    {
        RegisterActions();
        AddHandler(KeyDownEvent, async (_, e) => await HandleKeyDown(e), RoutingStrategies.Tunnel);
    }

    private async Task HandleKeyDown(KeyEventArgs e)
    {
        if (fileBusy) return;
        if (HandleInlineEditorKeys(e) || HandlePenKeys(e) || HandleEscape(e)) return;
        await RunShortcut(e);
    }

    /// <summary>Finds the action bound to the key and runs it. The key is marked handled before any waiting, so it is not also typed or routed on.</summary>
    private async Task RunShortcut(KeyEventArgs e)
    {
        if (ShortcutService.Find(e) is not { } id || !actions.TryGetValue(id, out var action)) return;
        if (ShortcutService.IsTextEntry(e) || action.When?.Invoke() == false) return;
        e.Handled = true;
        await action.Run();
    }

    /// <summary>The toolbox can float in its own window, which never sees the main window's keys; tool and colour shortcuts still work there.</summary>
    private bool RunToolboxShortcut(KeyEventArgs e)
    {
        if (ShortcutService.Find(e) is not { } id || !(id.StartsWith("tool.") || id.StartsWith("colors.")) || ShortcutService.IsTextEntry(e)) return false;
        Activate();
        canvas.Focus();
        e.Handled = true;
        _ = actions[id].Run();
        return true;
    }

    /// <summary>While typing in the on-canvas text box only Escape, Ctrl+Enter and Save mean anything; every other key goes to the text.</summary>
    private bool HandleInlineEditorKeys(KeyEventArgs e)
    {
        if (!inlineEditor.HasKeyboardFocus) return false;
        var isSave = ShortcutService.Find(e) == "file.save";
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) { inlineEditor.Cancel(); e.Handled = true; }
        else if (e.Key == Key.Enter && e.KeyModifiers == ShortcutService.PrimaryModifier) { inlineEditor.Commit(); e.Handled = true; }
        else if (isSave) inlineEditor.Commit();
        return e.Handled || !isSave;
    }

    /// <summary>While a Pen path is open, Enter finishes it, Escape finishes it too, and Backspace takes back the last node.</summary>
    private bool HandlePenKeys(KeyEventArgs e)
    {
        if (!canvas.PenActive || e.KeyModifiers != KeyModifiers.None || !canvas.IsKeyboardFocusWithin) return false;
        if (e.Key is Key.Enter or Key.Escape) canvas.FinishPen(closed: false);
        else if (e.Key == Key.Back) canvas.PenBackspace();
        else return false;
        e.Handled = true;
        return true;
    }

    /// <summary>Escape clears a marquee selection, then leaves focused editing, then full screen. It cannot be reassigned.</summary>
    private bool HandleEscape(KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return false;
        if (canvas.PlacingFace != null) { canvas.CancelFacePlacement(); return true; }
        if (canvas.HasMarqueeSelection) canvas.ClearMarqueeSelection();
        if (focused) ExitFocus();
        else ExitFullScreen();
        e.Handled = true;
        return true;
    }
}
