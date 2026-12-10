using System.Globalization;

namespace Inklapse.Core.Tools;

/// <summary>
/// Where each piece of a text object goes, shared by the screen, the timeline and the video export so they agree. Horizontal text runs in
/// lines down the box; vertical text stacks each character upright in columns that run from the box's right edge to the left, as Photoshop's
/// Vertical Type does.
/// </summary>
public static class TextLayout
{
    public const double LineHeight = 1.2;
    public const double VerticalAdvance = 1.1;

    /// <summary>One line per entry: its text and the top of the line.</summary>
    public static IEnumerable<(string Text, double Top)> Lines(string? text, double top, double fontSize)
    {
        var y = top;
        foreach (var line in (text ?? "").Split('\n'))
        {
            yield return (line.TrimEnd('\r'), y);
            y += fontSize * LineHeight;
        }
    }

    /// <summary>One entry per character of vertical text: the character, the centre of its column and the top of its cell.</summary>
    public static IEnumerable<(string Glyph, double CentreX, double Top)> VerticalGlyphs(string? text, double right, double top, double fontSize)
    {
        var column = 0;
        foreach (var line in (text ?? "").Split('\n'))
        {
            var centre = right - (column + 0.5) * fontSize * LineHeight;
            var y = top;
            var elements = StringInfo.GetTextElementEnumerator(line.TrimEnd('\r'));
            while (elements.MoveNext())
            {
                yield return (elements.GetTextElement(), centre, y);
                y += fontSize * VerticalAdvance;
            }
            column++;
        }
    }
}
