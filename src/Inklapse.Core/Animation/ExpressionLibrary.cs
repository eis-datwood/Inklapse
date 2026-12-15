using System.Text.Json;

namespace Inklapse.Core.Animation;

/// <summary>The expressions a user has saved from a face (a look they liked: which drawing each feature shows), kept in a JSON file.</summary>
public static class ExpressionLibrary
{
    public const int MaxExpressions = 200, MaxNameLength = 60, MaxParts = 12;

    public static bool IsValid(Expression expression) =>
        expression?.Parts != null && IsName(expression.Name) && expression.Parts.Length is > 0 and <= MaxParts &&
        expression.Parts.All(part => part?.Prefer != null && IsName(part.Feature) && part.Prefer.Length is > 0 and <= 4 && part.Prefer.All(IsName));

    private static bool IsName(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= MaxNameLength;

    /// <summary>Adds the expression, replacing a saved one with the same name (ignoring case). Returns the new list.</summary>
    public static Expression[] With(IEnumerable<Expression> saved, Expression expression) =>
        saved.Where(item => !item.Name.Equals(expression.Name, StringComparison.OrdinalIgnoreCase)).Append(expression).Take(MaxExpressions).ToArray();

    public static Expression[] Without(IEnumerable<Expression> saved, string name) =>
        saved.Where(item => !item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();

    public static Expression[] Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return Array.Empty<Expression>();
            var items = JsonSerializer.Deserialize<Expression[]>(File.ReadAllText(path));
            return items == null ? Array.Empty<Expression>() : items.Where(IsValid).Take(MaxExpressions).ToArray();
        }
        catch (Exception) { return Array.Empty<Expression>(); }
    }

    public static void Save(string path, IEnumerable<Expression> expressions)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(expressions.Where(IsValid).Take(MaxExpressions).ToArray()));
    }
}
