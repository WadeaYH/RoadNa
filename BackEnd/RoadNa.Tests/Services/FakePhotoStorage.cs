using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Tests.Services;

/// <summary>Remembers only which photos exist. The real one is tested in <see cref="PhotoStorageTests"/>.</summary>
public sealed class FakePhotoStorage : IPhotoStorage
{
    public HashSet<string> Files { get; } = [];

    public string Add()
    {
        var url = $"/uploads/{Guid.NewGuid():N}.jpg";
        Files.Add(url);
        return url;
    }

    public Task<Result<string>> SaveAsync(Stream content, string originalName, CancellationToken cancel = default) => Task.FromResult(Result<string>.Ok(Add()));
    public Task<string?> CopyAsync(string url, CancellationToken cancel = default) => Task.FromResult(Files.Contains(url) ? Add() : null);
    public (Stream Content, string ContentType)? Open(string name) =>
        Files.Contains("/uploads/" + name) ? (new MemoryStream([1, 2, 3]), "image/jpeg") : null;
    public bool Has(string url) => Files.Contains(url);
    public HashSet<string> Removed { get; } = [];
    public void Archive(string? url) { if (url is not null && Files.Remove(url)) Removed.Add(url); }
    public void Delete(IEnumerable<string> urls) => Files.ExceptWith(urls);
}
