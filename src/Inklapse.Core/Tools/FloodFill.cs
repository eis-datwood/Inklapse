namespace Inklapse.Core.Tools;

/// <summary>The area a flood fill covers: a mask cropped to its bounding box, with the box's position on the page.</summary>
public sealed record FillRegion(bool[] Mask, int X, int Y, int Width, int Height);

/// <summary>
/// Paint-bucket flood fill over a boolean "line" mask. Optionally treats small gaps in an outline as closed, and grows the result
/// slightly under the lines so no light halo is left along anti-aliased edges. UI-free so it can be tested.
/// </summary>
public static class FloodFill
{
    /// <summary>Extra pixels the fill is grown under the lines, hiding the soft edge of strokes drawn on top of it.</summary>
    public const int Overlap = 2;

    /// <summary>
    /// Fills the open area around <paramref name="startX"/>,<paramref name="startY"/>. Returns null when the start is on a line
    /// (or within <paramref name="gapClosing"/> pixels of one).
    /// </summary>
    public static FillRegion? Fill(bool[] lines, int width, int height, int startX, int startY, int gapClosing = 0)
    {
        if (lines.Length != width * height) throw new ArgumentException("The mask does not match the size.", nameof(lines));
        if (startX < 0 || startY < 0 || startX >= width || startY >= height) return null;
        var barrier = gapClosing > 0 ? Dilate(lines, width, height, gapClosing) : lines;
        if (barrier[startY * width + startX]) return null;

        var filled = Flood(barrier, width, height, startX, startY);
        var grown = Dilate(filled, width, height, gapClosing + Overlap);
        return Crop(grown, width, height);
    }

    private static bool[] Flood(bool[] barrier, int width, int height, int startX, int startY)
    {
        var filled = new bool[barrier.Length];
        var queue = new Queue<int>();
        filled[startY * width + startX] = true;
        queue.Enqueue(startY * width + startX);
        while (queue.Count > 0)
        {
            var index = queue.Dequeue();
            var x = index % width;
            var y = index / width;
            if (x > 0) Visit(index - 1);
            if (x < width - 1) Visit(index + 1);
            if (y > 0) Visit(index - width);
            if (y < height - 1) Visit(index + width);
        }
        return filled;

        void Visit(int next)
        {
            if (filled[next] || barrier[next]) return;
            filled[next] = true;
            queue.Enqueue(next);
        }
    }

    /// <summary>Grows every set pixel by <paramref name="radius"/> pixels in a square (two cheap one-direction passes).</summary>
    public static bool[] Dilate(bool[] mask, int width, int height, int radius)
    {
        if (radius <= 0) return mask;
        var horizontal = new bool[mask.Length];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (mask[y * width + x])
                    for (var dx = Math.Max(0, x - radius); dx <= Math.Min(width - 1, x + radius); dx++) horizontal[y * width + dx] = true;
        var result = new bool[mask.Length];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (horizontal[y * width + x])
                    for (var dy = Math.Max(0, y - radius); dy <= Math.Min(height - 1, y + radius); dy++) result[dy * width + x] = true;
        return result;
    }

    private static FillRegion? Crop(bool[] mask, int width, int height)
    {
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (!mask[y * width + x]) continue;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
            }
        if (maxX < 0) return null;
        var cropWidth = maxX - minX + 1;
        var cropHeight = maxY - minY + 1;
        var cropped = new bool[cropWidth * cropHeight];
        for (var y = 0; y < cropHeight; y++)
            Array.Copy(mask, (minY + y) * width + minX, cropped, y * cropWidth, cropWidth);
        return new FillRegion(cropped, minX, minY, cropWidth, cropHeight);
    }
}
