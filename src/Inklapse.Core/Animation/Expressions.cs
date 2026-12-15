namespace Inklapse.Core.Animation;

/// <summary>One feature's part in an expression: the drawings to look for, best first (no names means the first drawing, the neutral one).</summary>
public sealed record ExpressionPart(string Feature, string[] Prefer);

/// <summary>A named look for the whole face (Happy, Angry...): each feature switches to the first of its preferred drawings that it has.</summary>
public sealed record Expression(string Name, ExpressionPart[] Parts);

/// <summary>The built-in expressions. They match by drawing name, so they work across styles and with drawings you add yourself under the same names.</summary>
public static class Expressions
{
    public static IReadOnlyList<Expression> All { get; } = new[]
    {
        new Expression("Neutral", new[] { new ExpressionPart("Eye", Array.Empty<string>()), new ExpressionPart("Brow", new[] { "Neutral" }), new ExpressionPart("Mouth", new[] { "Neutral", "Smile", "Flat" }) }),
        new Expression("Happy", new[] { new ExpressionPart("Eye", new[] { "Happy" }), new ExpressionPart("Brow", new[] { "Raised", "Neutral" }), new ExpressionPart("Mouth", new[] { "Grin", "Wedge", "Smile" }) }),
        new Expression("Sad", new[] { new ExpressionPart("Eye", new[] { "Sleepy", "Half" }), new ExpressionPart("Brow", new[] { "Worried" }), new ExpressionPart("Mouth", new[] { "Frown", "Wavy" }) }),
        new Expression("Angry", new[] { new ExpressionPart("Eye", new[] { "Determined", "Narrow" }), new ExpressionPart("Brow", new[] { "Angry" }), new ExpressionPart("Mouth", new[] { "Fang", "Grimace", "Teeth", "Frown" }) }),
        new Expression("Surprised", new[] { new ExpressionPart("Eye", new[] { "Surprised", "Wide", "Round" }), new ExpressionPart("Brow", new[] { "Raised" }), new ExpressionPart("Mouth", new[] { "Surprised", "Oh", "Round open", "Shout" }) }),
        new Expression("Sleepy", new[] { new ExpressionPart("Eye", new[] { "Sleepy", "Half", "Closed" }), new ExpressionPart("Brow", new[] { "Flat", "Neutral" }), new ExpressionPart("Mouth", new[] { "Small open", "Flat", "Neutral" }) }),
        new Expression("Smug", new[] { new ExpressionPart("Eye", new[] { "Sleepy", "Half" }), new ExpressionPart("Brow", new[] { "Raised" }), new ExpressionPart("Mouth", new[] { "Smirk", "Smile" }) })
    };

    /// <summary>Drawings a mouth can flap between while talking.</summary>
    public static readonly string[] OpenMouths = { "Open", "Small open", "Round open", "Big open", "Grin", "Oh", "Teeth", "Surprised", "Trapezoid", "Wedge", "Shout" };

    /// <summary>Picks the drawing for an expression part: the first preferred label that matches a drawing exactly, then one that contains it; null when none does.</summary>
    public static string? Choose(IReadOnlyList<string> drawings, string[] prefer)
    {
        if (prefer.Length == 0) return drawings.Count > 0 ? drawings[0] : null;
        foreach (var wanted in prefer)
            if (drawings.FirstOrDefault(d => d.Equals(wanted, StringComparison.OrdinalIgnoreCase)) is { } exact) return exact;
        foreach (var wanted in prefer)
            if (drawings.FirstOrDefault(d => d.Contains(wanted, StringComparison.OrdinalIgnoreCase)) is { } partial) return partial;
        return null;
    }
}
