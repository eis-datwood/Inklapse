

namespace Inklapse.Core.Tests;

internal static class TestProjects
{
    public static ProjectFile Blank(int frames = 1) =>
        new(1, 1280, 720, 3, Enumerable.Range(0, frames).Select(_ => Array.Empty<InkPoint[]>()).ToArray());

    public static InkPoint[] Stroke(params (double X, double Y)[] points) => points.Select(p => new InkPoint(p.X, p.Y)).ToArray();

    /// <summary>A minimal valid PNG header (signature + IHDR) for the given size; enough for validation, not decodable.</summary>
    public static byte[] PngHeaderBytes(int width, int height)
    {
        var bytes = new byte[33];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.CopyTo(bytes, 0);
        bytes[11] = 13;
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)width);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), (uint)height);
        return bytes;
    }

    public static CanvasObject Text(Guid? id = null, double x = 10, double y = 10) =>
        new(id ?? Guid.NewGuid(), ObjectKinds.Text, x, y, 100, 40, Text: "Hi");
}
