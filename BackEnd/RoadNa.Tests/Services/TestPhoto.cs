using System.Buffers.Binary;
using System.Text;

namespace RoadNa.Tests.Services;

/// <summary>Small photos made of the same parts as real ones.</summary>
public static class TestPhoto
{
    public static readonly byte[] Scan = [1, 2, 0xFF, 0, 3, 0xFF, 0xD0, 4, 5];

    public static byte[] Part(byte marker, params byte[] facts) => [0xFF, marker, (byte)((facts.Length + 2) >> 8), (byte)(facts.Length + 2), .. facts];
    public static byte[] Jpeg(params byte[][] parts) => [0xFF, 0xD8, .. parts.SelectMany(p => p), .. Part(0xDB, 9, 9), .. Part(0xDA, 7), .. Scan, 0xFF, 0xD9];

    public static byte[] Chunk(string name, params byte[] facts)
    {
        var size = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(size, facts.Length);
        return [.. size, .. Encoding.ASCII.GetBytes(name), .. facts, 1, 2, 3, 4];
    }
    public static byte[] Png(params byte[][] chunks) => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", 1), .. chunks.SelectMany(c => c), .. Chunk("IDAT", 5, 6), .. Chunk("IEND")];

    /// <summary>The names of photo files a new vehicle needs. The files themselves are not there.</summary>
    public static RoadNa.Web.Services.Fleet.VehicleFiles Files() => new([$"{Guid.NewGuid():N}.jpg"], $"{Guid.NewGuid():N}.jpg");

    public static bool Has(byte[] photo, string words) => photo.AsSpan().IndexOf(Encoding.ASCII.GetBytes(words)) >= 0;
}
