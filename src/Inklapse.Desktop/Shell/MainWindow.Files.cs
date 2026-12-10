using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Inklapse.Desktop.Shell;

/// <summary>Opening, saving and closing projects, and importing or pasting images.</summary>
public sealed partial class MainWindow
{
    private const long MaxImageBytes = 32_000_000;

    private static readonly FilePickerFileType ProjectFileType = new("Inklapse project") { Patterns = new[] { "*.inklapse" } };
    private static readonly FilePickerFileType ImageFileType = new("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp" } };

    private readonly Button openButton = new() { Content = "Open" };
    private readonly Button saveButton = new() { Content = "Save", Background = Brush.Parse("#6258DC") };
    private readonly Button saveAsButton = new() { Content = "Save as" };
    private string? currentPath;
    private object savedState = null!;
    private double savedFps = DefaultFps;
    private bool fileBusy;
    private bool closeApproved;

    private void WireFileHandling()
    {
        savedState = canvas.DocumentState;
        openButton.Click += async (_, _) => await FileAction(OpenProject);
        saveButton.Click += async (_, _) => await FileAction(async () => { await SaveProject(false); });
        saveAsButton.Click += async (_, _) => await FileAction(async () => { await SaveProject(true); });
        // Drop image files from Explorer onto the canvas: each lands at the pointer as an editable image object.
        DragDrop.SetAllowDrop(canvas, true);
        DragDrop.AddDragOverHandler(canvas, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.TryGetFiles()?.Any(IsImageFile) == true ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        DragDrop.AddDropHandler(canvas, async (_, e) =>
        {
            var files = e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().Where(IsImageFile).ToList();
            if (files is not { Count: > 0 }) return;
            e.Handled = true;
            var at = canvas.DocumentPointAt(e.GetPosition(canvas));
            await FileAction(async () =>
            {
                for (var i = 0; i < files.Count; i++)
                    AddImage(new Point(at.X + 24 * i, at.Y + 24 * i), await ReadStorageFile(files[i]));
            });
        });
        Closing += async (_, e) => await ConfirmClose(e);
        if (!string.IsNullOrWhiteSpace(startupProjectPath))
            Opened += async (_, _) => await FileAction(() => OpenProjectPath(Path.GetFullPath(startupProjectPath)));
    }

    private static bool IsImageFile(IStorageItem item) =>
        item is IStorageFile && new[] { ".png", ".jpg", ".jpeg", ".webp", ".bmp" }.Contains(Path.GetExtension(item.Name), StringComparer.OrdinalIgnoreCase);

    private bool IsDirty() => canvas.HasActiveStroke || !ReferenceEquals(savedState, canvas.DocumentState) || CurrentFps != savedFps;

    /// <summary>Cancels the close, asks about unsaved changes, and closes for real only if the user agrees.</summary>
    private async Task ConfirmClose(WindowClosingEventArgs e)
    {
        if (closeApproved) return;
        e.Cancel = true;
        if (fileBusy) return;
        var canClose = false;
        await FileAction(async () => { canClose = await ConfirmDiscard(); });
        if (canClose) { closeApproved = true; Close(); }
    }

    /// <summary>Runs a file operation with playback stopped and the UI disabled, reporting any failure in a dialog.</summary>
    private async Task FileAction(Func<Task> action)
    {
        if (fileBusy) return;
        fileBusy = true;
        StopPlayback();
        inspector.CommitPendingEdits();
        canvas.CompleteStroke();
        if (Content is Control content) content.IsEnabled = false;
        try { await action(); }
        catch (Exception ex) { await EditorDialog.Show(this, "File operation failed", ex.Message, "OK"); }
        finally
        {
            fileBusy = false;
            if (Content is Control current) current.IsEnabled = true;
            UpdateStatus();
        }
    }

    private async Task<bool> ConfirmDiscard()
    {
        if (!IsDirty()) return true;
        var choice = await EditorDialog.Show(this, "Save your changes?", "Save this animation before continuing.", "Cancel", "Discard", "Save");
        return choice == "Discard" || (choice == "Save" && await SaveProject(false));
    }

    private async Task<bool> SaveProject(bool choosePath)
    {
        StopPlayback();
        inspector.CommitPendingEdits();
        canvas.CompleteStroke();
        try
        {
            var path = choosePath || currentPath == null ? await AskSavePath() : currentPath;
            if (path == null) return false;
            await ProjectStorage.SaveAsync(path, canvas.ExportProject(CurrentFps));
            MarkDocumentSaved(path, CurrentFps);
            return true;
        }
        catch (Exception ex)
        {
            await EditorDialog.Show(this, "Could not save project", ex.Message, "OK");
            return false;
        }
    }

    /// <summary>Shows the save dialog. Returns null when cancelled.</summary>
    private async Task<string?> AskSavePath()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Inklapse project", SuggestedFileName = currentPath == null ? "Untitled.inklapse" : Path.GetFileName(currentPath),
            DefaultExtension = "inklapse", FileTypeChoices = new[] { ProjectFileType }, ShowOverwritePrompt = true
        });
        if (file == null) return null;
        using (file) return file.TryGetLocalPath() ?? throw new InvalidOperationException("Please choose a local file.");
    }

    private async Task NewProject()
    {
        if (!await ConfirmDiscard()) return;
        canvas.LoadProject(new ProjectFile(1, 1280, 720, DefaultFps, new[] { Array.Empty<InkPoint[]>() }));
        backgroundMode.IsChecked = false;
        fps.Value = DefaultFps;
        MarkDocumentSaved(null, DefaultFps);
    }

    private async Task OpenProject()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Inklapse project", AllowMultiple = false, FileTypeFilter = new[] { ProjectFileType }
        });
        if (files.Count == 0) return;
        using var file = files[0];
        await OpenProjectPath(file.TryGetLocalPath() ?? throw new InvalidOperationException("Please choose a local file."));
    }

    private async Task OpenProjectPath(string path)
    {
        try
        {
            await ProjectStorage.LoadAsync(path); // Fail early, before asking about unsaved changes.
            if (!await ConfirmDiscard()) return;
            var project = await ProjectStorage.LoadAsync(path);
            canvas.LoadProject(project);
            backgroundMode.IsChecked = false;
            fps.Value = (decimal)project.Fps;
            MarkDocumentSaved(path, project.Fps);
        }
        catch (Exception ex) { await EditorDialog.Show(this, "Could not open project", ex.Message, "OK"); }
    }

    /// <summary>Records that the canvas now matches what is on disk (or is a fresh document when <paramref name="path"/> is null).</summary>
    private void MarkDocumentSaved(string? path, double framesPerSecond)
    {
        currentPath = path;
        if (path != null) SettingsService.Update(settings => settings with { RecentFiles = RecentFiles.Add(settings.RecentFiles, path) });
        savedState = canvas.DocumentState;
        savedFps = framesPerSecond;
        UpdateStatus();
    }

    private async Task ImportImageAt(Point position)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import image as editable object", AllowMultiple = false, FileTypeFilter = new[] { ImageFileType }
            });
            if (files.Count == 0) return;
            using var file = files[0];
            AddImage(position, await ReadStorageFile(file));
        }
        catch (Exception ex) { await EditorDialog.Show(this, "Could not import image", ex.Message, "OK"); }
    }

    private RegionCopy? copiedRegion;

    /// <summary>Copies (or cuts) the Marquee region. The picture goes on the system clipboard too, so other apps can paste it.</summary>
    private async Task CopyRegion(bool cut)
    {
        // A selection (the Marquee) copies its region; otherwise selected strokes and objects are copied.
        var fromItems = !canvas.CanCopyRegion && canvas.HasItemSelection;
        var copy = fromItems ? canvas.CopySelectedItems() : canvas.CopyRegion();
        if (copy == null)
        {
            if (cut && !fromItems) canvas.CutRegionContents();
            return;
        }
        copiedRegion = copy;
        if (fromItems && canvas.LastCopiedItems is { } items) ItemsClipboardStorage.Save(items);
        else ItemsClipboardStorage.Clear();
        try
        {
            if (Clipboard is { } clipboard)
            {
                using var memory = new MemoryStream(copy.Png);
                using var bitmap = new Avalonia.Media.Imaging.Bitmap(memory);
                await clipboard.SetBitmapAsync(bitmap);
            }
        }
        catch (Exception) { /* the in-app copy still works */ }
        if (!cut) return;
        if (fromItems) canvas.DeleteSelectedItems();
        else canvas.CutRegionContents();
    }

    /// <summary>Pastes the last Marquee copy, or a bitmap or the first image file from the clipboard at the last pointer position.</summary>
    private async Task PasteImage()
    {
        try
        {
            if (Clipboard is not { } clipboard) return;
            using var bitmap = await clipboard.TryGetBitmapAsync();
            // Copied strokes, text and objects come back as themselves while the clipboard still holds their picture.
            if (bitmap != null && ItemsClipboardStorage.Load() is { } copiedItems &&
                bitmap.PixelSize.Width == copiedItems.PreviewWidth && bitmap.PixelSize.Height == copiedItems.PreviewHeight && canvas.PasteItems(copiedItems))
                return;
            // The system clipboard can lose transparency, so a copy made here is pasted from our own PNG while the clipboard still holds it.
            if (bitmap != null && copiedRegion is { } copied && bitmap.PixelSize.Width == copied.Width && bitmap.PixelSize.Height == copied.Height)
            {
                canvas.PasteRegion(copied);
                SelectTool(DrawingTool.Select);
                return;
            }
            if (bitmap != null)
            {
                using var memory = new MemoryStream();
                bitmap.Save(memory, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                AddImage(canvas.LastDocumentPoint, memory.ToArray());
                return;
            }
            if ((await clipboard.TryGetFilesAsync())?.FirstOrDefault() is IStorageFile file)
            {
                AddImage(canvas.LastDocumentPoint, await ReadStorageFile(file));
                return;
            }
            await EditorDialog.Show(this, "No image to paste", "Copy an image or image file, then paste it into the stage.", "OK");
        }
        catch (Exception ex) { await EditorDialog.Show(this, "Could not paste image", ex.Message, "OK"); }
    }

    private void AddImage(Point position, byte[] bytes)
    {
        var image = ImageAsset.Normalize(bytes);
        canvas.AddImageAt(position, image.Png, image.Width, image.Height);
        SelectTool(DrawingTool.Select);
    }

    private static async Task<byte[]> ReadStorageFile(IStorageFile file)
    {
        await using var stream = await file.OpenReadAsync();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer)) > 0)
        {
            if (memory.Length + read > MaxImageBytes) throw new InvalidDataException("Image must be smaller than 32 MB.");
            await memory.WriteAsync(buffer.AsMemory(0, read));
        }
        return memory.ToArray();
    }
}
