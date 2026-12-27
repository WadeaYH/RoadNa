using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Uploads;

/// <summary>
/// The files of personal photos, in their own folder "people" that /uploads/{name} cannot reach. Two small squares for each photo, made by the browser after the crop;
/// the original is never sent. This class only keeps files: Services/Auth/PersonPhotoService decides who may open one.
/// </summary>
public interface IPersonPhotoFiles
{
    Task<Result<string>> SaveAsync(Stream small, Stream large);
    Stream? Open(string key, bool large);
    /// <summary>Moves both files into the "removed" folder, like every other photo somebody took away.</summary>
    void Archive(string? key);
}

public sealed partial class PersonPhotoFiles(IOptions<UploadOptions> options, IHostEnvironment host) : IPersonPhotoFiles
{
    public const int Small = 96, Large = 384;
    public const long MaxUpload = 1_000_000;

    [GeneratedRegex("^[0-9a-f]{32}$")] private static partial Regex ValidKey();

    private string Folder => Path.Combine(Path.IsPathRooted(options.Value.RootPath) ? options.Value.RootPath : Path.Combine(host.ContentRootPath, options.Value.RootPath), "people");
    private string At(string folder, string key, bool large) => Path.Combine(folder, $"{key}-{(large ? Large : Small)}.jpg");

    public async Task<Result<string>> SaveAsync(Stream small, Stream large)
    {
        if (await ReadAsync(small, Small) is not { } one || await ReadAsync(large, Large) is not { } two) return Result<string>.Fail("We could not read that photo. Choose another one.");
        Directory.CreateDirectory(Folder);
        var key = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(At(Folder, key, false), one);
        await File.WriteAllBytesAsync(At(Folder, key, true), two);
        return Result<string>.Ok(key);
    }

    public Stream? Open(string key, bool large) => ValidKey().IsMatch(key) && File.Exists(At(Folder, key, large)) ? File.OpenRead(At(Folder, key, large)) : null;

    public void Archive(string? key)
    {
        if (key is null || !ValidKey().IsMatch(key)) return;
        foreach (var large in new[] { false, true })
            if (File.Exists(At(Folder, key, large))) File.Move(At(Folder, key, large), At(Directory.CreateDirectory(Path.Combine(Folder, "removed")).FullName, key, large), overwrite: true);
    }

    // A square JPG of exactly this size, without hidden facts. Anything else did not come from our page.
    private static async Task<byte[]?> ReadAsync(Stream photo, int side)
    {
        using var buffer = new MemoryStream();
        await photo.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        return bytes is [0xFF, 0xD8, 0xFF, ..] && PhotoCleaner.Clean(bytes, png: false) is { } clean && Size(clean) == (side, side) ? clean : null;
    }

    /// <summary>Width and height from the frame part of a JPG.</summary>
    public static (int Width, int Height)? Size(ReadOnlySpan<byte> jpg)
    {
        for (var at = 2; at + 9 < jpg.Length && jpg[at] == 0xFF; at += 2 + BinaryPrimitives.ReadUInt16BigEndian(jpg[(at + 2)..]))
            if (jpg[at + 1] is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                return (BinaryPrimitives.ReadUInt16BigEndian(jpg[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(jpg[(at + 5)..]));
        return null;
    }
}
