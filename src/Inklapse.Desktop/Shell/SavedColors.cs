using System.Text.Json;

namespace Inklapse.Desktop.Shell;

internal static class SavedColors
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "colors.json");

    public static List<string> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new();
            return (JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FilePath)) ?? new())
                .Where(color => System.Text.RegularExpressions.Regex.IsMatch(color, "^#[0-9A-Fa-f]{6}$"))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(32).ToList();
        }
        catch (Exception) { return new(); }
    }

    public static void Save(IReadOnlyList<string> colors)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(colors));
        File.Move(temp, FilePath, true);
    }
}
