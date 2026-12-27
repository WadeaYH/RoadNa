using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Uploads;

/// <summary>
/// The files of vehicle photos, in their own folder "vehicles" that /uploads/{name} cannot reach. They are checked and cleaned like every other photo.
/// This class only keeps files: Services/Fleet/VehiclePhotoService decides who may open one.
/// </summary>
public interface IVehiclePhotoFiles
{
    /// <summary>Answers with the name of the saved file.</summary>
    Task<Result<string>> SaveAsync(Stream content, string originalName, CancellationToken cancel = default);
    (Stream Content, string ContentType)? Open(string key);
    /// <summary>Takes back files that were saved a moment ago for something that was then refused.</summary>
    void Delete(IEnumerable<string> keys);
    /// <summary>Moves a photo somebody took away into the "removed" folder.</summary>
    void Archive(string? key);
}

public sealed partial class VehiclePhotoFiles(IOptions<UploadOptions> options, IHostEnvironment host) : IVehiclePhotoFiles
{
    [GeneratedRegex(@"^[0-9a-f]{32}\.(jpg|png)$")] private static partial Regex ValidKey();

    private string Folder => Path.Combine(Path.IsPathRooted(options.Value.RootPath) ? options.Value.RootPath : Path.Combine(host.ContentRootPath, options.Value.RootPath), "vehicles");

    public async Task<Result<string>> SaveAsync(Stream content, string originalName, CancellationToken cancel = default)
    {
        var photo = await PhotoStorage.ReadAsync(content, originalName, options.Value, cancel);
        if (!photo.Succeeded) return Result<string>.Fail(photo.Error);
        Directory.CreateDirectory(Folder);
        var key = Guid.NewGuid().ToString("N") + photo.Value.Extension;
        await File.WriteAllBytesAsync(Path.Combine(Folder, key), photo.Value.Bytes, cancel);
        return Result<string>.Ok(key);
    }

    public (Stream Content, string ContentType)? Open(string key) =>
        ValidKey().IsMatch(key) && File.Exists(Path.Combine(Folder, key)) ? (File.OpenRead(Path.Combine(Folder, key)), key.EndsWith(".png") ? "image/png" : "image/jpeg") : null;

    public void Delete(IEnumerable<string> keys)
    {
        foreach (var key in keys.Where(k => ValidKey().IsMatch(k))) File.Delete(Path.Combine(Folder, key));
    }

    public void Archive(string? key)
    {
        if (key is null || !ValidKey().IsMatch(key) || !File.Exists(Path.Combine(Folder, key))) return;
        File.Move(Path.Combine(Folder, key), Path.Combine(Directory.CreateDirectory(Path.Combine(Folder, "removed")).FullName, key), overwrite: true);
    }
}
