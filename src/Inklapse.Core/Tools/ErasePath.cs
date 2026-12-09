using System.Globalization;
using System.Text;

namespace Inklapse.Core.Tools;

/// <summary>
/// The path of one eraser drag, stored in a project as text ("x,y;x,y;..."). Parsing is strict so damaged files are rejected,
/// and it never returns more than <see cref="MaxPoints"/> points.
/// </summary>
public static class ErasePath
{
    public const int MaxPoints = 20_000;

    public static string Encode(IEnumerable<(double X, double Y)> points) =>
        string.Join(';', points.Select(p => $"{p.X.ToString("0.#", CultureInfo.InvariantCulture)},{p.Y.ToString("0.#", CultureInfo.InvariantCulture)}"));

    /// <summary>Returns the points, or null when the text is missing, malformed, empty or too long.</summary>
    public static (double X, double Y)[]? Parse(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > MaxPoints * 20) return null;
        var parts = text.Split(';');
        if (parts.Length > MaxPoints) return null;
        var points = new (double X, double Y)[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var pair = parts[i].Split(',');
            if (pair.Length != 2 ||
                !double.TryParse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
                !double.IsFinite(x) || !double.IsFinite(y))
                return null;
            points[i] = (x, y);
        }
        return points;
    }

    /// <summary>How many strokes of its layer an erase applies to, kept within what the layer actually holds.</summary>
    public static int StrokesAffected(int eraseAfterStrokes, int strokeCount) => Math.Clamp(eraseAfterStrokes, 0, strokeCount);
}
