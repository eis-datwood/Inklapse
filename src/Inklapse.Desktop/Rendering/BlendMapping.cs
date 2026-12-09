using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Inklapse.Desktop.Rendering;

/// <summary>Turns a layer's stored blend mode name into the matching Skia (export) and Avalonia (canvas) blend mode.</summary>
public static class BlendMapping
{
    public static SKBlendMode ToSkia(string name) => name switch
    {
        "Multiply" => SKBlendMode.Multiply,
        "Screen" => SKBlendMode.Screen,
        "Overlay" => SKBlendMode.Overlay,
        "Darken" => SKBlendMode.Darken,
        "Lighten" => SKBlendMode.Lighten,
        "ColorDodge" => SKBlendMode.ColorDodge,
        "ColorBurn" => SKBlendMode.ColorBurn,
        "SoftLight" => SKBlendMode.SoftLight,
        "HardLight" => SKBlendMode.HardLight,
        "Difference" => SKBlendMode.Difference,
        "Exclusion" => SKBlendMode.Exclusion,
        _ => SKBlendMode.SrcOver
    };

    public static BitmapBlendingMode ToAvalonia(string name) => name switch
    {
        "Multiply" => BitmapBlendingMode.Multiply,
        "Screen" => BitmapBlendingMode.Screen,
        "Overlay" => BitmapBlendingMode.Overlay,
        "Darken" => BitmapBlendingMode.Darken,
        "Lighten" => BitmapBlendingMode.Lighten,
        "ColorDodge" => BitmapBlendingMode.ColorDodge,
        "ColorBurn" => BitmapBlendingMode.ColorBurn,
        "SoftLight" => BitmapBlendingMode.SoftLight,
        "HardLight" => BitmapBlendingMode.HardLight,
        "Difference" => BitmapBlendingMode.Difference,
        "Exclusion" => BitmapBlendingMode.Exclusion,
        _ => BitmapBlendingMode.SourceOver
    };
}
