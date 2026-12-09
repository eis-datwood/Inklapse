namespace Inklapse.Core.Projects;

/// <summary>The ways a layer can combine with what is beneath it. Names are stored in project files.</summary>
public static class BlendModes
{
    public const string Normal = "Normal";

    public static readonly IReadOnlyList<string> All = new[]
    {
        Normal, "Multiply", "Screen", "Overlay", "Darken", "Lighten", "ColorDodge", "ColorBurn", "SoftLight", "HardLight", "Difference", "Exclusion"
    };

    public static bool IsValid(string? name) => name != null && All.Contains(name);

    /// <summary>A readable name, e.g. "ColorDodge" becomes "Color Dodge".</summary>
    public static string Display(string name) => System.Text.RegularExpressions.Regex.Replace(name, "(?<!^)([A-Z])", " $1");
}
