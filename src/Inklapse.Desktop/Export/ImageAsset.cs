using SkiaSharp;

namespace Inklapse.Desktop.Export;

public static class ImageAsset
{
    public static (byte[] Png, int Width, int Height) Normalize(byte[] bytes)
    {
        if (bytes.Length is < 8 or > 32_000_000) throw new InvalidDataException("Image must be smaller than 32 MB.");
        using var source = new MemoryStream(bytes);
        using var codec = SKCodec.Create(source) ?? throw new InvalidDataException("This image format is not supported.");
        var info = codec.Info;
        if (info.Width is < 1 or > 8192 || info.Height is < 1 or > 8192 || (long)info.Width * info.Height > 32_000_000)
            throw new InvalidDataException("Image dimensions are too large.");
        using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException("Could not decode the image.");
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var png = data.ToArray();
        if (png.Length > 16_000_000) throw new InvalidDataException("Embedded image exceeds 16 MB after conversion to PNG.");
        return (png, bitmap.Width, bitmap.Height);
    }
}
