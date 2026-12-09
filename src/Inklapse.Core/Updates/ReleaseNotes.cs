using System.Text.RegularExpressions;

namespace Inklapse.Core.Updates;

/// <summary>Turns GitHub release notes (Markdown) into plain text that reads well in a dialog.</summary>
public static partial class ReleaseNotes
{
    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^\s*#{1,6}\s+")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*[-*+]\s+")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankRuns();

    public static string ToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";
        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(PlainLine);
        return BlankRuns().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    private static string PlainLine(string line)
    {
        var text = Heading().Replace(line, "");
        text = Bullet().IsMatch(text) ? "• " + Bullet().Replace(text, "") : text;
        text = Link().Replace(text, "$1");
        return text.Replace("**", "").Replace("__", "").Replace("`", "").TrimEnd();
    }
}
