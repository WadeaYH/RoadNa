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

    /// <summary>After the work took a photo away: its file goes to the "removed" folder. The value is the photo's old address, or null when there was none.</summary>
    public static Result PutAway(this IPhotoStorage storage, Result<string?> done)
    {
        if (done.Succeeded) storage.Archive(done.Value);
        return done;
    }

    /// <summary>Puts another photo in the place of the old one, or none. The work answers with the old address.</summary>
    public static async Task<Result> ReplaceAsync(this IPhotoStorage storage, IFormFile? photo, Func<string?, Task<Result<string?>>> work, CancellationToken cancel) =>
        await storage.AttachAsync(photo, async url => storage.PutAway(await work(url)), cancel);
}
