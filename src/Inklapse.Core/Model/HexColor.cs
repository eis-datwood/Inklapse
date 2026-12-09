using System.Text.RegularExpressions;

namespace Inklapse.Core.Model;

/// <summary>"#RRGGBB" colour strings, the only colour format stored in project files.</summary>
public static partial class HexColor
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Pattern();

    public static bool IsValid(string? value) => value != null && Pattern().IsMatch(value);

    public static (byte R, byte G, byte B) Parse(string value)
    {
        if (!IsValid(value)) throw new FormatException($"'{value}' is not a #RRGGBB colour.");
        return (Convert.ToByte(value.Substring(1, 2), 16), Convert.ToByte(value.Substring(3, 2), 16), Convert.ToByte(value.Substring(5, 2), 16));
    }

    public static string Format(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";
}
