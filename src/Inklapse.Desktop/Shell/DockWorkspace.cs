using Avalonia.Controls;
using Avalonia.Media;
using Dock.Avalonia.Controls;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Core;
using Orientation = Dock.Model.Core.Orientation;

namespace Inklapse.Desktop.Shell;

/// <summary>
/// The dockable panel layout: toolbox on the left, canvas in the middle, history on the right, timeline underneath.
/// Panels can float, pin to the side, or be hidden; <see cref="ResetLayout"/> puts everything back.
/// </summary>
internal sealed class DockWorkspace
{
    private const double ToolboxProportion = 0.045;
    private const double HistoryProportion = 0.23;
    private const double TimelineProportion = 0.26;
    private const double ToolboxMinWidth = 44;
    private const double ToolboxMaxWidth = 56;
    // The Brush panel reflows below ~560 px wide, but its slider rows still need about this much room.
    private const double BrushMinWidth = 320;
    private const double BrushMinHeight = 380;
    private const double BrushWindowWidth = 680;
    private const double BrushWindowHeight = 720;
    private const double HistoryMinWidth = 260;
    private const double TimelineMinHeight = 150;

    private readonly InklapseDockFactory factory;
    private readonly Tool toolbox;
    private readonly Document editor;
    private readonly Tool layers;
    private readonly Tool history;
    private readonly Tool parts;
    private readonly Tool characters;
    private readonly Tool properties;
    private readonly ToolDock propertiesDock;
    private readonly ProportionalDock rightColumn;
    private readonly Tool timeline;
    private readonly Tool brush;
    private readonly ToolDock toolsDock;
    private readonly DocumentDock editorDock;
    private readonly ToolDock historyDock;
    private readonly ToolDock timelineDock;
    private readonly ProportionalDock editorRow;
    private readonly ProportionalDock layout;
    private readonly Dock.Model.Controls.IRootDock root;
    private bool layersWasHidden;
    private bool historyWasHidden;
    private bool timelineWasHidden;

    public DockWorkspace(Func<WindowFrame> windowFrame, Control tools, Control canvasArea, Control layersContent, Control partsContent, Control charactersContent, Control propertiesContent, Control historyContent, Control timelineContent)
    {
        factory = new InklapseDockFactory(windowFrame);
        factory.HostWindowLocator = new Dictionary<string, Func<IHostWindow?>> { [nameof(IDockWindow)] = NewHostWindow };
        factory.DefaultHostWindowLocator = NewHostWindow;

        toolbox = new Tool { Id = "InklapseTools", Title = "Tools", Content = tools, CanClose = false, CanPin = false, CanDockAsDocument = false };
        // The toolbox is a tall, narrow strip, so it only makes sense down a side. Docked along the top or bottom it filled the whole width.
        toolbox.AllowedDockOperations = DockOperationMask.Fill | DockOperationMask.Left | DockOperationMask.Right | DockOperationMask.Window;
        editor = new Document { Id = "InklapseEditor", Title = "Canvas", Content = canvasArea, CanClose = false };
        layers = new Tool { Id = "InklapseLayers", Title = "Layers", Content = layersContent, CanClose = false, CanPin = true };
        properties = new Tool { Id = "InklapseProperties", Title = "Properties", Content = propertiesContent, CanClose = false, CanPin = true };
        characters = new Tool { Id = "InklapseCharacters", Title = "Characters", Content = charactersContent, CanClose = false, CanPin = true };
        parts = new Tool { Id = "InklapseParts", Title = "Parts", Content = partsContent, CanClose = false, CanPin = true };
        history = new Tool { Id = "InklapseHistory", Title = "History", Content = historyContent, CanClose = false, CanPin = true };
        timeline = new Tool { Id = "InklapseTimeline", Title = "Timeline", Content = timelineContent, CanClose = false, CanPin = true };

        brush = new Tool { Id = "InklapseBrush", Title = "Brush", CanClose = true, CanPin = true, MinWidth = BrushMinWidth, MinHeight = BrushMinHeight };

        toolsDock = new ToolDock
        {
            Id = "ToolsDock", Alignment = Alignment.Left, Proportion = ToolboxProportion, MinWidth = ToolboxMinWidth, MaxWidth = ToolboxMaxWidth,
            IsCollapsable = false, VisibleDockables = factory.CreateList<IDockable>(toolbox), ActiveDockable = toolbox
        };
        editorDock = new DocumentDock
        {
            Id = "EditorDock", CanCreateDocument = false, IsCollapsable = false, Proportion = 0.78,
            VisibleDockables = factory.CreateList<IDockable>(editor), ActiveDockable = editor
        };
        historyDock = new ToolDock
        {
            Id = "HistoryDock", Alignment = Alignment.Right, Proportion = 0.74, MinWidth = HistoryMinWidth, IsCollapsable = true,
            VisibleDockables = factory.CreateList<IDockable>(layers, parts, characters, history), ActiveDockable = layers
        };
        propertiesDock = new ToolDock
        {
            Id = "PropertiesDock", Alignment = Alignment.Right, Proportion = 0.26, MinWidth = HistoryMinWidth, MinHeight = 140, IsCollapsable = true,
            VisibleDockables = factory.CreateList<IDockable>(properties), ActiveDockable = properties
        };
        timelineDock = new ToolDock
        {
            Id = "TimelineDock", Alignment = Alignment.Bottom, Proportion = TimelineProportion, MinHeight = TimelineMinHeight, IsCollapsable = true,
            VisibleDockables = factory.CreateList<IDockable>(timeline), ActiveDockable = timeline
        };
        rightColumn = new ProportionalDock { Orientation = Orientation.Vertical, Proportion = HistoryProportion, VisibleDockables = RightColumnChildren() };
        editorRow = new ProportionalDock { Orientation = Orientation.Horizontal, VisibleDockables = EditorRowChildren() };
        layout = new ProportionalDock { Orientation = Orientation.Vertical, VisibleDockables = LayoutChildren() };
        root = factory.CreateRootDock();
        root.VisibleDockables = factory.CreateList<IDockable>(layout);
        root.DefaultDockable = layout;

        factory.DockableDocked += (_, _) => ApplyBrushMinimums();
        factory.DockableUndocked += (_, _) => ApplyBrushMinimums();
        factory.DockableClosed += (_, _) => ApplyBrushMinimums();

        // A floated-then-redocked toolbox must stay a slim strip.
        factory.DockableDocked += (_, e) =>
        {
            if (e.Dockable != toolbox || toolbox.Owner is not ToolDock dock) return;
            dock.MinWidth = ToolboxMinWidth;
            dock.MaxWidth = ToolboxMaxWidth;
            dock.Proportion = Math.Min(dock.Proportion, ToolboxProportion);
        };
        factory.InitLayout(root);
        View = new DockControl { Factory = factory, Layout = root };
    }

    public DockControl View { get; }

    /// <summary>
    /// Shows the Brush panel with <paramref name="content"/>. The first time (or after it was closed) it opens floating, where it can be
    /// dragged into any dock; otherwise the existing panel is brought back and selected wherever the user left it.
    /// </summary>
    public void ShowBrush(Control content)
    {
        brush.Content = content;
        if (!IsBrushPresent())
        {
            // Closing leaves a stale owner behind, so clear it before adding the panel afresh.
            if (brush.Owner != null) brush.Owner = null;
            factory.AddDockable(historyDock, brush);
            factory.FloatDockable(brush);
            if (root.Windows?.LastOrDefault() is { } floating) factory.Center(floating, BrushWindowWidth, BrushWindowHeight);
            ApplyBrushMinimums();
            return;
        }
        if (IsHidden(brush)) factory.RestoreDockable(brush);
        factory.SetActiveDockable(brush);
    }

    /// <summary>True while the Brush panel is actually inside a dock (docked, floating, pinned or hidden), not merely remembered by it.</summary>
    private bool IsBrushPresent() =>
        IsHidden(brush) || brush.DockingState.HasFlag(DockingWindowState.Pinned) ||
        (brush.Owner is IDock owner && owner.VisibleDockables?.Contains(brush) == true);

    /// <summary>Keeps whichever dock holds the Brush panel from being squeezed below the panel's size, and relaxes the others again.</summary>
    private void ApplyBrushMinimums()
    {
        historyDock.MinWidth = HistoryMinWidth;
        timelineDock.MinHeight = TimelineMinHeight;
        if (brush.Owner is not ToolDock holder) return;
        if (holder.Alignment is Alignment.Top or Alignment.Bottom) holder.MinHeight = Math.Max(holder.MinHeight, BrushMinHeight);
        else holder.MinWidth = Math.Max(holder.MinWidth, BrushMinWidth);
    }

    public void ToggleLayers()
    {
        if (IsHidden(layers)) factory.RestoreDockable(layers);
        else factory.HideDockable(layers);
    }

    /// <summary>Brings the Parts panel to the front (restoring it if it was hidden).</summary>
    public void ShowParts()
    {
        if (IsHidden(parts)) factory.RestoreDockable(parts);
        factory.SetActiveDockable(parts);
    }

    /// <summary>Brings the Characters library panel to the front (restoring it if it was hidden).</summary>
    public void ShowCharacters()
    {
        if (IsHidden(characters)) factory.RestoreDockable(characters);
        factory.SetActiveDockable(characters);
    }

    /// <summary>Brings the Properties panel back if it was closed or hidden.</summary>
    public void ShowProperties()
    {
        if (IsHidden(properties)) factory.RestoreDockable(properties);
        factory.SetActiveDockable(properties);
    }

    public void ShowLayers()
    {
        if (IsHidden(layers)) factory.RestoreDockable(layers);
        factory.SetActiveDockable(layers);
    }

    public void ToggleHistory()
    {
        if (IsHidden(history)) factory.RestoreDockable(history);
        else factory.HideDockable(history);
    }

    /// <summary>Hides history and timeline (remembering which were already hidden) for focused editing.</summary>
    public void HidePanelsForFocus()
    {
        layersWasHidden = IsHidden(layers);
        historyWasHidden = IsHidden(history);
        timelineWasHidden = IsHidden(timeline);
        if (!layersWasHidden) factory.HideDockable(layers);
        if (!historyWasHidden) factory.HideDockable(history);
        if (!timelineWasHidden) factory.HideDockable(timeline);
    }

    public void RestorePanelsAfterFocus()
    {
        if (!layersWasHidden) factory.RestoreDockable(layers);
        if (!historyWasHidden) factory.RestoreDockable(history);
        if (!timelineWasHidden) factory.RestoreDockable(timeline);
    }

    private readonly Dictionary<Tool, bool> hiddenBeforeSimple = new();

    /// <summary>Simple mode: hides every panel beside the canvas (remembering which were already hidden), and brings them back when it ends.</summary>
    public void SetSimple(bool on)
    {
        var panels = new[] { layers, parts, characters, properties, history };
        if (on)
        {
            foreach (var panel in panels)
            {
                hiddenBeforeSimple[panel] = IsHidden(panel);
                if (!IsHidden(panel)) factory.HideDockable(panel);
            }
            return;
        }
        foreach (var panel in panels)
            if (hiddenBeforeSimple.TryGetValue(panel, out var wasHidden) && !wasHidden && IsHidden(panel)) factory.RestoreDockable(panel);
        hiddenBeforeSimple.Clear();
        ShowLayers();
    }

    /// <summary>Brings every panel back to its home dock, closes floating windows and restores the default proportions.</summary>
    public void ResetLayout()
    {
        ReturnToHome(toolbox, toolsDock);
        ReturnToHome(editor, editorDock);
        ReturnToHome(layers, historyDock);
        ReturnToHome(parts, historyDock);
        ReturnToHome(characters, historyDock);
        ReturnToHome(properties, propertiesDock);
        ReturnToHome(history, historyDock);
        ReturnToHome(timeline, timelineDock);
        if (brush.Owner != null) factory.RemoveDockable(brush, collapse: false);
        foreach (var floating in root.Windows?.ToArray() ?? []) factory.CloseWindow(floating);
        toolsDock.Proportion = ToolboxProportion;
        historyDock.Proportion = 0.74;
        propertiesDock.Proportion = 0.26;
        rightColumn.Proportion = HistoryProportion;
        rightColumn.VisibleDockables = RightColumnChildren();
        timelineDock.Proportion = TimelineProportion;
        editorRow.VisibleDockables = EditorRowChildren();
        layout.VisibleDockables = LayoutChildren();
        root.VisibleDockables = factory.CreateList<IDockable>(layout);
        View.Layout = null;
        factory.InitLayout(root);
        View.Layout = root;
    }

    private IList<IDockable> EditorRowChildren() =>
        factory.CreateList<IDockable>(toolsDock, new ProportionalDockSplitter(), editorDock, new ProportionalDockSplitter(), rightColumn);

    private IList<IDockable> RightColumnChildren() =>
        factory.CreateList<IDockable>(historyDock, new ProportionalDockSplitter(), propertiesDock);

    private IList<IDockable> LayoutChildren() =>
        factory.CreateList<IDockable>(editorRow, new ProportionalDockSplitter(), timelineDock);

    private static bool IsHidden(IDockable panel) => panel.DockingState.HasFlag(DockingWindowState.Hidden);

    private void ReturnToHome(IDockable panel, IDock home)
    {
        if (IsHidden(panel)) factory.RestoreDockable(panel);
        if (panel.Owner == home) return;
        if (panel.Owner != null) factory.RemoveDockable(panel, collapse: false);
        factory.AddDockable(home, panel);
        home.ActiveDockable = panel;
    }

    /// <summary>The toolbox floats as a fixed, borderless strip (like Photoshop); other panels keep normal frames.</summary>
    private static IHostWindow NewHostWindow()
    {
        var host = new HostWindow { Background = Brush.Parse("#323232") };
        host.Opened += (_, _) =>
        {
            if (host.Window?.Title?.Contains("Brush") == true)
            {
                host.MinWidth = BrushMinWidth;
                host.MinHeight = BrushMinHeight;
                return;
            }
            if (host.Window?.Title?.Contains("Tools") != true) return;
            host.Classes.Add("floatingToolbox");
            host.CanResize = false;
            host.WindowDecorations = WindowDecorations.None;
            host.Padding = new Avalonia.Thickness(0);
            host.SizeToContent = SizeToContent.WidthAndHeight;
        };
        return host;
    }
}
