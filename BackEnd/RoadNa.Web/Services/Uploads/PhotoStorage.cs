using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Uploads;

/// <summary>Keeps photos on disk under UPLOAD_ROOT_PATH. The database stores only the address ("/uploads/{name}").</summary>
public interface IPhotoStorage
{
    /// <summary>Checks the file (type, size, real image bytes), takes out hidden facts such as the place, and saves it under a new random name. Returns the address.</summary>
    Task<Result<string>> SaveAsync(Stream content, string originalName, CancellationToken cancel = default);
    /// <summary>The same photo again under its own new name, for something else that uses it. Null when the file is gone or damaged.</summary>
    Task<string?> CopyAsync(string url, CancellationToken cancel = default);
    /// <summary>Opens a saved photo by the name in its address. Null when the name is not one we made or the file is gone.</summary>
    (Stream Content, string ContentType)? Open(string name);
    /// <summary>True when the file of this address is there.</summary>
    bool Has(string url);
    /// <summary>Removes saved photos (used when a report could not be saved after its photos were).</summary>
    void Delete(IEnumerable<string> urls);
    /// <summary>Moves a photo somebody took away into the "removed" folder. Its address answers "not found" at once; the file can still be found by hand.</summary>
    void Archive(string? url);
}

public sealed class PhotoStorage(IOptions<UploadOptions> options, IHostEnvironment host) : IPhotoStorage
{
    public const string UrlPrefix = "/uploads/";
    public const long MaxUpload = 15_000_000;   // a form with one photo of up to 10 MB, with room for its words
    public const long MaxUploadOfFive = 60_000_000;   // five of them. Both request limits need it: the web server alone stops at 30 million bytes

    // Names we create: 32 hex letters and a known extension. Anything else is refused, so a name can never walk out of the folder.
    private static readonly System.Text.RegularExpressions.Regex ValidName = new(@"^[0-9a-f]{32}\.(jpg|png)$");

    private static readonly byte[] JpegStart = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngStart = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private string Root => Path.IsPathRooted(options.Value.RootPath) ? options.Value.RootPath : Path.Combine(host.ContentRootPath, options.Value.RootPath);

    public async Task<Result<string>> SaveAsync(Stream content, string originalName, CancellationToken cancel = default)
    {
        var photo = await ReadAsync(content, originalName, options.Value, cancel);
        return photo.Succeeded ? Result<string>.Ok(await WriteAsync(photo.Value.Bytes, photo.Value.Extension, cancel)) : Result<string>.Fail(photo.Error);
    }

    /// <summary>What every photo goes through before it is written, wherever it is kept: its type, its size, its real first bytes, and hidden facts taken out.</summary>
    public static async Task<Result<(byte[] Bytes, string Extension)>> ReadAsync(Stream content, string originalName, UploadOptions settings, CancellationToken cancel)
    {
        static Result<(byte[], string)> Fail(string why) => Result<(byte[], string)>.Fail(why);
        var extension = Path.GetExtension(originalName ?? "").ToLowerInvariant();
        if (!settings.AllowedExtensions.Contains(extension)) return Fail("Photos must be JPG or PNG.");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancel);
        if (buffer.Length == 0) return Fail("That photo is empty.");
        if (buffer.Length > settings.MaxBytes) return Fail($"Each photo can be up to {settings.MaxMb} MB.");

        // The first bytes say what the file really is; the name the browser sent can lie.
        var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        var kind = bytes.StartsWith(JpegStart) ? ".jpg" : bytes.StartsWith(PngStart) ? ".png" : null;
        if (kind is null) return Fail("That file is not a JPG or PNG photo.");

        return PhotoCleaner.Clean(bytes, kind == ".png") is { } clean ? Result<(byte[], string)>.Ok((clean, kind)) : Fail("We could not read that photo. Take it again, or choose another one.");
    }

    public async Task<string?> CopyAsync(string url, CancellationToken cancel = default)
    {
        var name = url.StartsWith(UrlPrefix) ? url[UrlPrefix.Length..] : "";
        if (!ValidName.IsMatch(name) || !File.Exists(Path.Combine(Root, name))) return null;
        var clean = PhotoCleaner.Clean(await File.ReadAllBytesAsync(Path.Combine(Root, name), cancel), name.EndsWith(".png"));
        return clean is null ? null : await WriteAsync(clean, Path.GetExtension(name), cancel);
    }

    private async Task<string> WriteAsync(byte[] bytes, string extension, CancellationToken cancel)
    {
        Directory.CreateDirectory(Root);
        var name = Guid.NewGuid().ToString("N") + extension;
        await File.WriteAllBytesAsync(Path.Combine(Root, name), bytes, cancel);
        return UrlPrefix + name;
    }

    public (Stream Content, string ContentType)? Open(string name)
    {
        if (name is null || !ValidName.IsMatch(name)) return null;
        var path = Path.Combine(Root, name);
        if (!File.Exists(path)) return null;
        return (File.OpenRead(path), name.EndsWith(".png") ? "image/png" : "image/jpeg");
    }

    public bool Has(string url) => url.StartsWith(UrlPrefix) && ValidName.IsMatch(url[UrlPrefix.Length..]) && File.Exists(Path.Combine(Root, url[UrlPrefix.Length..]));

    public void Delete(IEnumerable<string> urls)
    {
        foreach (var url in urls)
        {
            var name = url.StartsWith(UrlPrefix) ? url[UrlPrefix.Length..] : "";
            if (ValidName.IsMatch(name)) File.Delete(Path.Combine(Root, name));
        }
    }

    public void Archive(string? url)
    {
        var name = url?.StartsWith(UrlPrefix) == true ? url[UrlPrefix.Length..] : "";
        if (!ValidName.IsMatch(name) || !File.Exists(Path.Combine(Root, name))) return;
        var removed = Directory.CreateDirectory(Path.Combine(Root, "removed")).FullName;
        File.Move(Path.Combine(Root, name), Path.Combine(removed, name), overwrite: true);
    }
}
