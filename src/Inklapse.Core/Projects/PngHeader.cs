using System.Buffers.Binary;

namespace Inklapse.Core.Projects;

/// <summary>Reads the dimensions out of a PNG header without decoding the image.</summary>
public static class PngHeader
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    public static bool HasSignature(ReadOnlySpan<byte> bytes) => bytes.Length >= Signature.Length && bytes[..Signature.Length].SequenceEqual(Signature);

    public static bool TryReadSize(ReadOnlySpan<byte> bytes, out int width, out int height)
    {
        width = height = 0;
        // Signature (8) + chunk length (4) + "IHDR" (4) + width (4) + height (4).
        if (bytes.Length < 24 || !HasSignature(bytes) || !bytes.Slice(12, 4).SequenceEqual("IHDR"u8)) return false;
        var rawWidth = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16, 4));
        var rawHeight = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(20, 4));
        if (rawWidth > int.MaxValue || rawHeight > int.MaxValue) return false;
        (width, height) = ((int)rawWidth, (int)rawHeight);
        return true;
    }
}
