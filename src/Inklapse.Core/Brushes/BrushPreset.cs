namespace Inklapse.Core.Brushes;

/// <summary>A named combination of size (px), opacity (%) and hardness (%).</summary>
public sealed record BrushPreset(string Name, decimal Size, decimal OpacityPercent, decimal HardnessPercent)
{
    public static IReadOnlyList<BrushPreset> Defaults { get; } = new[]
    {
        new BrushPreset("Fine liner", 3, 100, 100),
        new BrushPreset("Hard round", 8, 100, 100),
        new BrushPreset("Soft round", 18, 100, 25),
        new BrushPreset("Marker", 18, 45, 100),
        new BrushPreset("Broad stroke", 32, 100, 100),
    };
}
