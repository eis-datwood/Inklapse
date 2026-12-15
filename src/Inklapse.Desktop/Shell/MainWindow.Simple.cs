using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Shell;

/// <summary>
/// Simple mode, for young or new users: a handful of big, obvious tools (brush, eraser, fill, shapes, text, move), no panels beside the canvas,
/// and a timeline with just frames, play and speed. Everything else is one click away again by turning the mode off; the setting is remembered.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>The toolbox slots simple mode keeps. The Fill slot shows the paint bucket.</summary>
    private static readonly DrawingTool[] SimpleTools =
    {
        DrawingTool.Select, DrawingTool.Pencil, DrawingTool.Eraser, DrawingTool.Gradient, DrawingTool.Text, DrawingTool.Rectangle
    };

    private readonly ToggleButton simpleToggle = new()
    {
        Content = "Simple mode", Padding = new Thickness(14, 6), MinHeight = 34, FontSize = 15, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(24, 0, 0, 0)
    };
    private readonly List<Control> advancedTimelineControls = new();
    private readonly List<Control> advancedToolboxControls = new();
    private Control workspaceSwitch = null!;
    private WorkspaceMode workspaceBeforeSimple = WorkspaceMode.Draw;
    private bool simple;

    private void WireSimpleMode()
    {
        ToolTip.SetTip(simpleToggle, "Simple mode: just the basics for quick animations. Turn it off for every tool and panel.");
        simpleToggle.IsCheckedChanged += (_, _) => SetSimpleMode(simpleToggle.IsChecked == true, remember: true);
        // The setting is remembered between runs.
        if (SettingsService.Current.SimpleMode) simpleToggle.IsChecked = true;
    }

    public void ToggleSimpleMode() => simpleToggle.IsChecked = simpleToggle.IsChecked != true;

    /// <summary>Turns simple mode on or off: fewer tools, no side panels, a bare timeline and no Draw / Rig / Animate switch.</summary>
    public void SetSimpleMode(bool on, bool remember)
    {
        if (on == simple) return;
        simple = on;
        if (remember) SettingsService.Update(settings => settings with { SimpleMode = on });
        StopPlayback();

        // Tools: only the basic slots, with the paint bucket as Fill.
        var visible = 0;
        foreach (var (tool, button) in toolButtons)
        {
            var show = !on || SimpleTools.Contains(tool);
            button.IsVisible = show;
            if (show) visible++;
        }
        slotsGrid.Rows = Math.Max(1, visible);
        foreach (var control in advancedToolboxControls) control.IsVisible = !on;
        if (on)
        {
            SelectTool(DrawingTool.PaintBucket);
            SelectTool(DrawingTool.Pencil);
            workspaceBeforeSimple = optionsBar.Workspace;
            SetWorkspace(WorkspaceMode.Draw);
        }
        else SetWorkspace(workspaceBeforeSimple);

        optionsBar.Simple = on;
        UpdateMenuVisibility();
        workspaceSwitch.IsVisible = !on;
        foreach (var control in advancedTimelineControls) control.IsVisible = !on;
        dock.SetSimple(on);
        status.Text = on ? "Simple mode: pick a brush and draw, add a frame for the next picture, then press Play." : "Full mode.";
        canvas.Focus();
    }
}
