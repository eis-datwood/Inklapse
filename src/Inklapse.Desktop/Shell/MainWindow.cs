using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;

namespace Inklapse.Desktop.Shell;

/// <summary>
/// The application window. It owns the canvas and every panel and wires them together; each concern lives in its own
/// partial file (toolbox, timeline, files, menus, keyboard, stage and focus mode).
/// </summary>
public sealed partial class MainWindow : Window
{
    private const int DefaultFps = 3;
#if DEBUG
    private const string BuildLabel = " [Development build]";
#else
    private const string BuildLabel = "";
#endif
    private static readonly Uri AppIconUri = new("avares://Inklapse.Desktop/Assets/AppIcon.png");
    private static readonly KeyModifiers Primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
    private static readonly string PrimaryName = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

    private readonly string? startupProjectPath;
    private readonly DrawingCanvas canvas = new();
    private readonly TimelineView timelineView = new();
    private readonly OptionsBar optionsBar;
    private readonly ColorPanel colors;
    private readonly ObjectInspector inspector;
    private readonly InlineTextEditor inlineEditor;
    private readonly PlaybackController playback;
    private readonly LayersPanel layersPanel;
    private readonly PartsPanel partsPanel;
    private readonly CharacterLibraryPanel characterPanel;
    private PropertiesPanel propertiesPanel = null!;
    private DockWorkspace dock = null!;
    private Menu menu = null!;
    private Control topBar = null!;

    public MainWindow(string? startupProjectPath = null)
    {
        this.startupProjectPath = startupProjectPath;
        ConfigureWindow();
        optionsBar = new OptionsBar(canvas);
        colors = new ColorPanel(this, canvas);
        inspector = new ObjectInspector(canvas, this);
        optionsBar.AddObjectMoreButton(inspector.Button);
        inlineEditor = new InlineTextEditor(canvas);
        layersPanel = new LayersPanel(canvas);
        partsPanel = new PartsPanel(canvas);
        characterPanel = new CharacterLibraryPanel(canvas);
        canvas.FramesPerSecond = () => CurrentFps;
        propertiesPanel = new PropertiesPanel(optionsBar);
        playback = new PlaybackController(canvas, timelineView, () => CurrentFps, UpdateStatus);
        play = playback.PlayButton;

        BuildToolbox();
        BuildStage();
        BuildHistoryPanel();
        BuildTimelinePanel();
        WireFrameButtons();
        WireTimelineView();
        WireBrushAndColors();
        dock = new DockWorkspace(() => new WindowFrame(new PixelRect(Position, PixelSize.FromSize(ClientSize, RenderScaling)), RenderScaling), toolboxScroll, workspace, layersPanel, partsPanel, characterPanel, propertiesPanel, historyPanel, timelinePanel);
        menu = BuildMenu();
        topBar = BuildTopBar();
        Content = BuildRoot();

        WireFileHandling();
        WireSimpleMode();
        WireKeyboard();
        WireFullScreenMenu();
        WireTimelineSettings();
        ScheduleStartupUpdateCheck();
        canvas.DrawingChanged += UpdateStatus;
        Closed += (_, _) => playback.Shutdown();
        UpdateStatus();
    }

    private double CurrentFps => (double)(fps.Value ?? DefaultFps);

    private void ConfigureWindow()
    {
        Icon = new WindowIcon(AssetLoader.Open(AppIconUri));
        Title = "Inklapse";
        Width = 1320;
        Height = 860;
        MinWidth = 900;
        MinHeight = 640;
        Background = Brush.Parse("#15171D");
        FontFamily = new FontFamily("Inter, Segoe UI, sans-serif");
        FontSize = 15;
        Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.PaddingProperty, new Thickness(14, 12)),
                new Setter(ListBoxItem.MarginProperty, new Thickness(3)),
                new Setter(ListBoxItem.CornerRadiusProperty, new CornerRadius(6))
            }
        });
    }

    /// <summary>Document title and menu bar on top, then the options bar, the dock, and the status line.</summary>
    private Control BuildRoot()
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        layout.RowDefinitions[2].MinHeight = 180;
        layout.Children.Add(topBar);
        Grid.SetRow(optionsBar, 1);
        layout.Children.Add(optionsBar);
        Grid.SetRow(dock.View, 2);
        layout.Children.Add(dock.View);
        Grid.SetRow(status, 3);
        layout.Children.Add(status);

        var root = new DockPanel();
        DockPanel.SetDock(menu, Avalonia.Controls.Dock.Top);
        root.Children.Add(menu);
        root.Children.Add(layout);
        return root;
    }

    private Control BuildTopBar() => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 10,
        Margin = new Thickness(12, 6),
        Children =
        {
            new Image { Source = new Avalonia.Media.Imaging.Bitmap(AssetLoader.Open(AppIconUri)), Width = 24, Height = 24 },
            new TextBlock { Text = "Inklapse", FontSize = 24, FontWeight = FontWeight.Bold, Foreground = Brush.Parse("#B7AFFA"), VerticalAlignment = VerticalAlignment.Center },
            documentName, openButton, saveButton, saveAsButton, undo, redo, clear, (workspaceSwitch = BuildWorkspaceSwitch()), simpleToggle
        }
    };

    /// <summary>Draw | Rig | Animate: shows the controls and panels for the job at hand.</summary>
    private Control BuildWorkspaceSwitch()
    {
        var modes = new Dictionary<WorkspaceMode, ToggleButton>();
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(24, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var mode in Enum.GetValues<WorkspaceMode>())
        {
            var button = new ToggleButton
            {
                Content = mode.ToString(), Padding = new Thickness(16, 6), MinHeight = 34, FontSize = 15,
                IsChecked = mode == optionsBar.Workspace, CornerRadius = new CornerRadius(mode == WorkspaceMode.Draw ? 6 : 0, mode == WorkspaceMode.Animate ? 6 : 0, mode == WorkspaceMode.Animate ? 6 : 0, mode == WorkspaceMode.Draw ? 6 : 0)
            };
            ToolTip.SetTip(button, mode switch
            {
                WorkspaceMode.Draw => "Draw: shapes, strokes and how they look",
                WorkspaceMode.Rig => "Rig: parts, parents, joints, swap drawings and characters",
                _ => "Animate: the playhead, keys and easing"
            });
            button.Click += (_, _) =>
            {
                SetWorkspace(mode);
                foreach (var (other, toggle) in modes) toggle.IsChecked = other == mode;
            };
            modes[mode] = button;
            panel.Children.Add(button);
        }
        workspaceButtons = modes;
        return panel;
    }

    private Dictionary<WorkspaceMode, ToggleButton> workspaceButtons = new();

    /// <summary>Switches workspace: the options bar shows that job's controls and the matching panel comes to the front.</summary>
    public void SetWorkspace(WorkspaceMode mode)
    {
        optionsBar.Workspace = mode;
        if (mode == WorkspaceMode.Rig) dock.ShowParts(); else dock.ShowLayers();
        foreach (var (other, toggle) in workspaceButtons) toggle.IsChecked = other == mode;
    }
}
