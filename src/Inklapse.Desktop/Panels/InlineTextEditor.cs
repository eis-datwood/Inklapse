using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Inklapse.Desktop.Panels;

/// <summary>
/// An in-place text box laid over the stage while a text object is being edited. The canvas hides the object's own
/// rendering for the duration, so what you type looks like the final text.
/// </summary>
public sealed class InlineTextEditor : Canvas
{
    private static readonly IBrush FieldBackground = Brush.Parse("#F2FFFFFF");
    private static readonly IBrush Accent = Brush.Parse("#6258DC");

    private readonly DrawingCanvas canvas;
    private readonly TextBox editor;
    private Guid editingTextId = Guid.Empty;
    private CanvasObject? maskDraft; // set while typing for a Type Mask tool: the text becomes a selection, not an object

    public InlineTextEditor(DrawingCanvas canvas)
    {
        this.canvas = canvas;
        IsVisible = false;
        ClipToBounds = true;
        editor = CreateEditor();
        Children.Add(editor);

        editor.LostFocus += (_, _) => Commit();
        canvas.TextEditRequested += item => Begin(item, null);
        canvas.TypeMaskEditRequested += draft => Begin(draft, draft);
        canvas.ZoomChanged += Commit;
    }

    public bool IsEditing => IsVisible;

    /// <summary>True while the keyboard focus is inside the text box.</summary>
    public bool HasKeyboardFocus => editor.IsKeyboardFocusWithin;

    /// <summary>Writes the typed text back into the object and closes the editor.</summary>
    public void Commit()
    {
        if (!IsVisible) return;
        Close();
        if (maskDraft is { } draft)
        {
            maskDraft = null;
            canvas.CommitTypeMask(draft, editor.Text ?? "");
            canvas.Focus();
            return;
        }
        if (canvas.SelectedObject is { Kind: ObjectKinds.Text } current && current.Id == editingTextId)
            canvas.UpdateSelectedObject(current with { Text = editor.Text ?? "" });
        canvas.Focus();
    }

    /// <summary>Closes the editor and discards what was typed.</summary>
    public void Cancel()
    {
        maskDraft = null;
        Close();
        canvas.Focus();
    }

    private void Close()
    {
        IsVisible = false;
        canvas.HiddenTextId = Guid.Empty;
        canvas.InvalidateVisual();
    }

    private void Begin(CanvasObject item, CanvasObject? mask)
    {
        Commit();
        maskDraft = mask;
        var rect = canvas.ViewRectFor(item);
        editingTextId = item.Id;
        editor.Text = item.Text;
        editor.Width = Math.Max(60, rect.Width);
        editor.Height = Math.Max(35, rect.Height);
        editor.FontFamily = new FontFamily(item.FontFamily);
        editor.FontSize = item.FontSize * canvas.ViewScale;
        SetTextColor(Brush.Parse(item.Color));
        editor.Background = FieldBackground;
        editor.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
        editor.RenderTransform = new RotateTransform(item.Rotation);
        SetLeft(editor, rect.X + canvas.Margin.Left);
        SetTop(editor, rect.Y + canvas.Margin.Top);

        canvas.HiddenTextId = mask == null ? item.Id : Guid.Empty;
        canvas.InvalidateVisual();
        IsVisible = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsVisible) return;
            editor.Focus();
            editor.SelectAll();
        });
    }

    /// <summary>The theme paints focused text boxes black, so every state's colour is overridden with the object's own.</summary>
    private void SetTextColor(IBrush color)
    {
        editor.Foreground = color;
        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
            editor.Resources[key] = color;
    }

    private static TextBox CreateEditor()
    {
        var box = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(2), BorderBrush = Accent,
            Padding = new Thickness(0), MinHeight = 0, SelectionBrush = Brush.Parse("#806258DC")
        };
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
            box.Resources[key] = FieldBackground;
        foreach (var key in new[] { "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" })
            box.Resources[key] = Accent;
        return box;
    }
}
