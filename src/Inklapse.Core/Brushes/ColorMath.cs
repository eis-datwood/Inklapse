namespace Inklapse.Core.Brushes;

public static class ColorMath
{
    /// <summary>Rotates a colour's hue by <paramref name="degrees"/>, keeping saturation and value.</summary>
    public static (byte R, byte G, byte B) ShiftHue((byte R, byte G, byte B) color, double degrees)
    {
        var (hue, saturation, value) = ToHsv(color);
        return FromHsv(((hue + degrees) % 360 + 360) % 360, saturation, value);
    }

    public static (double H, double S, double V) ToHsv((byte R, byte G, byte B) color)
    {
        double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var delta = max - Math.Min(r, Math.Min(g, b));
        double hue;
        if (delta == 0) hue = 0;
        else if (max == r) hue = 60 * (((g - b) / delta % 6 + 6) % 6);
        else if (max == g) hue = 60 * ((b - r) / delta + 2);
        else hue = 60 * ((r - g) / delta + 4);
        return (hue, max == 0 ? 0 : delta / max, max);
    }

    public static (byte R, byte G, byte B) FromHsv(double hue, double saturation, double value)
    {
        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = value - chroma;
        var (r, g, b) = (int)(hue / 60) switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };
        return (ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    private static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * 255);
}
