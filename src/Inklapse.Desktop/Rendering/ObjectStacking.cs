namespace Inklapse.Desktop.Rendering;

/// <summary>
/// Interleaves a layer's objects with its strokes. Objects that sit "above the first N strokes" are drawn between stroke N-1 and N,
/// so a gradient added after some strokes covers them, while strokes drawn later go on top of it.
/// </summary>
public static class ObjectStacking
{
    /// <summary>The distinct stroke counts (above zero) that some object sits after, in order.</summary>
    public static IReadOnlyList<int> Positions(IEnumerable<CanvasObject> items, int strokeCount) =>
        items.Where(item => item.Kind != ObjectKinds.Erase).Select(item => ObjectKinds.StackPosition(item, strokeCount))
            .Where(position => position > 0).Distinct().Order().ToList();

    /// <summary>
    /// Draws strokes <paramref name="start"/> up to <paramref name="end"/>, calling <paramref name="drawObjectsAt"/> after each stroke
    /// count in between (and at <paramref name="end"/>) that has objects. Position 0 is not handled here: draw it before any strokes.
    /// </summary>
    public static void DrawRange(IReadOnlyList<int> positions, int start, int end, Action<int, int> drawStrokes, Action<int> drawObjectsAt)
    {
        var cursor = start;
        foreach (var position in positions.Where(position => position > start && position <= end))
        {
            if (position > cursor) drawStrokes(cursor, position);
            drawObjectsAt(position);
            cursor = position;
        }
        if (cursor < end) drawStrokes(cursor, end);
    }
}
