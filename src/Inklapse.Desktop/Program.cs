using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Platform;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Dock.Avalonia.Controls;
using Dock.Avalonia.Themes.Fluent;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using IDockable = Dock.Model.Core.IDockable;
using IDockWindow = Dock.Model.Core.IDockWindow;

namespace Inklapse.Desktop;

internal static class Program
{
    internal static string? StartupProjectPath { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        StartupProjectPath = args.FirstOrDefault();
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
        Styles.Add(new DockFluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml"))
        {
            Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml")
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(Program.StartupProjectPath);
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed class ToolboxDockFactory(Func<PixelPoint> getMainWindowPosition) : Factory
{
    public override IDockWindow? CreateWindowFrom(IDockable dockable)
    {
        var window = base.CreateWindowFrom(dockable);
        if (window is null || dockable.Id is not ("InklapseTools" or "ToolsDock")) return window;

        var origin = getMainWindowPosition();
        window.Title = "Inklapse Tools";
        window.X = origin.X + 90;
        window.Y = origin.Y + 110;
        window.Width = 110;
        window.Height = 620;
        window.ShowInTaskbar = true;
        return window;
    }
}

public sealed class MainWindow : Window
{
    public MainWindow(string? startupProjectPath = null)
    {
        const int defaultFps = 3;
#if DEBUG
        const string buildLabel = " [Development build]";
#else
        const string buildLabel = "";
#endif
        var appIconUri = new Uri("avares://Inklapse.Desktop/Assets/AppIcon.png");
        Icon = new WindowIcon(AssetLoader.Open(appIconUri));
        Title = "Inklapse";
        Width = 1320;
        Height = 860;
        MinWidth = 900;
        MinHeight = 640;
        Background = Brush.Parse("#15171D");
        FontFamily = new FontFamily("Inter, Segoe UI, sans-serif");
        FontSize = 13;
        Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.PaddingProperty, new Thickness(14, 12)),
                new Setter(ListBoxItem.MarginProperty, new Thickness(3)),
                new Setter(ListBoxItem.CornerRadiusProperty, new CornerRadius(6))
            }
        });
        var canvas = new DrawingCanvas();
        var toolGrid = new UniformGrid { Columns = 1, Rows = Enum.GetValues<DrawingTool>().Length,
            Margin = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Center };
        var toolButtons = new Dictionary<DrawingTool, Button>();
        CheckBox? backgroundModeControl = null;
        void SelectTool(DrawingTool selected)
        {
            canvas.Tool = selected;
            foreach (var (tool, button) in toolButtons)
                button.Background = Brush.Parse(tool == selected ? "#6258DC" : "#303544");
        }
        foreach (var tool in Enum.GetValues<DrawingTool>())
        {
            var shortcut = tool switch
            {
                DrawingTool.Select => "V", DrawingTool.Marquee => "M", DrawingTool.Pencil => "B",
                DrawingTool.Eraser => "E", DrawingTool.Gradient => "G", DrawingTool.Text => "T", _ => null
            };
            var button = new Button
            {
                Content = new ToolGlyph { Tool = tool, Width = 24, Height = 24 },
                Height = 36, Width = 38, Margin = new Thickness(2), Padding = new Thickness(3),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            var toolName = tool switch { DrawingTool.Select => "Move Tool", DrawingTool.Marquee => "Marquee Tool", DrawingTool.Pencil => "Brush Tool", _ => tool + " Tool" };
            ToolTip.SetTip(button, $"{toolName}{(shortcut == null ? "" : $" ({shortcut})")}" +
                (tool == DrawingTool.Marquee ? " · drag a rectangle; Delete removes enclosed items" : ""));
            button.Click += (_, _) => { SelectTool(tool); Activate(); canvas.Focus(); };
            toolButtons.Add(tool, button);
            toolGrid.Children.Add(button);
        }
        SelectTool(DrawingTool.Pencil);
        var brushSize = new NumericUpDown { Minimum = 0.5m, Maximum = 100, Increment = 0.5m, Value = 3, FormatString = "0.#" };
        var opacity = new NumericUpDown { Minimum = 1, Maximum = 100, Increment = 5, Value = 100, FormatString = "0" };
        var hardness = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 5, Value = 100, FormatString = "0" };
        var palette = new[] { "#161923", "#E6526B", "#F4A340", "#F6D85D", "#48B89C", "#538AED", "#A67AF5", "#FFFFFF", "#8B5A3C", "#F3A6C8" };
        var colorSwatches = new UniformGrid { Columns = 4, Rows = 3, Margin = new Thickness(4) };
        var savedColors = SavedColors.Load();
        var savedColorSwatches = new WrapPanel { Margin = new Thickness(4) };
        var activeColor = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(5), Background = Brush.Parse(palette[0]) };
        var foregroundSquare = new Button { Width = 30, Height = 30, Padding = new Thickness(0), BorderThickness = new Thickness(2), BorderBrush = Brushes.White, Background = Brush.Parse(palette[0]) };
        var backgroundSquare = new Button { Width = 30, Height = 30, Padding = new Thickness(0), BorderThickness = new Thickness(2), BorderBrush = Brush.Parse("#A8AFBF"), Background = Brushes.White };
        var toolboxColors = new Canvas { Width = 52, Height = 54, HorizontalAlignment = HorizontalAlignment.Center };
        Canvas.SetLeft(backgroundSquare, 19);
        Canvas.SetTop(backgroundSquare, 19);
        Canvas.SetLeft(foregroundSquare, 3);
        Canvas.SetTop(foregroundSquare, 3);
        toolboxColors.Children.Add(backgroundSquare);
        toolboxColors.Children.Add(foregroundSquare);
        ToolTip.SetTip(foregroundSquare, "Foreground colors and saved palette");
        ToolTip.SetTip(backgroundSquare, "Background color · click to choose");
        var pickColor = new Button { Content = "Drawing color…", Background = Brush.Parse("#5148B7"), FontWeight = FontWeight.SemiBold };
        var saveColor = new Button { Content = "Save color" };
        ToolTip.SetTip(saveColor, "Keep this color across app upgrades");
        var focusColorSwatch = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(5), Background = Brush.Parse(palette[0]) };
        var focusColorButton = new Button
        {
            Height = 64, HorizontalAlignment = HorizontalAlignment.Stretch, Background = Brush.Parse("#5148B7"),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center,
                Children = { focusColorSwatch, new TextBlock { Text = "Drawing color…", FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } } }
        };
        var selectedColor = palette[0];
        var backgroundColor = "#FFFFFF";
        void UpdateBrush() => canvas.CurrentStyle = new InkStyle(selectedColor, (double)(brushSize.Value ?? 3), (double)(opacity.Value ?? 100) / 100, (double)(hardness.Value ?? 100) / 100);
        void SetColor(string color)
        {
            selectedColor = color;
            activeColor.Background = Brush.Parse(color);
            foregroundSquare.Background = Brush.Parse(color);
            focusColorSwatch.Background = Brush.Parse(color);
            UpdateBrush();
        }
        void SetBackgroundColor(string color)
        {
            backgroundColor = color;
            backgroundSquare.Background = Brush.Parse(color);
            canvas.GradientEndColor = color;
        }
        bool UseToolShortcut(Key key)
        {
            var tool = key switch
            {
                Key.V => DrawingTool.Select, Key.M => DrawingTool.Marquee, Key.B => DrawingTool.Pencil,
                Key.E => DrawingTool.Eraser, Key.G => DrawingTool.Gradient, Key.T => DrawingTool.Text,
                _ => (DrawingTool?)null
            };
            if (tool is { } selected) { SelectTool(selected); canvas.Focus(); return true; }
            if (key == Key.D) { SetColor("#161923"); SetBackgroundColor("#FFFFFF"); return true; }
            if (key == Key.X) { var previous = selectedColor; SetColor(backgroundColor); SetBackgroundColor(previous); return true; }
            return false;
        }
        foreach (var color in palette)
        {
            var swatch = new Button
            {
                Width = 31, Height = 31, Margin = new Thickness(2), Padding = new Thickness(0),
                Background = Brush.Parse(color), BorderThickness = new Thickness(1),
                BorderBrush = Brush.Parse("#A8AFBF")
            };
            ToolTip.SetTip(swatch, color);
            swatch.Click += (_, _) => SetColor(color);
            colorSwatches.Children.Add(swatch);
        }
        void RefreshSavedColors()
        {
            savedColorSwatches.Children.Clear();
            foreach (var color in savedColors)
            {
                var swatch = new Button { Width = 31, Height = 31, Margin = new Thickness(2), Padding = new Thickness(0), Background = Brush.Parse(color), BorderThickness = new Thickness(1), BorderBrush = Brush.Parse("#A8AFBF") };
                ToolTip.SetTip(swatch, color);
                swatch.Click += (_, _) => SetColor(color);
                var remove = new Button { Content = "×", Width = 24, Height = 31, Margin = new Thickness(0, 2, 5, 2), Padding = new Thickness(0) };
                ToolTip.SetTip(remove, $"Remove {color} from saved colors");
                remove.Click += (_, _) =>
                {
                    savedColors.Remove(color);
                    try { SavedColors.Save(savedColors); }
                    catch (IOException) { savedColors.Add(color); saveColor.Content = "Save failed"; return; }
                    catch (UnauthorizedAccessException) { savedColors.Add(color); saveColor.Content = "Save failed"; return; }
                    RefreshSavedColors();
                };
                savedColorSwatches.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, remove } });
            }
        }
        RefreshSavedColors();
        saveColor.Click += (_, _) =>
        {
            if (savedColors.Contains(selectedColor, StringComparer.OrdinalIgnoreCase)) return;
            if (savedColors.Count == 32) savedColors.RemoveAt(0);
            savedColors.Add(selectedColor);
            try { SavedColors.Save(savedColors); }
            catch (IOException) { savedColors.Remove(selectedColor); saveColor.Content = "Save failed"; return; }
            catch (UnauthorizedAccessException) { savedColors.Remove(selectedColor); saveColor.Content = "Save failed"; return; }
            saveColor.Content = "Save color";
            RefreshSavedColors();
        };
        async Task ChooseDrawingColor()
        {
            var chosen = await ColorPickerDialog.Show(this, Color.Parse(selectedColor));
            if (chosen is { } color)
                SetColor($"#{color.R:X2}{color.G:X2}{color.B:X2}");
        }
        async Task ChooseBackgroundColor()
        {
            var chosen = await ColorPickerDialog.Show(this, Color.Parse(backgroundColor));
            if (chosen is { } color) SetBackgroundColor($"#{color.R:X2}{color.G:X2}{color.B:X2}");
        }
        pickColor.Click += async (_, _) => await ChooseDrawingColor();
        focusColorButton.Click += async (_, _) => await ChooseDrawingColor();
        brushSize.ValueChanged += (_, _) => UpdateBrush();
        opacity.ValueChanged += (_, _) => UpdateBrush();
        hardness.ValueChanged += (_, _) => UpdateBrush();
        var undo = new Button { Content = "Undo", IsEnabled = false };
        var redo = new Button { Content = "Redo", IsEnabled = false };
        var clear = new Button { Content = "Clear", IsEnabled = false };
        var status = new TextBlock { Margin = new Thickness(20, 10), FontSize = 11, Foreground = Brush.Parse("#9098AB") };
        var historyList = new ListBox();
        var updatingHistory = false;
        var timelineView = new TimelineView();
        var addFrame = new Button { Content = "+ Frame" };
        var focusPreviousFrame = new Button { Content = "?  Previous", Height = 72, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 19 };
        var focusNextFrame = new Button { Content = "Next  ?", Height = 72, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 19 };
        var focusFrameCounter = new TextBlock { Text = "FRAME 1 / 1", FontSize = 16, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, Foreground = Brush.Parse("#E4E0FF") };
        var duplicateFrame = new Button { Content = "Duplicate" };
        var deleteFrame = new Button { Content = "Delete frame" };
        var deleteClip = new Button { Content = "Delete block", IsEnabled = false };
        var play = new Button { Content = "Play", Background = Brush.Parse("#6258DC"), MinWidth = 72 };
        var fps = new NumericUpDown { Minimum = 1, Maximum = 60, Value = defaultFps, Increment = 1, Width = 120, FormatString = "0.##" };
        var hold = new NumericUpDown { Minimum = 1, Maximum = 1001000, Value = 1, Increment = 1, Width = 92, FormatString = "0" };
        var updatingHold = false;
        var clock = new System.Diagnostics.Stopwatch();
        var timer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        string? currentPath = null;
        object savedState = canvas.DocumentState;
        double savedFps = defaultFps;
        bool fileBusy = false, closeApproved = false;
        Action commitObjectInputs = () => { };
        bool IsDirty() => canvas.HasActiveStroke || !ReferenceEquals(savedState, canvas.DocumentState) ||
            (double)(fps.Value ?? defaultFps) != savedFps;
        var documentName = new TextBlock { MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13, Foreground = Brush.Parse("#A8AFBF"), VerticalAlignment = VerticalAlignment.Center };
        var open = new Button { Content = "Open" };
        var save = new Button { Content = "Save", Background = Brush.Parse("#6258DC") };
        var saveAs = new Button { Content = "Save as" };
        var fileType = new FilePickerFileType("Inklapse project") { Patterns = new[] { "*.inklapse" } };
        async Task<bool> SaveProject(bool choosePath)
        {
            StopPlayback();
            commitObjectInputs();
            canvas.CompleteStroke();
            try
            {
                var path = currentPath;
                if (choosePath || path == null)
                {
                    var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                    {
                        Title = "Save Inklapse project", SuggestedFileName = currentPath == null ? "Untitled.inklapse" : System.IO.Path.GetFileName(currentPath),
                        DefaultExtension = "inklapse", FileTypeChoices = new[] { fileType }, ShowOverwritePrompt = true
                    });
                    if (file == null) return false;
                    using (file) path = file.TryGetLocalPath();
                    if (path == null) throw new InvalidOperationException("Please choose a local file.");
                }
                await ProjectStorage.SaveAsync(path, canvas.ExportProject((double)(fps.Value ?? defaultFps)));
                currentPath = path;
                savedState = canvas.DocumentState;
                savedFps = (double)(fps.Value ?? defaultFps);
                UpdateStatus();
                return true;
            }
            catch (Exception ex)
            {
                await EditorDialog.Show(this, "Could not save project", ex.Message, "OK");
                return false;
            }
        }
        async Task<bool> ConfirmDiscard()
        {
            if (!IsDirty()) return true;
            var choice = await EditorDialog.Show(this, "Save your changes?", "Save this animation before continuing.", "Cancel", "Discard", "Save");
            return choice == "Discard" || (choice == "Save" && await SaveProject(false));
        }
        async Task FileAction(Func<Task> action)
        {
            if (fileBusy) return;
            fileBusy = true;
            StopPlayback();
            commitObjectInputs();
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
        async Task NewProject()
        {
            if (!await ConfirmDiscard()) return;
            canvas.LoadProject(new ProjectFile(1, 1280, 720, defaultFps, new[] { Array.Empty<InkPoint[]>() }));
            if (backgroundModeControl != null) backgroundModeControl.IsChecked = false;
            fps.Value = defaultFps;
            currentPath = null;
            savedState = canvas.DocumentState;
            savedFps = defaultFps;
            UpdateStatus();
        }
        async Task OpenProjectPath(string path)
        {
            try
            {
                var project = await ProjectStorage.LoadAsync(path);
                if (!await ConfirmDiscard()) return;
                project = await ProjectStorage.LoadAsync(path);
                canvas.LoadProject(project);
                if (backgroundModeControl != null) backgroundModeControl.IsChecked = false;
                fps.Value = (decimal)project.Fps;
                currentPath = path;
                savedState = canvas.DocumentState;
                savedFps = project.Fps;
                UpdateStatus();
            }
            catch (Exception ex) { await EditorDialog.Show(this, "Could not open project", ex.Message, "OK"); }
        }
        async Task OpenProject()
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open Inklapse project", AllowMultiple = false, FileTypeFilter = new[] { fileType }
            });
            if (files.Count == 0) return;
            using var file = files[0];
            var path = file.TryGetLocalPath() ?? throw new InvalidOperationException("Please choose a local file.");
            await OpenProjectPath(path);
        }
        if (!string.IsNullOrWhiteSpace(startupProjectPath))
            Opened += async (_, _) => await FileAction(() => OpenProjectPath(Path.GetFullPath(startupProjectPath)));
        async Task ImportImageAt(Point position)
        {
            try
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Import image as editable object", AllowMultiple = false,
                    FileTypeFilter = new[] { new FilePickerFileType("Images") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp" } } }
                });
                if (files.Count == 0) return;
                using var file = files[0];
                await using var stream = await file.OpenReadAsync();
                var image = ImageAsset.Normalize(await ReadImageBytes(stream));
                canvas.AddImageAt(position, image.Png, image.Width, image.Height);
                SelectTool(DrawingTool.Select);
            }
            catch (Exception ex) { await EditorDialog.Show(this, "Could not import image", ex.Message, "OK"); }
        }
        async Task PasteImage()
        {
            try
            {
                var clipboard = Clipboard;
                if (clipboard == null) return;
                using var bitmap = await clipboard.TryGetBitmapAsync();
                if (bitmap != null)
                {
                    using var memory = new MemoryStream();
                    bitmap.Save(memory, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                    var image = ImageAsset.Normalize(memory.ToArray());
                    canvas.AddImageAt(canvas.LastDocumentPoint, image.Png, image.Width, image.Height);
                    SelectTool(DrawingTool.Select);
                    return;
                }
                var files = await clipboard.TryGetFilesAsync();
                if (files?.FirstOrDefault() is IStorageFile file)
                {
                    await using var stream = await file.OpenReadAsync();
                    var image = ImageAsset.Normalize(await ReadImageBytes(stream));
                    canvas.AddImageAt(canvas.LastDocumentPoint, image.Png, image.Width, image.Height);
                    SelectTool(DrawingTool.Select);
                    return;
                }
                await EditorDialog.Show(this, "No image to paste", "Copy an image or image file, then paste it into the stage.", "OK");
            }
            catch (Exception ex) { await EditorDialog.Show(this, "Could not paste image", ex.Message, "OK"); }
        }
        static async Task<byte[]> ReadImageBytes(Stream stream)
        {
            using var memory = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer)) > 0)
            {
                if (memory.Length + read > 32_000_000) throw new InvalidDataException("Image must be smaller than 32 MB.");
                await memory.WriteAsync(buffer.AsMemory(0, read));
            }
            return memory.ToArray();
        }
        canvas.ImagePlacementRequested += async point => await ImportImageAt(point);
        open.Click += async (_, _) => await FileAction(OpenProject);
        save.Click += async (_, _) => await FileAction(async () => { await SaveProject(false); });
        saveAs.Click += async (_, _) => await FileAction(async () => { await SaveProject(true); });
        Closing += async (_, e) =>
        {
            if (closeApproved) return;
            e.Cancel = true;
            if (fileBusy) return;
            var canClose = false;
            await FileAction(async () => { canClose = await ConfirmDiscard(); });
            if (canClose) { closeApproved = true; Close(); }
        };
        fps.ValueChanged += (_, _) => { if (canvas.IsPlaying) StopPlayback(); UpdateStatus(); };
        var onion = new CheckBox { Content = "Onion skin", IsChecked = true };


        var playbackStart = 0;
        void StopPlayback()
        {
            timer.Stop();
            clock.Stop();
            canvas.IsPlaying = false;
            canvas.PlaybackFrameIndex = canvas.SelectedFrame;
            timelineView.SetPlayheadTick(null);
            play.Content = "Play";
            canvas.InvalidateVisual();
            UpdateStatus();
        }
        hold.ValueChanged += (_, _) =>
        {
            if (!updatingHold && hold.Value is { } value)
            {
                if (canvas.IsPlaying) StopPlayback();
                canvas.SetSelectedFrameDuration((int)value);
            }
        };
        void TogglePlayback()
        {
            if (canvas.IsPlaying) { StopPlayback(); return; }
            canvas.CompleteStroke();
            playbackStart = canvas.SelectedExposureStart;
            canvas.PlaybackTick = playbackStart;
            canvas.IsPlaying = true;
            timelineView.SetPlayheadTick(playbackStart);
            play.Content = "Stop";
            clock.Restart();
            timer.Start();
            canvas.InvalidateVisual();
            UpdateStatus();
        }
        timer.Tick += (_, _) =>
        {
            var clips = canvas.Exposures;
            var tick = PlaybackTiming.TickAt(clock.Elapsed.TotalSeconds, (double)(fps.Value ?? defaultFps), playbackStart, clips);
            if (tick != canvas.PlaybackTick)
            {
                canvas.PlaybackTick = tick;
                canvas.PlaybackFrameIndex = PlaybackTiming.ClipAt(tick, clips);
                canvas.InvalidateVisual();
                timelineView.SetPlayheadTick(tick);
            }
        };
        Closed += (_, _) => timer.Stop();
        play.Click += (_, _) => TogglePlayback();
        addFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); };
        focusPreviousFrame.Click += (_, _) => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame - 1); canvas.Focus(); };
        focusNextFrame.Click += (_, _) => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame + 1); canvas.Focus(); };
        duplicateFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(true); };
        deleteFrame.Click += (_, _) => { StopPlayback(); canvas.DeleteFrame(); };
        deleteClip.Click += (_, _) => { StopPlayback(); canvas.DeleteSelectedExposure(); };
        onion.IsCheckedChanged += (_, _) => { canvas.OnionSkin = onion.IsChecked == true; canvas.InvalidateVisual(); };
        var historyPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(12, 0, 12, 0), Background = Brush.Parse("#1D2028")
        };
        historyPanel.Children.Add(new TextBlock { Text = "EDIT HISTORY", FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(8) });
        Grid.SetRow(historyList, 1);
        historyPanel.Children.Add(historyList);
        var historyHint = new TextBlock
        {
            Text = "Select an edit to restore it. A new edit replaces redo history.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Margin = new Thickness(8)
        };
        Grid.SetRow(historyHint, 2);
        historyPanel.Children.Add(historyHint);
        historyList.SelectionChanged += (_, _) =>
        {
            if (!updatingHistory && historyList.SelectedIndex >= 0)
            {
                var position = historyList.SelectedIndex;
                StopPlayback();
                canvas.GoToHistory(position);
            }
        };
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var shortcutName = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";
        Action toggleFocus = () => { };
        Action exitFocus = () => { };
        TextBox? inlineTextEditor = null;
        Action? commitInlineText = null;
        Action? cancelInlineText = null;
        ToolTip.SetTip(undo, $"{shortcutName}+Z");
        ToolTip.SetTip(redo, $"{shortcutName}+Shift+Z / {shortcutName}+Y");
        AddHandler(KeyDownEvent, async (_, e) =>
        {
            if (fileBusy) return;
            if (inlineTextEditor?.IsVisible == true && inlineTextEditor.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.Escape) { cancelInlineText?.Invoke(); e.Handled = true; }
                else if (e.Key == Key.Enter && e.KeyModifiers == primary) { commitInlineText?.Invoke(); e.Handled = true; }
                else if (e.Key == Key.S && e.KeyModifiers == primary) commitInlineText?.Invoke();
                if (e.Handled || e.Key != Key.S || e.KeyModifiers != primary) return;
            }
            if (e.Key == Key.F11 && e.KeyModifiers == KeyModifiers.None)
            {
                toggleFocus();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
            {
                if (canvas.HasMarqueeSelection) canvas.ClearMarqueeSelection();
                exitFocus();
                e.Handled = true;
                return;
            }
            if (e.KeyModifiers == KeyModifiers.None && e.Source is not (TextBox or NumericUpDown) && UseToolShortcut(e.Key))
            {
                e.Handled = true;
                return;
            }
            if (e.KeyModifiers == primary && e.Key == Key.D && canvas.HasMarqueeSelection)
            {
                canvas.ClearMarqueeSelection();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None && canvas.IsKeyboardFocusWithin && canvas.HasMarqueeSelection)
            {
                canvas.DeleteMarqueeContents();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None && timelineView.IsKeyboardFocusWithin && canvas.CanDeleteSelectedExposure)
            {
                StopPlayback();
                canvas.DeleteSelectedExposure();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None && canvas.IsKeyboardFocusWithin && canvas.SelectedObject != null)
            {
                canvas.DeleteSelectedObject();
                e.Handled = true;
                return;
            }
            if (e.KeyModifiers == primary && e.Key == Key.V && canvas.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                await PasteImage();
                return;
            }
            if (e.KeyModifiers == primary && e.Key == Key.N)
            {
                e.Handled = true;
                await FileAction(NewProject);
                return;
            }
            if ((e.KeyModifiers == primary || e.KeyModifiers == (primary | KeyModifiers.Shift)) && e.Key == Key.S)
            {
                e.Handled = true;
                await FileAction(async () => { await SaveProject(e.KeyModifiers.HasFlag(KeyModifiers.Shift)); });
                return;
            }
            if (e.KeyModifiers == primary && e.Key == Key.O)
            {
                e.Handled = true;
                await FileAction(OpenProject);
                return;
            }
            if (e.KeyModifiers == primary && e.Key == Key.Z)
            {
                StopPlayback(); canvas.Undo();
                e.Handled = true;
            }
            else if ((e.KeyModifiers == (primary | KeyModifiers.Shift) && e.Key == Key.Z) ||
                     (e.KeyModifiers == primary && e.Key == Key.Y))
            {
                StopPlayback(); canvas.Redo();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        void UpdateStatus()
        {
            documentName.Text = (currentPath == null ? "Untitled animation" : System.IO.Path.GetFileName(currentPath)) + (IsDirty() ? "  •" : "");
            Title = documentName.Text + " — Inklapse" + buildLabel;
            updatingHistory = true;
            historyList.ItemsSource = canvas.HistoryLabels;
            historyList.SelectedIndex = canvas.HistoryPosition;
            timelineView.Update(canvas, (double)(fps.Value ?? defaultFps));
            updatingHold = true;
            hold.Value = canvas.SelectedFrameDuration;
            updatingHold = false;
            hold.IsEnabled = !canvas.EditBackground && !canvas.IsPlaying;
            updatingHistory = false;
            deleteFrame.IsEnabled = canvas.FrameCount > 1 && !canvas.IsPlaying;
            deleteClip.IsEnabled = canvas.CanDeleteSelectedExposure && !canvas.IsPlaying;
            addFrame.IsEnabled = duplicateFrame.IsEnabled = historyList.IsEnabled = !canvas.IsPlaying;
            focusPreviousFrame.IsEnabled = canvas.SelectedFrame > 0 && !canvas.IsPlaying;
            focusNextFrame.IsEnabled = canvas.SelectedFrame + 1 < canvas.FrameCount && !canvas.IsPlaying;
            focusFrameCounter.Text = $"FRAME {canvas.SelectedFrame + 1} / {canvas.FrameCount}";
            undo.IsEnabled = canvas.CanUndo && !canvas.IsPlaying;
            redo.IsEnabled = canvas.CanRedo && !canvas.IsPlaying;
            clear.IsEnabled = canvas.HasDrawing && !canvas.IsPlaying;
            status.Text = $"1280 × 720 • {(canvas.EditBackground ? "Editing background" : $"Frame {canvas.SelectedFrame + 1}/{canvas.FrameCount}")} • {canvas.ExposureCount} clips • {canvas.StrokeCount} strokes • {(IsDirty() ? "Modified" : currentPath == null ? "New project" : "Saved")}";
        }
        canvas.DrawingChanged += UpdateStatus;
        undo.Click += (_, _) => canvas.Undo();
        redo.Click += (_, _) => canvas.Redo();
        clear.Click += (_, _) => canvas.ClearDrawing();
        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(20),
            Children =
            {
                new Image { Source = new Avalonia.Media.Imaging.Bitmap(AssetLoader.Open(appIconUri)), Width = 30, Height = 30 },
                new TextBlock { Text = "inklapse", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#B7AFFA"), VerticalAlignment = VerticalAlignment.Center },
                documentName, open, save, saveAs,
                undo, redo, clear
            }
        };
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,6,360,Auto") };
        layout.RowDefinitions[1].MinHeight = 180;
        layout.RowDefinitions[3].MinHeight = 150;
        layout.Children.Add(toolbar);
        canvas.Margin = new Thickness(30);
        var workspace = new Grid { ColumnDefinitions = new ColumnDefinitions("0,0,0,0,*,6,220") };
        workspace.ColumnDefinitions[4].MinWidth = 300;
        workspace.ColumnDefinitions[6].MinWidth = 130;
        var toolsPanel = new StackPanel { Margin = new Thickness(3, 0), Spacing = 7, Background = Brush.Parse("#24272F") };
        var focusAddFrame = new Button { Content = "+", Width = 38, Height = 36, Margin = new Thickness(2), Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Center, FontSize = 23, FontWeight = FontWeight.SemiBold };
        ToolTip.SetTip(focusAddFrame, "New blank frame");
        focusAddFrame.Bind(IsEnabledProperty, addFrame.GetObservable(IsEnabledProperty));
        focusAddFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); canvas.Focus(); };
        ToolTip.SetTip(focusPreviousFrame, "Previous frame");
        ToolTip.SetTip(focusNextFrame, "Next frame");
        var focusButton = new Button { Content = "⛶", Width = 38, Height = 36, Margin = new Thickness(2), Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Center, FontSize = 22 };
        ToolTip.SetTip(focusButton, "Toggle focused full-screen editing (F11)");
        toolsPanel.Children.Add(toolGrid);
        toolsPanel.Children.Add(new Border { Height = 1, Margin = new Thickness(8, 2), Background = Brush.Parse("#505768") });
        toolsPanel.Children.Add(toolboxColors);
        var resetColors = new Button { Content = "⇄", Width = 38, Height = 24, Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center, FontSize = 16, Foreground = Brush.Parse("#B9C1D0") };
        ToolTip.SetTip(resetColors, "D resets colors; X swaps foreground and background");
        resetColors.Click += (_, _) => { var previous = selectedColor; SetColor(backgroundColor); SetBackgroundColor(previous); };
        toolsPanel.Children.Add(resetColors);
        toolsPanel.Children.Add(new Border { Height = 1, Margin = new Thickness(8, 2), Background = Brush.Parse("#505768") });
        toolsPanel.Children.Add(focusButton);
        toolsPanel.Children.Add(focusAddFrame);
        var objectInspectorButton = new Button { Content = "⚙", Width = 38, Height = 36, Margin = new Thickness(2), Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Center, FontSize = 20, IsVisible = false };
        ToolTip.SetTip(objectInspectorButton, "Selected object properties");
        toolsPanel.Children.Add(objectInspectorButton);
        var importImage = new Button { Content = "Import image…", FontSize = 13, Height = 44, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(10, 7), Margin = new Thickness(10, 8, 10, 0) };
        ToolTip.SetTip(importImage, "Import an editable image object");
        importImage.Click += async (_, _) => await ImportImageAt(canvas.LastDocumentPoint);
        var pasteImage = new Button { Content = "Paste image", FontSize = 13, Height = 44, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(10, 7), Margin = new Thickness(10, 0) };
        ToolTip.SetTip(pasteImage, "Paste an editable image from the clipboard");
        pasteImage.Click += async (_, _) => await PasteImage();
        var backgroundMode = new CheckBox { Content = "Edit background", Margin = new Thickness(6) };
        backgroundModeControl = backgroundMode;
        ToolTip.SetTip(backgroundMode, "Edit strokes, images, and text visible on every frame");
        backgroundMode.IsCheckedChanged += (_, _) =>
        {
            canvas.CompleteStroke();
            canvas.EditBackground = backgroundMode.IsChecked == true;
            canvas.InvalidateVisual();
            UpdateStatus();
        };
        timelineView.SelectFrame = index =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.SelectFrame(index);
        };
        timelineView.SelectBackground = () => { StopPlayback(); backgroundMode.IsChecked = true; };
        timelineView.RowExtendsToEnd = canvas.RowExtendsToEnd;
        timelineView.SetRowExtendsToEnd = (frame, enabled) => { StopPlayback(); canvas.SetRowExtendsToEnd(frame, enabled); };
        timelineView.ChangeDuration = (index, duration) =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.SetExposureDuration(index, duration);
        };
        timelineView.ShiftBoundary = (index, ticks) =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.TrimExposureStart(index, ticks);
        };
        timelineView.ReorderFrame = (from, to) =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.MoveFrame(from, to);
        };
        timelineView.MoveStart = (index, start) =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.MoveExposureStart(index, start);
        };
        timelineView.SelectExposure = id =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.SelectExposure(id);
        };
        timelineView.CopyExposure = (id, start) =>
        {
            StopPlayback();
            backgroundMode.IsChecked = false;
            canvas.CopyExposure(id, start);
        };
        var toolboxScroll = new ScrollViewer { Content = toolsPanel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        toolboxScroll.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers != KeyModifiers.None || e.Source is TextBox or NumericUpDown || !UseToolShortcut(e.Key)) return;
            Activate();
            canvas.Focus();
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        var colorPanel = new StackPanel { Width = 240, Margin = new Thickness(8), Spacing = 8 };
        colorPanel.Children.Add(new TextBlock { Text = "COLORS", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B7AFFA") });
        colorPanel.Children.Add(pickColor);
        colorPanel.Children.Add(saveColor);
        colorPanel.Children.Add(colorSwatches);
        colorPanel.Children.Add(new TextBlock { Text = "SAVED COLORS  ·  × TO REMOVE", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        colorPanel.Children.Add(savedColorSwatches);
        FlyoutBase.SetAttachedFlyout(foregroundSquare, new Flyout { Content = colorPanel, Placement = PlacementMode.Right });
        foregroundSquare.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(foregroundSquare);
        backgroundSquare.Click += async (_, _) => await ChooseBackgroundColor();
        var assetsPanel = new StackPanel { Width = 220, Margin = new Thickness(8), Spacing = 6,
            Children = { new TextBlock { Text = "MOVE TOOL                                         V", FontSize = 11, Foreground = Brush.Parse("#B7AFFA") },
                new TextBlock { Text = "Select and move objects on the canvas.", FontSize = 11, Foreground = Brush.Parse("#AAB1BF") },
                backgroundMode, importImage, pasteImage } };
        var moveButton = toolButtons[DrawingTool.Select];
        FlyoutBase.SetAttachedFlyout(moveButton, new Flyout { Content = assetsPanel, Placement = PlacementMode.Right });
        moveButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(moveButton);
        var marqueeButton = toolButtons[DrawingTool.Marquee];
        FlyoutBase.SetAttachedFlyout(marqueeButton, new Flyout { Placement = PlacementMode.Right,
            Content = new StackPanel { Width = 220, Margin = new Thickness(10), Spacing = 8, Children =
            {
                new TextBlock { Text = "RECTANGULAR MARQUEE                     M", FontSize = 11, Foreground = Brush.Parse("#B7AFFA") },
                new TextBlock { Text = "Drag to select. Delete removes enclosed items; Ctrl+D deselects.", FontSize = 11,
                    Foreground = Brush.Parse("#AAB1BF"), TextWrapping = TextWrapping.Wrap }
            } } });
        marqueeButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(marqueeButton);
        var gradientButton = toolButtons[DrawingTool.Gradient];
        var gradientStartButton = new Button { Content = "Start color…" };
        gradientStartButton.Click += async (_, _) => await ChooseDrawingColor();
        var gradientEndButton = new Button { Content = "End color…" };
        gradientEndButton.Click += async (_, _) => await ChooseBackgroundColor();
        FlyoutBase.SetAttachedFlyout(gradientButton, new Flyout { Placement = PlacementMode.Right,
            Content = new StackPanel { Width = 220, Margin = new Thickness(10), Spacing = 8, Children =
            {
                new TextBlock { Text = "GRADIENT TOOL                                  G", FontSize = 11, Foreground = Brush.Parse("#B7AFFA") },
                new TextBlock { Text = "Drag to place an editable gradient.", FontSize = 11, Foreground = Brush.Parse("#AAB1BF") },
                gradientStartButton, gradientEndButton
            } } });
        gradientButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(gradientButton);
        var brushFlyoutPanel = new StackPanel { Width = 245, Spacing = 9, Margin = new Thickness(6) };
        brushFlyoutPanel.Children.Add(new TextBlock { Text = "BRUSHES", FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(10, 4), Foreground = Brush.Parse("#B7AFFA") });
        var presets = new[] { ("Fine liner", 3m, 100m, 100m), ("Hard round", 8m, 100m, 100m), ("Soft round", 18m, 100m, 25m), ("Marker", 18m, 45m, 100m), ("Broad stroke", 32m, 100m, 100m) };
        var presetButtons = new List<Button>();
        for (var i = 0; i < presets.Length; i++)
        {
            var preset = presets[i];
            var button = new Button
            {
                Padding = new Thickness(8, 5), Margin = new Thickness(8, 0),
                Background = Brush.Parse(i == 0 ? "#3D396B" : "#292D37"),
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new BrushPreview { Height = 25, StrokeWidth = (double)Math.Min(preset.Item2, 14), InkOpacity = (double)preset.Item3 / 100, Hardness = (double)preset.Item4 / 100 },
                        new TextBlock { Text = preset.Item1, FontSize = 11 }
                    }
                }
            };
            button.Click += (_, _) =>
            {
                brushSize.Value = preset.Item2;
                opacity.Value = preset.Item3;
                hardness.Value = preset.Item4;
                canvas.Tool = DrawingTool.Pencil;
                SelectTool(DrawingTool.Pencil);
                foreach (var item in presetButtons) item.Background = Brush.Parse(item == button ? "#3D396B" : "#292D37");
            };
            presetButtons.Add(button);
            brushFlyoutPanel.Children.Add(button);
        }
        void ClearPresetSelection()
        {
            foreach (var item in presetButtons) item.Background = Brush.Parse("#292D37");
        }
        brushSize.ValueChanged += (_, _) => ClearPresetSelection();
        opacity.ValueChanged += (_, _) => ClearPresetSelection();
        hardness.ValueChanged += (_, _) => ClearPresetSelection();
        brushFlyoutPanel.Children.Add(new TextBlock { Text = "SIZE  (px)", Margin = new Thickness(10, 8, 10, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        brushSize.Margin = new Thickness(10, 0);
        brushFlyoutPanel.Children.Add(brushSize);
        brushFlyoutPanel.Children.Add(new TextBlock { Text = "OPACITY  (%)", Margin = new Thickness(10, 4, 10, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        opacity.Margin = new Thickness(10, 0);
        brushFlyoutPanel.Children.Add(opacity);
        brushFlyoutPanel.Children.Add(new TextBlock { Text = "HARDNESS  (%)", Margin = new Thickness(10, 4, 10, 0), FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        hardness.Margin = new Thickness(10, 0);
        brushFlyoutPanel.Children.Add(hardness);
        var brushFlyout = new Flyout { Content = new ScrollViewer { Content = brushFlyoutPanel, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, Placement = PlacementMode.Right };
        var brushButton = toolButtons[DrawingTool.Pencil];
        FlyoutBase.SetAttachedFlyout(brushButton, brushFlyout);
        brushButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(brushButton);
        var eraserRadius = new NumericUpDown { Minimum = 1, Maximum = 100, Increment = 1, Value = 12, FormatString = "0" };
        eraserRadius.ValueChanged += (_, _) => { canvas.EraserRadius = (double)(eraserRadius.Value ?? 12); canvas.InvalidateVisual(); };
        var eraserButton = toolButtons[DrawingTool.Eraser];
        FlyoutBase.SetAttachedFlyout(eraserButton, new Flyout
        {
            Placement = PlacementMode.Right,
            Content = new StackPanel { Width = 190, Margin = new Thickness(10), Spacing = 8, Children =
            {
                new TextBlock { Text = "ERASER RADIUS (px)", FontSize = 11, Foreground = Brush.Parse("#B7AFFA") },
                eraserRadius
            } }
        });
        eraserButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(eraserButton);
        var objectPanel = new StackPanel { Margin = new Thickness(8, 16, 8, 8), Spacing = 6, IsVisible = false };
        var objectTitle = new TextBlock { Text = "SELECTED OBJECT", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#B7AFFA") };
        var textContent = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 90, PlaceholderText = "Type text here" };
        var editTextOnCanvas = new Button { Content = "Edit on canvas" };
        var fontInput = new TextBox { PlaceholderText = "Font family" };
        var fontSize = new NumericUpDown { Minimum = 6, Maximum = 300, Increment = 1, FormatString = "0.#" };
        var textColor = new Button { Content = "Text color…" };
        var gradientEndColor = new Button { Content = "End color…" };
        var objectWidth = new NumericUpDown { Minimum = 10, Maximum = 1280, Increment = 1, FormatString = "0.#" };
        var objectHeight = new NumericUpDown { Minimum = 10, Maximum = 720, Increment = 1, FormatString = "0.#" };
        var objectRotation = new NumericUpDown { Minimum = -360, Maximum = 360, Increment = 5, FormatString = "0.#" };
        var removeObject = new Button { Content = "Delete object" };
        var contentLabel = new TextBlock { Text = "CONTENT", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") };
        var familyLabel = new TextBlock { Text = "FONT FAMILY", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") };
        var sizeLabel = new TextBlock { Text = "FONT SIZE", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") };
        objectPanel.Children.Add(objectTitle);
        objectPanel.Children.Add(contentLabel);
        objectPanel.Children.Add(editTextOnCanvas);
        objectPanel.Children.Add(textContent);
        objectPanel.Children.Add(familyLabel);
        objectPanel.Children.Add(fontInput);
        objectPanel.Children.Add(sizeLabel);
        objectPanel.Children.Add(fontSize);
        objectPanel.Children.Add(textColor);
        objectPanel.Children.Add(gradientEndColor);
        objectPanel.Children.Add(new TextBlock { Text = "WIDTH", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        objectPanel.Children.Add(objectWidth);
        objectPanel.Children.Add(new TextBlock { Text = "HEIGHT", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        objectPanel.Children.Add(objectHeight);
        objectPanel.Children.Add(new TextBlock { Text = "ROTATION  (degrees)", FontSize = 10, Foreground = Brush.Parse("#9FA8BC") });
        objectPanel.Children.Add(objectRotation);
        objectPanel.Children.Add(removeObject);
        var objectFlyout = new Flyout { Content = new ScrollViewer { Content = objectPanel, Width = 275, MaxHeight = 520,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Placement = PlacementMode.Right };
        FlyoutBase.SetAttachedFlyout(objectInspectorButton, objectFlyout);
        objectInspectorButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(objectInspectorButton);
        var textButton = toolButtons[DrawingTool.Text];
        FlyoutBase.SetAttachedFlyout(textButton, new Flyout { Placement = PlacementMode.Right,
            Content = new StackPanel { Width = 220, Margin = new Thickness(10), Spacing = 8, Children =
            {
                new TextBlock { Text = "TEXT TOOL                                          T", FontSize = 11, Foreground = Brush.Parse("#B7AFFA") },
                new TextBlock { Text = "Click the canvas to add text. Double-click text to edit it inline.", FontSize = 11,
                    Foreground = Brush.Parse("#AAB1BF"), TextWrapping = TextWrapping.Wrap }
            } } });
        textButton.Click += (_, _) => FlyoutBase.ShowAttachedFlyout(textButton);
        var updatingObjectPanel = false;
        void RefreshObjectPanel()
        {
            var item = canvas.SelectedObject;
            updatingObjectPanel = true;
            objectPanel.IsVisible = item != null;
            objectInspectorButton.IsVisible = item != null;
            if (item != null)
            {
                objectTitle.Text = item.Kind switch { "Text" => "TEXT OBJECT", "Gradient" => "GRADIENT OBJECT", _ => "IMAGE OBJECT" };
                textColor.Content = item.Kind == "Gradient" ? "Start color…" : "Text color…";
                textContent.IsVisible = fontInput.IsVisible = fontSize.IsVisible = item.Kind == "Text";
                textColor.IsVisible = item.Kind is "Text" or "Gradient";
                gradientEndColor.IsVisible = item.Kind == "Gradient";
                editTextOnCanvas.IsVisible = item.Kind == "Text";
                contentLabel.IsVisible = familyLabel.IsVisible = sizeLabel.IsVisible = item.Kind == "Text";
                textContent.Text = item.Text;
                fontInput.Text = item.FontFamily;
                fontSize.Value = (decimal)item.FontSize;
                objectWidth.Value = (decimal)item.Width;
                objectHeight.Value = (decimal)item.Height;
                objectRotation.Value = (decimal)(item.Rotation > 180 ? item.Rotation - 360 : item.Rotation);
            }
            updatingObjectPanel = false;
            foreach (var (tool, button) in toolButtons)
                button.Background = Brush.Parse(tool == canvas.Tool ? "#6258DC" : "#303544");
        }
        commitObjectInputs = () =>
        {
            if (updatingObjectPanel || canvas.SelectedObject is not { Kind: "Text" } item) return;
            var family = string.IsNullOrWhiteSpace(fontInput.Text) ? item.FontFamily : fontInput.Text.Trim();
            canvas.UpdateSelectedObject(item with { Text = textContent.Text ?? "", FontFamily = family });
        };
        textContent.LostFocus += (_, _) => commitObjectInputs();
        editTextOnCanvas.Click += (_, _) => canvas.RequestSelectedTextEdit();
        fontInput.LostFocus += (_, _) => commitObjectInputs();
        fontSize.ValueChanged += (_, _) => { if (!updatingObjectPanel && canvas.SelectedObject is { Kind: "Text" } item && fontSize.Value is { } size) canvas.UpdateSelectedObject(item with { FontSize = (double)size }); };
        objectWidth.ValueChanged += (_, _) => { if (!updatingObjectPanel && canvas.SelectedObject is { } item && objectWidth.Value is { } value) canvas.UpdateSelectedObject(item with { Width = Math.Min((double)value, 1280 - item.X) }); };
        objectHeight.ValueChanged += (_, _) => { if (!updatingObjectPanel && canvas.SelectedObject is { } item && objectHeight.Value is { } value) canvas.UpdateSelectedObject(item with { Height = Math.Min((double)value, 720 - item.Y) }); };
        objectRotation.ValueChanged += (_, _) => { if (!updatingObjectPanel && canvas.SelectedObject is { } item && objectRotation.Value is { } value) canvas.UpdateSelectedObject(item with { Rotation = (double)value }); };
        textColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: "Text" or "Gradient" } item) return;
            var chosen = await ColorPickerDialog.Show(this, Color.Parse(item.Color));
            if (chosen is { } color) canvas.UpdateSelectedObject(item with { Color = $"#{color.R:X2}{color.G:X2}{color.B:X2}" });
        };
        gradientEndColor.Click += async (_, _) =>
        {
            if (canvas.SelectedObject is not { Kind: "Gradient" } item) return;
            var chosen = await ColorPickerDialog.Show(this, Color.Parse(item.EndColor));
            if (chosen is { } color) canvas.UpdateSelectedObject(item with { EndColor = $"#{color.R:X2}{color.G:X2}{color.B:X2}" });
        };
        removeObject.Click += (_, _) => canvas.DeleteSelectedObject();
        canvas.DrawingChanged += RefreshObjectPanel;
        var focusNewFrame = new Button { Content = "+  New frame", Height = 64, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 17, Background = Brush.Parse("#6258DC") };
        focusNewFrame.Bind(IsEnabledProperty, addFrame.GetObservable(IsEnabledProperty));
        focusNewFrame.Click += (_, _) => { StopPlayback(); canvas.AddFrame(false); canvas.Focus(); };
        var focusNavPanel = new Border
        {
            IsVisible = false, Background = Brush.Parse("#20242D"),
            Child = new StackPanel
            {
                Margin = new Thickness(12, 18), Spacing = 18,
                Children =
                {
                    new TextBlock { Text = "FRAMES", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#A8AFBF") },
                    focusPreviousFrame, focusFrameCounter, focusNextFrame, focusNewFrame, focusColorButton
                }
            }
        };
        Grid.SetColumn(focusNavPanel, 2);
        workspace.Children.Add(focusNavPanel);
        var stagePanel = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Background = Brush.Parse("#101216") };
        var stageHeader = new TextBlock
        {
            Text = "STAGE   /   Fit · Ctrl+wheel zoom · Middle-drag pan", Margin = new Thickness(20, 14),
            FontSize = 11, Foreground = Brush.Parse("#9098AB")
        };
        stagePanel.Children.Add(stageHeader);
        var zoomText = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
        var zoomBadge = new Border
        {
            IsVisible = false, IsHitTestVisible = false, Background = Brush.Parse("#B92B2F3A"), CornerRadius = new CornerRadius(5),
            Padding = new Thickness(9, 5), Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Child = zoomText
        };
        canvas.ZoomChanged += () =>
        {
            stageHeader.Text = $"STAGE   /   {canvas.ZoomFactor * 100:0}% of fit · Ctrl+wheel zoom · Middle-drag pan";
            zoomText.Text = $"{canvas.ZoomFactor * 100:0}% of fit";
            zoomBadge.IsVisible = canvas.ZoomFactor > 1;
        };
        Grid.SetRow(canvas, 1);
        stagePanel.Children.Add(canvas);
        Grid.SetRow(zoomBadge, 1);
        stagePanel.Children.Add(zoomBadge);
        var inlineLayer = new Canvas { IsVisible = false, ClipToBounds = true };
        var editor = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(2), BorderBrush = Brush.Parse("#6258DC") };
        inlineTextEditor = editor;
        inlineLayer.Children.Add(editor);
        Grid.SetRow(inlineLayer, 1);
        stagePanel.Children.Add(inlineLayer);
        Guid editingTextId = Guid.Empty;
        commitInlineText = () =>
        {
            if (!inlineLayer.IsVisible) return;
            inlineLayer.IsVisible = false;
            if (canvas.SelectedObject is { Kind: "Text" } current && current.Id == editingTextId)
                canvas.UpdateSelectedObject(current with { Text = editor.Text ?? "" });
            canvas.Focus();
        };
        cancelInlineText = () => { inlineLayer.IsVisible = false; canvas.Focus(); };
        editor.LostFocus += (_, _) => commitInlineText?.Invoke();
        canvas.TextEditRequested += item =>
        {
            commitInlineText?.Invoke();
            var rect = canvas.ViewRectFor(item);
            editingTextId = item.Id;
            editor.Text = item.Text;
            editor.Width = Math.Max(60, rect.Width);
            editor.Height = Math.Max(35, rect.Height);
            editor.FontFamily = new FontFamily(item.FontFamily);
            editor.FontSize = item.FontSize * canvas.ViewScale;
            editor.Foreground = Brush.Parse(item.Color);
            editor.Background = Brush.Parse("#F2FFFFFF");
            editor.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            editor.RenderTransform = new RotateTransform(item.Rotation);
            Canvas.SetLeft(editor, rect.X);
            Canvas.SetTop(editor, rect.Y);
            inlineLayer.IsVisible = true;
            Dispatcher.UIThread.Post(() =>
            {
                if (!inlineLayer.IsVisible) return;
                editor.Focus();
                editor.SelectAll();
            });
        };
        canvas.ZoomChanged += () => commitInlineText?.Invoke();
        Grid.SetColumn(stagePanel, 4);
        workspace.Children.Add(stagePanel);
        Grid.SetColumn(historyPanel, 6);
        workspace.Children.Add(historyPanel);
        foreach (var column in new[] { 1, 3, 5 })
        {
            var splitter = new GridSplitter
            {
                Width = 6, Background = Brush.Parse("#343B4B"), ResizeDirection = GridResizeDirection.Columns,
                Cursor = new Cursor(StandardCursorType.SizeWestEast)
            };
            ToolTip.SetTip(splitter, "Drag to resize panels");
            Grid.SetColumn(splitter, column);
            workspace.Children.Add(splitter);
        }
        var dockFactory = new ToolboxDockFactory(() => Position);
        var toolboxTool = new Tool
        {
            Id = "InklapseTools", Title = "Tools", Content = toolboxScroll,
            CanClose = false, CanPin = false, CanDockAsDocument = false,
            MinWidth = 66, MaxWidth = 88
        };
        var toolsDock = new ToolDock
        {
            Id = "ToolsDock", Alignment = Dock.Model.Core.Alignment.Left, Proportion = 0.045,
            MinWidth = 66, MaxWidth = 88,
            VisibleDockables = dockFactory.CreateList<IDockable>(toolboxTool), ActiveDockable = toolboxTool
        };
        var editorDocument = new Document { Id = "InklapseEditor", Title = "Canvas", Content = workspace, CanClose = false };
        var editorDock = new DocumentDock
        {
            Id = "EditorDock", CanCreateDocument = false, IsCollapsable = false,
            VisibleDockables = dockFactory.CreateList<IDockable>(editorDocument), ActiveDockable = editorDocument
        };
        var dockLayout = new ProportionalDock
        {
            Orientation = Dock.Model.Core.Orientation.Horizontal,
            VisibleDockables = dockFactory.CreateList<IDockable>(toolsDock, new ProportionalDockSplitter(), editorDock)
        };
        var dockRoot = dockFactory.CreateRootDock();
        dockFactory.DockableDocked += (_, e) =>
        {
            if (e.Dockable != toolboxTool || toolboxTool.Owner is not ToolDock dock) return;
            dock.MinWidth = 66;
            dock.MaxWidth = 88;
            dock.Proportion = Math.Min(dock.Proportion, 0.045);
        };
        dockRoot.VisibleDockables = dockFactory.CreateList<IDockable>(dockLayout);
        dockRoot.DefaultDockable = dockLayout;
        dockFactory.InitLayout(dockRoot);
        var dockControl = new DockControl { Factory = dockFactory, Layout = dockRoot };
        Grid.SetRow(dockControl, 1);
        layout.Children.Add(dockControl);
        var timelineSplitter = new GridSplitter
        {
            Height = 6, Background = Brush.Parse("#343B4B"), ResizeDirection = GridResizeDirection.Rows,
            Cursor = new Cursor(StandardCursorType.SizeNorthSouth)
        };
        ToolTip.SetTip(timelineSplitter, "Drag to resize the stage and timeline");
        Grid.SetRow(timelineSplitter, 2);
        layout.Children.Add(timelineSplitter);
        var timeline = new Grid { Margin = new Thickness(20, 10), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*"), RowSpacing = 8 };
        timeline.Children.Add(new TextBlock { Text = "TIMELINE", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#A8AFBF") });
        var timelineControls = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10,
            Children =
            {
                addFrame, duplicateFrame, deleteFrame, deleteClip, play,
                new TextBlock { Text = "FPS", VerticalAlignment = VerticalAlignment.Center }, fps,
                new TextBlock { Text = "Hold (ticks)", VerticalAlignment = VerticalAlignment.Center }, hold, onion
            }
        };
        Grid.SetRow(timelineControls, 1);
        timeline.Children.Add(timelineControls);
        var timelineHint = new TextBlock { Text = "Select a clip, then Ctrl+click an empty tick in its row to repeat it. Drag clips or edges to edit. Ctrl+wheel zooms.", Foreground = Brush.Parse("#9098AB") };
        Grid.SetRow(timelineHint, 2);
        timeline.Children.Add(timelineHint);
        Grid.SetRow(timelineView, 3);
        timeline.Children.Add(timelineView);
        Grid.SetRow(timeline, 3);
        layout.Children.Add(timeline);
        Grid.SetRow(status, 4);
        layout.Children.Add(status);
        MenuItem Item(string header, Action action, KeyGesture? gesture = null, Button? source = null)
        {
            var item = new MenuItem { Header = header, InputGesture = gesture };
            item.Click += (_, _) => action();
            if (source != null)
                item.Bind(IsEnabledProperty, source.GetObservable(IsEnabledProperty));
            return item;
        }
        var fileMenu = new MenuItem
        {
            Header = "_File",
            Items =
            {
                Item("_New animation", async () => await FileAction(NewProject), new KeyGesture(Key.N, primary)),
                Item("_Open…", async () => await FileAction(OpenProject), new KeyGesture(Key.O, primary)),
                new Separator(),
                Item("_Save", async () => await FileAction(async () => { await SaveProject(false); }), new KeyGesture(Key.S, primary)),
                Item("Save _as…", async () => await FileAction(async () => { await SaveProject(true); }), new KeyGesture(Key.S, primary | KeyModifiers.Shift)),
                new Separator(),
                Item("_Export video…", async () => await FileAction(async () => await ExportDialog.Show(this, canvas.ExportProject((double)(fps.Value ?? defaultFps)), currentPath))),
                Item("E_xit", Close)
            }
        };
        var editMenu = new MenuItem
        {
            Header = "_Edit",
            Items =
            {
                Item("_Undo", () => canvas.Undo(), new KeyGesture(Key.Z, primary), undo),
                Item("_Redo", () => canvas.Redo(), new KeyGesture(Key.Z, primary | KeyModifiers.Shift), redo),
                new Separator(),
                Item("_Paste image", async () => await PasteImage(), new KeyGesture(Key.V, primary)),
                Item("_Import image…", async () => await ImportImageAt(canvas.LastDocumentPoint)),
                new Separator(),
                Item("_Clear frame", () => canvas.ClearDrawing(), source: clear)
            }
        };
        var playItem = Item("_Play / Stop", TogglePlayback);
        var previousItem = Item("_Previous frame", () => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame - 1); });
        var nextItem = Item("_Next frame", () => { StopPlayback(); canvas.SelectFrame(canvas.SelectedFrame + 1); });
        void UpdateFrameMenus()
        {
            previousItem.IsEnabled = canvas.SelectedFrame > 0;
            nextItem.IsEnabled = canvas.SelectedFrame + 1 < canvas.FrameCount;
        }
        canvas.DrawingChanged += UpdateFrameMenus;
        UpdateFrameMenus();
        var animationMenu = new MenuItem
        {
            Header = "_Animation",
            Items =
            {
                playItem, previousItem, nextItem, new Separator(),
                Item("_Add blank frame", () => { StopPlayback(); canvas.AddFrame(false); }, source: addFrame),
                Item("D_uplicate frame", () => { StopPlayback(); canvas.AddFrame(true); }, source: duplicateFrame),
                Item("_Delete frame", () => { StopPlayback(); canvas.DeleteFrame(); }, source: deleteFrame),
                new Separator(),
                Item("Extend all rows to end (once)", () => { StopPlayback(); canvas.ExtendAllRowsToEndOnce(); })
            }
        };
        var onionItem = Item("_Onion skin", () => onion.IsChecked = onion.IsChecked != true);
        onionItem.Icon = new CheckBox { IsChecked = onion.IsChecked, IsHitTestVisible = false, Focusable = false };
        onion.IsCheckedChanged += (_, _) => ((CheckBox)onionItem.Icon!).IsChecked = onion.IsChecked;
        var historyItem = Item("_History panel", () =>
        {
            historyPanel.IsVisible = !historyPanel.IsVisible;
            workspace.ColumnDefinitions[6].MinWidth = historyPanel.IsVisible ? 130 : 0;
            workspace.ColumnDefinitions[6].Width = new GridLength(historyPanel.IsVisible ? 220 : 0);
            workspace.ColumnDefinitions[5].Width = new GridLength(historyPanel.IsVisible ? 6 : 0);
        });
        var focusMenuItem = Item("_Focused editing", () => toggleFocus(), new KeyGesture(Key.F11));
        void LocateToolbox()
        {
            var windows = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows;
            var floating = windows?.FirstOrDefault(window => window.Title == "Inklapse Tools");
            if (floating is null) return;
            floating.Position = new PixelPoint(Position.X + 90, Position.Y + 110);
            floating.ShowInTaskbar = true;
            floating.Activate();
        }
        var viewMenu = new MenuItem { Header = "_View", Items = { onionItem, historyItem,
            Item("_Locate floating toolbox", LocateToolbox), Item("_Fit canvas", canvas.ResetZoom), focusMenuItem } };
        var informationalVersion = typeof(App).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "development";
        var appVersion = informationalVersion.Split('+')[0];
#if DEBUG
        var revision = informationalVersion.Split('+').Skip(1).FirstOrDefault();
        var displayedVersion = $"{appVersion} (development build{(revision == null ? "" : $" {revision[..Math.Min(7, revision.Length)]}")})";
#else
        var displayedVersion = appVersion;
#endif
        var helpMenu = new MenuItem { Header = "_Help", Items = { Item("_About Inklapse", async () => await EditorDialog.Show(this, "About Inklapse", $"Version {displayedVersion}\n\nPackaged Windows builds include FFmpeg under GPLv3. License and source information are in the licenses folder beside the app.", "OK")) } };
        var menu = new Menu
        {
            Background = Brush.Parse("#1D2028"), Padding = new Thickness(12, 2),
            Items = { fileMenu, editMenu, animationMenu, viewMenu, helpMenu }
        };
        var root = new DockPanel();
        DockPanel.SetDock(menu, Avalonia.Controls.Dock.Top);
        root.Children.Add(menu);
        root.Children.Add(layout);
        Content = root;
        var focused = false;
        var previousWindowState = WindowState;
        var savedColumns = workspace.ColumnDefinitions.Select(column => column.Width).ToArray();
        var savedColumnMinimums = workspace.ColumnDefinitions.Select(column => column.MinWidth).ToArray();
        var savedTimelineHeight = layout.RowDefinitions[3].Height;
        var savedTimelineMinHeight = layout.RowDefinitions[3].MinHeight;
        var savedTimelineSplitterHeight = layout.RowDefinitions[2].Height;
        var savedCanvasMargin = canvas.Margin;
        var savedHistoryVisibility = historyPanel.IsVisible;
        toggleFocus = () =>
        {
            canvas.CompleteStroke();
            focused = !focused;
            if (focused)
            {
                previousWindowState = WindowState;
                savedColumns = workspace.ColumnDefinitions.Select(column => column.Width).ToArray();
                savedColumnMinimums = workspace.ColumnDefinitions.Select(column => column.MinWidth).ToArray();
                savedTimelineHeight = layout.RowDefinitions[3].Height;
                savedTimelineMinHeight = layout.RowDefinitions[3].MinHeight;
                savedTimelineSplitterHeight = layout.RowDefinitions[2].Height;
                savedCanvasMargin = canvas.Margin;
                savedHistoryVisibility = historyPanel.IsVisible;
                toolbar.IsVisible = false;
                menu.IsVisible = status.IsVisible = timeline.IsVisible = timelineSplitter.IsVisible = historyPanel.IsVisible = false;
                stagePanel.Children[0].IsVisible = false;
                for (var i = 1; i < workspace.ColumnDefinitions.Count; i++)
                {
                    workspace.ColumnDefinitions[i].MinWidth = 0;
                    workspace.ColumnDefinitions[i].Width = i == 4 ? new GridLength(1, GridUnitType.Star) :
                        i == 2 ? new GridLength(200) : i == 3 ? new GridLength(6) : new GridLength(0);
                }
                layout.RowDefinitions[3].MinHeight = 0;
                layout.RowDefinitions[2].Height = new GridLength(0);
                layout.RowDefinitions[3].Height = new GridLength(0);
                canvas.Margin = new Thickness(10);
                WindowState = WindowState.FullScreen;
                focusButton.Content = "▣";
                focusAddFrame.IsVisible = false;
                focusNavPanel.IsVisible = true;
            }
            else
            {
                WindowState = previousWindowState;
                for (var i = 1; i < workspace.ColumnDefinitions.Count; i++)
                {
                    workspace.ColumnDefinitions[i].MinWidth = savedColumnMinimums[i];
                    workspace.ColumnDefinitions[i].Width = savedColumns[i];
                }
                layout.RowDefinitions[3].MinHeight = savedTimelineMinHeight;
                layout.RowDefinitions[2].Height = savedTimelineSplitterHeight;
                layout.RowDefinitions[3].Height = savedTimelineHeight;
                toolbar.IsVisible = true;
                menu.IsVisible = status.IsVisible = timeline.IsVisible = timelineSplitter.IsVisible = true;
                historyPanel.IsVisible = savedHistoryVisibility;
                stagePanel.Children[0].IsVisible = true;
                canvas.Margin = savedCanvasMargin;
                focusButton.Content = "⛶";
                focusAddFrame.IsVisible = true;
                focusNavPanel.IsVisible = false;
            }
            canvas.Focus();
        };
        exitFocus = () => { if (focused) toggleFocus(); };
        focusButton.Click += (_, _) => toggleFocus();
        UpdateStatus();
    }
}
