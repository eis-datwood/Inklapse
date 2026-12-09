namespace Inklapse.Core.Brushes;

/// <summary>Range checks for brush settings read from a project file. A null value means "plain pen" and is valid.</summary>
public static class BrushOptionsValidator
{
    public static bool IsValid(BrushOptions? o) => o == null || (AllFinite(o) && ShapeInRange(o) && DynamicsInRange(o) && TextureInRange(o) && DualBrushInRange(o));

    private static bool AllFinite(BrushOptions o) =>
        new[]
        {
            o.Angle, o.Roundness, o.Spacing, o.SizeJitter, o.MinDiameter, o.AngleJitter, o.RoundnessJitter, o.Scatter, o.HueJitter,
            o.OpacityJitter, o.Smoothing, o.TextureDepth, o.TextureScale, o.NoiseAmount, o.DualSize, o.DualSpacing, o.DualScatter
        }.All(double.IsFinite);

    private static bool ShapeInRange(BrushOptions o) =>
        o.Roundness is >= 0.05 and <= 1 && o.Spacing is >= 0.02 and <= 2 && o.Angle is >= -360 and <= 360 && BrushCatalog.Tips.Contains(o.Tip);

    private static bool DynamicsInRange(BrushOptions o) =>
        o.Count is >= 1 and <= 16 && o.SizeJitter is >= 0 and <= 1 && o.MinDiameter is >= 0 and <= 1 && o.AngleJitter is >= 0 and <= 1 &&
        o.RoundnessJitter is >= 0 and <= 1 && o.Scatter is >= 0 and <= 10 && o.HueJitter is >= 0 and <= 1 &&
        o.OpacityJitter is >= 0 and <= 1 && o.Smoothing is >= 0 and <= 1;

    private static bool TextureInRange(BrushOptions o) =>
        BrushCatalog.Patterns.Contains(o.TexturePattern) && o.NoiseAmount is >= 0 and <= 1 && o.TextureDepth is >= 0 and <= 1 && o.TextureScale is >= 2 and <= 200;

    private static bool DualBrushInRange(BrushOptions o) =>
        o.DualSize is >= 0.05 and <= 2 && o.DualSpacing is >= 0.02 and <= 4 && o.DualScatter is >= 0 and <= 10 && o.DualCount is >= 1 and <= 8;
}
