namespace Inklapse.Core.Brushes;

/// <summary>
/// Tileable procedural alpha masks used for brush texture and noise. A mask value of 255 lets paint through,
/// lower values remove it. Masks are laid over a whole stroke rather than applied per dab.
/// </summary>
public static class TextureMasks
{
    public const int Size = 128;
    private const int MaxCachedMasks = 64;
    private static readonly Dictionary<(string, double, double, bool), byte[]> Cache = new();

    public static byte[] Build(string pattern, double scale, double depth, bool invert)
    {
        var key = (pattern, Math.Round(scale, 1), Math.Round(depth, 2), invert);
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var mask = Render(pattern, scale, depth, invert);
            if (Cache.Count > MaxCachedMasks) Cache.Clear();
            Cache[key] = mask;
            return mask;
        }
    }

    /// <summary>The masks (texture, then noise) that apply to a whole stroke drawn with these options.</summary>
    public static List<byte[]> For(BrushOptions? options)
    {
        var masks = new List<byte[]>();
        if (options == null) return masks;
        if (options.Texture) masks.Add(Build(options.TexturePattern, options.TextureScale, options.TextureDepth, options.TextureInvert));
        if (options.Noise) masks.Add(Build("Grain", 3, options.NoiseAmount, false));
        return masks;
    }

    private static byte[] Render(string pattern, double scale, double depth, bool invert)
    {
        var cells = Math.Max(1, (int)Math.Round(Size / Math.Max(2, scale)));
        var mask = new byte[Size * Size];
        for (var py = 0; py < Size; py++)
            for (var px = 0; px < Size; px++)
            {
                var paint = PaintAmount(pattern, (double)px / Size * cells, (double)py / Size * cells, cells);
                if (invert) paint = 1 - paint;
                mask[py * Size + px] = (byte)Math.Round(255 * (1 - depth * (1 - Math.Clamp(paint, 0, 1))));
            }
        return mask;
    }

    /// <summary>How much paint a pattern leaves at (u, v), 0..1. Coordinates are in pattern cells and wrap every <paramref name="cells"/>.</summary>
    private static double PaintAmount(string pattern, double u, double v, int cells) => pattern switch
    {
        "Canvas" => 0.5 + 0.5 * Math.Sin(u * Math.Tau) * Math.Sin(v * Math.Tau) + 0.15 * (ValueNoise(u * 2, v * 2, cells * 2) - 0.5),
        "Paper" => Math.Clamp((ValueNoise(u * 3, v * 3, cells * 3) * 0.6 + ValueNoise(u, v, cells) * 0.4 - 0.2) * 1.8, 0, 1),
        "Dots" => Math.Clamp(1.6 - 3.2 * Math.Sqrt(Math.Pow(u - Math.Floor(u) - 0.5, 2) + Math.Pow(v - Math.Floor(v) - 0.5, 2)), 0, 1),
        "Hatch" => Math.Clamp(0.5 + 1.5 * Math.Sin((u + v) * Math.Tau), 0, 1),
        _ => Math.Clamp((ValueNoise(u, v, cells) - 0.25) * 2, 0, 1)
    };

    private static double Lattice(int ix, int iy, int period)
    {
        ix = ((ix % period) + period) % period;
        iy = ((iy % period) + period) % period;
        var h = unchecked(ix * 374761393 + iy * 668265263);
        h = unchecked((h ^ (h >> 13)) * 1274126177);
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0;
    }

    /// <summary>Smoothly interpolated lattice noise that tiles with the given period.</summary>
    private static double ValueNoise(double fx, double fy, int period)
    {
        var x0 = (int)Math.Floor(fx);
        var y0 = (int)Math.Floor(fy);
        var tx = SmoothStep(fx - x0);
        var ty = SmoothStep(fy - y0);
        var top = Lattice(x0, y0, period) * (1 - tx) + Lattice(x0 + 1, y0, period) * tx;
        var bottom = Lattice(x0, y0 + 1, period) * (1 - tx) + Lattice(x0 + 1, y0 + 1, period) * tx;
        return top * (1 - ty) + bottom * ty;
    }

    private static double SmoothStep(double t) => t * t * (3 - 2 * t);
}
