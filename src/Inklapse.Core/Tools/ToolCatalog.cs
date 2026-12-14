namespace Inklapse.Core.Tools;

public enum DrawingTool
{
    Select, Marquee, Pencil, Eraser, Gradient, Text, Rectangle, Ellipse, Line,
    HardPencil, RoundedRectangle, Polygon, EllipticalMarquee,
    Star, Eyedropper, Hand, Zoom, PaintBucket, ColorReplacement, MixerBrush, BackgroundEraser, MagicEraser,
    VerticalText, VerticalTextMask, TextMask, Pen, NodeEdit
}

/// <summary>Display data for one tool. <c>Shortcut</c> is the single key that selects it, or empty when it has none.</summary>
public sealed record ToolInfo(DrawingTool Tool, string FlyoutName, string OptionsBarName, string Shortcut);

/// <summary>
/// The toolbox layout: which tools get a slot, which tools hide behind a slot's flyout, and their names and shortcuts.
/// A "group" is the tool that owns the slot; every other tool in the group is a hidden variant.
/// </summary>
public static class ToolCatalog
{
    private static readonly ToolInfo[] All =
    {
        new(DrawingTool.Select, "Move Tool", "Move Tool", "V"),
        new(DrawingTool.Marquee, "Rectangular Marquee Tool", "Rectangular Marquee", "M"),
        new(DrawingTool.EllipticalMarquee, "Elliptical Marquee Tool", "Elliptical Marquee", "M"),
        new(DrawingTool.Pencil, "Brush Tool", "Brush Tool", "B"),
        new(DrawingTool.HardPencil, "Pencil Tool", "Pencil Tool", "B"),
        new(DrawingTool.ColorReplacement, "Color Replacement Tool", "Color Replacement Tool", "B"),
        new(DrawingTool.MixerBrush, "Mixer Brush Tool", "Mixer Brush Tool", "B"),
        new(DrawingTool.Eraser, "Eraser Tool", "Eraser Tool", "E"),
        new(DrawingTool.BackgroundEraser, "Background Eraser Tool", "Background Eraser Tool", "E"),
        new(DrawingTool.MagicEraser, "Magic Eraser Tool", "Magic Eraser Tool", "E"),
        new(DrawingTool.Gradient, "Gradient Tool", "Gradient Tool", "G"),
        new(DrawingTool.PaintBucket, "Paint Bucket Tool", "Paint Bucket Tool", "G"),
        new(DrawingTool.Text, "Horizontal Type Tool", "Horizontal Type Tool", "T"),
        new(DrawingTool.VerticalText, "Vertical Type Tool", "Vertical Type Tool", "T"),
        new(DrawingTool.VerticalTextMask, "Vertical Type Mask Tool", "Vertical Type Mask Tool", "T"),
        new(DrawingTool.TextMask, "Horizontal Type Mask Tool", "Horizontal Type Mask Tool", "T"),
        new(DrawingTool.Rectangle, "Rectangle Tool", "Rectangle Tool", "U"),
        new(DrawingTool.RoundedRectangle, "Rounded Rectangle Tool", "Rounded Rectangle Tool", "U"),
        new(DrawingTool.Ellipse, "Ellipse Tool", "Ellipse Tool", "U"),
        new(DrawingTool.Polygon, "Polygon Tool", "Polygon Tool", "U"),
        new(DrawingTool.Line, "Line Tool", "Line Tool", "U"),
        new(DrawingTool.Star, "Custom Shape Tool", "Custom Shape Tool", "U"),
        new(DrawingTool.Pen, "Pen Tool", "Pen Tool", "P"),
        new(DrawingTool.NodeEdit, "Direct Selection Tool", "Direct Selection Tool", "A"),
        new(DrawingTool.Eyedropper, "Eyedropper Tool", "Eyedropper Tool", "I"),
        new(DrawingTool.Hand, "Hand Tool", "Hand Tool", "H"),
        new(DrawingTool.Zoom, "Zoom Tool", "Zoom Tool", "Z"),
    };

    /// <summary>The tool that owns the toolbox slot this tool lives in.</summary>
    public static DrawingTool GroupOf(DrawingTool tool) => tool switch
    {
        DrawingTool.EllipticalMarquee => DrawingTool.Marquee,
        DrawingTool.HardPencil or DrawingTool.ColorReplacement or DrawingTool.MixerBrush => DrawingTool.Pencil,
        DrawingTool.PaintBucket => DrawingTool.Gradient,
        DrawingTool.VerticalText or DrawingTool.VerticalTextMask or DrawingTool.TextMask => DrawingTool.Text,
        DrawingTool.BackgroundEraser or DrawingTool.MagicEraser => DrawingTool.Eraser,
        DrawingTool.RoundedRectangle or DrawingTool.Ellipse or DrawingTool.Polygon or DrawingTool.Line or DrawingTool.Star => DrawingTool.Rectangle,
        _ => tool
    };

    /// <summary>The tools that get a toolbox slot, in toolbox order.</summary>
    public static IReadOnlyList<DrawingTool> Slots { get; } = Enum.GetValues<DrawingTool>().Where(tool => GroupOf(tool) == tool).ToArray();

    /// <summary>Every tool that shares a slot, the slot owner first. A single entry means the slot has no flyout.</summary>
    public static IReadOnlyList<ToolInfo> Variants(DrawingTool group) => All.Where(info => GroupOf(info.Tool) == group).ToArray();

    public static bool HasFlyout(DrawingTool group) => Variants(group).Count > 1;

    public static ToolInfo Info(DrawingTool tool) => All.First(info => info.Tool == tool);

    /// <summary>The slot owner selected by a shortcut letter such as 'B', or null when no tool uses that letter.</summary>
    public static DrawingTool? FromShortcut(char key)
    {
        var letter = char.ToUpperInvariant(key).ToString();
        return Slots.Select(Info).FirstOrDefault(info => info.Shortcut == letter)?.Tool;
    }
}
