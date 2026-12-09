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
    private const double HistoryProportion = 0.17;
    private const double TimelineProportion = 0.26;
    private const double ToolboxMinWidth = 44;
    private const double ToolboxMaxWidth = 56;

    private readonly InklapseDockFactory factory;
    private readonly Tool toolbox;
    private readonly Document editor;
    private readonly Tool history;
    private readonly Tool timeline;
    private readonly ToolDock toolsDock;
    private readonly DocumentDock editorDock;
    private readonly ToolDock historyDock;
    private readonly ToolDock timelineDock;
    private readonly ProportionalDock editorRow;
    private readonly ProportionalDock layout;
    private readonly Dock.Model.Controls.IRootDock root;
    private bool historyWasHidden;
    private bool timelineWasHidden;

    public DockWorkspace(Func<Avalonia.PixelPoint> windowPosition, Control tools, Control canvasArea, Control historyContent, Control timelineContent)
    {
        factory = new InklapseDockFactory(windowPosition);
        factory.HostWindowLocator = new Dictionary<string, Func<IHostWindow?>> { [nameof(IDockWindow)] = NewHostWindow };
        factory.DefaultHostWindowLocator = NewHostWindow;

        toolbox = new Tool { Id = "InklapseTools", Title = "Tools", Content = tools, CanClose = false, CanPin = false, CanDockAsDocument = false };
        editor = new Document { Id = "InklapseEditor", Title = "Canvas", Content = canvasArea, CanClose = false };
        history = new Tool { Id = "InklapseHistory", Title = "History", Content = historyContent, CanClose = false, CanPin = true };
        timeline = new Tool { Id = "InklapseTimeline", Title = "Timeline", Content = timelineContent, CanClose = false, CanPin = true };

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
            Id = "HistoryDock", Alignment = Alignment.Right, Proportion = HistoryProportion, MinWidth = 180, IsCollapsable = true,
            VisibleDockables = factory.CreateList<IDockable>(history), ActiveDockable = history
        };
        timelineDock = new ToolDock
        {
            Id = "TimelineDock", Alignment = Alignment.Bottom, Proportion = TimelineProportion, MinHeight = 150, IsCollapsable = true,
            VisibleDockables = factory.CreateList<IDockable>(timeline), ActiveDockable = timeline
        };
        editorRow = new ProportionalDock { Orientation = Orientation.Horizontal, VisibleDockables = EditorRowChildren() };
        layout = new ProportionalDock { Orientation = Orientation.Vertical, VisibleDockables = LayoutChildren() };
        root = factory.CreateRootDock();
        root.VisibleDockables = factory.CreateList<IDockable>(layout);
        root.DefaultDockable = layout;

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

    public void ToggleHistory()
    {
        if (IsHidden(history)) factory.RestoreDockable(history);
        else factory.HideDockable(history);
    }

    /// <summary>Hides history and timeline (remembering which were already hidden) for focused editing.</summary>
    public void HidePanelsForFocus()
    {
        historyWasHidden = IsHidden(history);
        timelineWasHidden = IsHidden(timeline);
        if (!historyWasHidden) factory.HideDockable(history);
        if (!timelineWasHidden) factory.HideDockable(timeline);
    }

    public void RestorePanelsAfterFocus()
    {
        if (!historyWasHidden) factory.RestoreDockable(history);
        if (!timelineWasHidden) factory.RestoreDockable(timeline);
    }

    /// <summary>Brings every panel back to its home dock, closes floating windows and restores the default proportions.</summary>
    public void ResetLayout()
    {
        ReturnToHome(toolbox, toolsDock);
        ReturnToHome(editor, editorDock);
        ReturnToHome(history, historyDock);
        ReturnToHome(timeline, timelineDock);
        foreach (var floating in root.Windows?.ToArray() ?? []) factory.CloseWindow(floating);
        toolsDock.Proportion = ToolboxProportion;
        historyDock.Proportion = HistoryProportion;
        timelineDock.Proportion = TimelineProportion;
        editorRow.VisibleDockables = EditorRowChildren();
        layout.VisibleDockables = LayoutChildren();
        root.VisibleDockables = factory.CreateList<IDockable>(layout);
        View.Layout = null;
        factory.InitLayout(root);
        View.Layout = root;
    }

    private IList<IDockable> EditorRowChildren() =>
        factory.CreateList<IDockable>(toolsDock, new ProportionalDockSplitter(), editorDock, new ProportionalDockSplitter(), historyDock);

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
            if (host.Window?.Title?.Contains("Tools") != true) return;
            host.CanResize = false;
            host.WindowDecorations = WindowDecorations.None;
            host.Padding = new Avalonia.Thickness(0);
            host.SizeToContent = SizeToContent.WidthAndHeight;
        };
        return host;
    }
}
