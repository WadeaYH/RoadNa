using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Uploads;

public static class PhotoStorageExtensions
{
    /// <summary>Saves an optional photo, then runs the work with its address. A photo the work refuses is removed again.</summary>
    public static async Task<Result> AttachAsync(this IPhotoStorage storage, IFormFile? photo, Func<string?, Task<Result>> work, CancellationToken cancel)
    {
        if (photo is null) return await work(null);
        await using var stream = photo.OpenReadStream();
        var saved = await storage.SaveAsync(stream, photo.FileName, cancel);
        if (!saved.Succeeded) return saved;
        var done = false;
        try
        {
            var result = await work(saved.Value);
            done = result.Succeeded;
            return result;
        }
        finally { if (!done) storage.Delete([saved.Value]); }
    }
}
