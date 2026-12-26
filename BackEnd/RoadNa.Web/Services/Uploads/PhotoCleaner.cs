using System.Buffers.Binary;

namespace RoadNa.Web.Services.Uploads;

/// <summary>
/// Takes the hidden facts out of a photo before it is saved: the place and time it was taken, the phone, the small preview, notes, and anything
/// a phone adds after the end of the picture. The picture itself is copied byte by byte, so its quality stays. Only the turn (which side is up),
/// the colour profile and the size are kept, because without them the picture would look different.
/// </summary>
public static class PhotoCleaner
{
    private static readonly string[] PngParts = ["IHDR", "PLTE", "IDAT", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "sBIT", "bKGD", "pHYs"];

    /// <summary>The same photo without hidden facts, or null when the file is damaged and cannot be read.</summary>
    public static byte[]? Clean(ReadOnlySpan<byte> photo, bool png) => png ? Png(photo) : Jpeg(photo);

    private static byte[]? Jpeg(ReadOnlySpan<byte> photo)
    {
        using var kept = new MemoryStream(photo.Length);
        var (at, turn, picture) = (2, 1, false);
        while (at < photo.Length)
        {
            if (photo[at++] != 0xFF) continue;
            while (at < photo.Length && photo[at] == 0xFF) at++;
            if (at >= photo.Length) break;
            var marker = photo[at++];
            if (marker == 0xD9) break;                                  // the end: what follows is another file inside this one
            if (marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD8)) continue;
            if (at + 2 > photo.Length) break;
            var size = BinaryPrimitives.ReadUInt16BigEndian(photo[at..]);
            if (size < 2 || at + size > photo.Length) { if (picture) break; return null; }
            var part = photo.Slice(at, size);
            var facts = part[2..];
            if (marker == 0xE1 && Turn(facts) is int found) turn = found;
            var keep = marker switch
            {
                0xE0 => facts.StartsWith("JFIF\0"u8),
                0xE2 => facts.StartsWith("ICC_PROFILE\0"u8),
                0xEE => facts.StartsWith("Adobe"u8),
                (>= 0xE1 and <= 0xEF) or 0xFE => false,
                _ => true,
            };
            if (keep) { kept.Write([0xFF, marker]); kept.Write(part); }
            at += size;
            if (marker != 0xDA) continue;

            picture = true;
            var start = at;
            while (at < photo.Length && !(photo[at] == 0xFF && at + 1 < photo.Length && photo[at + 1] is not (0x00 or 0xFF or (>= 0xD0 and <= 0xD7)))) at++;
            kept.Write(photo[start..at]);
        }
        if (!picture) return null;
        return [0xFF, 0xD8, .. TurnPart(turn), .. kept.ToArray(), 0xFF, 0xD9];
    }

    /// <summary>Which side is up (1 to 8), from the Exif part. Null when it does not say.</summary>
    private static int? Turn(ReadOnlySpan<byte> facts)
    {
        if (!facts.StartsWith("Exif\0\0"u8)) return null;
        var tiff = facts[6..];
        if (tiff.Length < 14) return null;
        var little = tiff[0] == (byte)'I';
        var list = Number(tiff, 4, 4, little);
        if (list < 8 || list + 2 > tiff.Length) return null;
        var count = Number(tiff, (int)list, 2, little);
        for (var i = 0; i < count; i++)
        {
            var entry = (int)list + 2 + i * 12;
            if (entry + 12 > tiff.Length) return null;
            if (Number(tiff, entry, 2, little) != 0x0112) continue;
            var turn = Number(tiff, entry + 8, 2, little);
            return turn is >= 1 and <= 8 ? (int)turn : null;
        }
        return null;
    }

    private static long Number(ReadOnlySpan<byte> bytes, int at, int length, bool little)
    {
        var part = bytes.Slice(at, length);
        return length == 2
            ? little ? BinaryPrimitives.ReadUInt16LittleEndian(part) : BinaryPrimitives.ReadUInt16BigEndian(part)
            : little ? BinaryPrimitives.ReadUInt32LittleEndian(part) : BinaryPrimitives.ReadUInt32BigEndian(part);
    }

    // A new Exif part with one fact in it: the turn.
    private static byte[] TurnPart(int turn) => turn == 1 ? [] :
        [0xFF, 0xE1, 0, 34, .. "Exif\0\0MM\0*"u8, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)turn, 0, 0, 0, 0, 0, 0];

    private static byte[]? Png(ReadOnlySpan<byte> photo)
    {
        using var kept = new MemoryStream(photo.Length);
        kept.Write(photo[..8]);
        var (at, picture) = (8, false);
        while (at + 12 <= photo.Length)
        {
            var size = BinaryPrimitives.ReadUInt32BigEndian(photo[at..]);
            if (size > photo.Length - at - 12) break;
            var name = System.Text.Encoding.ASCII.GetString(photo.Slice(at + 4, 4));
            if (at == 8 && name != "IHDR") return null;
            if (name == "IEND") break;
            var part = photo.Slice(at, (int)size + 12);
            if (PngParts.Contains(name)) kept.Write(part);
            picture |= name == "IDAT";
            at += part.Length;
        }
        if (!picture) return null;
        kept.Write([0, 0, 0, 0, .. "IEND"u8, 0xAE, 0x42, 0x60, 0x82]);
        return kept.ToArray();
    }
}
