namespace Inklapse.Core.Brushes;

/// <summary>Photoshop-style brush settings. Each optional group applies only when its flag is on.</summary>
public sealed record BrushOptions(
    // Tip shape
    double Angle = 0, double Roundness = 1, double Spacing = 0.25,
    // Shape dynamics
    bool ShapeDynamics = false, double SizeJitter = 0, double MinDiameter = 0, double AngleJitter = 0,
    double RoundnessJitter = 0, bool FollowDirection = false,
    // Scattering
    bool Scattering = false, double Scatter = 0, int Count = 1,
    // Color dynamics and transfer
    bool ColorDynamics = false, double HueJitter = 0,
    bool Transfer = false, double OpacityJitter = 0,
    double Smoothing = 0,
    string Tip = "Round",
    // Texture
    bool Texture = false, double TextureDepth = 0.5, double TextureScale = 12,
    bool BuildUp = false,
    // Dual brush
    bool DualBrush = false, double DualSize = 0.5, double DualSpacing = 1, double DualScatter = 1, int DualCount = 1,
    string TexturePattern = "Grain", bool TextureInvert = false,
    // Noise
    bool Noise = false, double NoiseAmount = 0.5);

/// <summary>One placed dab of a brush stroke. <c>Shape</c> indexes <see cref="BrushCatalog.Tips"/>.</summary>
public readonly record struct Stamp(double X, double Y, double Diameter, double Angle, double Roundness, double Alpha, byte R, byte G, byte B, byte Shape = 0);
