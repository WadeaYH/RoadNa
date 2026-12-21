using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>
/// Keeps the original uploaded files on disk, outside wwwroot, under random names with no extension, so nothing here
/// can ever be opened as a page or run. The only way out is the super admin's download (a controller action).
/// </summary>
public interface IAiDocumentFileStore
{
    /// <summary>Saves the bytes under a new random name and returns that name.</summary>
    Task<string> SaveAsync(byte[] content, CancellationToken cancel = default);

    /// <summary>Opens a saved file by its random name. Null when the name is not one we made or the file is gone.</summary>
    Stream? Open(string storedName);

    /// <summary>Moves a file into the "removed" folder instead of deleting it (a deleted or replaced document can still be recovered by hand).</summary>
    void Archive(string? storedName);
}

public sealed partial class AiDocumentFileStore(IOptions<AiDocumentOptions> options, IHostEnvironment host) : IAiDocumentFileStore
{
    private string Root => Path.IsPathRooted(options.Value.RootPath) ? options.Value.RootPath : Path.Combine(host.ContentRootPath, options.Value.RootPath);

    public async Task<string> SaveAsync(byte[] content, CancellationToken cancel = default)
    {
        Directory.CreateDirectory(Root);
        var name = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(Path.Combine(Root, name), content, cancel);
        return name;
    }

    public Stream? Open(string storedName)
    {
        // Only names we made (32 hex letters) are opened, so a name can never point outside the folder.
        if (!ValidName().IsMatch(storedName ?? "")) return null;
        var path = Path.Combine(Root, storedName!);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Archive(string? storedName)
    {
        if (storedName is null || !ValidName().IsMatch(storedName)) return;
        var from = Path.Combine(Root, storedName);
        if (!File.Exists(from)) return;
        var removed = Path.Combine(Root, "removed");
        Directory.CreateDirectory(removed);
        File.Move(from, Path.Combine(removed, storedName), overwrite: true);
    }

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex ValidName();
}
