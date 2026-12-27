using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Fleet;

/// <summary>
/// The photos of a vehicle: saving the files beside a change of the vehicle, and who may open one. The manager and the supervisors of the city see them,
/// the crew sees those of its own vehicle, and the super admin sees every city's. It is asked each time a photo is opened.
/// The rules of a change itself (who, how many, the version) stand in IVehicleAdminService.
/// </summary>
public interface IVehiclePhotoService
{
    /// <summary>Opens a photo for this viewer, or null: there is none, or it is not for them. The two look the same.</summary>
    Task<(Stream Content, string ContentType)?> OpenAsync(int photoId);
    Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId, IReadOnlyList<IFormFile> photos, IFormFile? platePhoto, CancellationToken cancel = default);
    Task<Result> AddAsync(int actorId, int vehicleId, int version, IReadOnlyList<IFormFile> photos, CancellationToken cancel = default);
    /// <summary>The first photo of the plate, or another one in its place.</summary>
    Task<Result> SetPlateAsync(int actorId, int vehicleId, int version, IFormFile? photo, CancellationToken cancel = default);
    Task<Result> RemoveAsync(int actorId, int vehicleId, int version, int photoId);
}

public sealed class VehiclePhotoService(IVehicleAdminService admin, IVehicleRepository vehicles, ITeamRepository teams, IVehiclePhotoFiles files, ICurrentUser me) : IVehiclePhotoService
{
    public async Task<(Stream Content, string ContentType)?> OpenAsync(int photoId) =>
        me.UserId is int id && await vehicles.FindPhotoAsync(photoId) is { } photo && await SeesAsync(id, photo) ? files.Open(photo.FileKey) : null;

    public async Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId, IReadOnlyList<IFormFile> photos, IFormFile? platePhoto, CancellationToken cancel = default)
    {
        if (VehicleAdminService.CheckCount(photos.Count, platePhoto is not null) is string error) return Result<int>.Fail(error);
        return await KeepAsync([.. photos, platePhoto!], keys => admin.CreateAsync(actorId, plate, kind, departmentId, new VehicleFiles(keys[..^1], keys[^1])), Result<int>.Fail, cancel);
    }

    public Task<Result> AddAsync(int actorId, int vehicleId, int version, IReadOnlyList<IFormFile> photos, CancellationToken cancel = default) => photos.Count is < 1 or > VehicleAdminService.MaxPhotos
        ? Task.FromResult(Result.Fail(VehicleAdminService.TooMany))
        : KeepAsync(photos, keys => admin.AddPhotosAsync(actorId, vehicleId, version, keys), Result.Fail, cancel);

    public async Task<Result> SetPlateAsync(int actorId, int vehicleId, int version, IFormFile? photo, CancellationToken cancel = default)
    {
        if (photo is null) return Result.Fail("Choose a photo first.");
        var done = await KeepAsync([photo], keys => admin.SetPlatePhotoAsync(actorId, vehicleId, version, keys[0]), Result<string?>.Fail, cancel);
        if (done.Succeeded) files.Archive(done.Value);
        return done;
    }

    public async Task<Result> RemoveAsync(int actorId, int vehicleId, int version, int photoId)
    {
        var done = await admin.RemovePhotoAsync(actorId, vehicleId, version, photoId);
        if (done.Succeeded) files.Archive(done.Value);
        return done;
    }

    // Saves the files, then runs the change with their names. What the change refuses, or a file that is no photo, leaves nothing behind.
    private async Task<T> KeepAsync<T>(IReadOnlyList<IFormFile> photos, Func<string[], Task<T>> work, Func<string, T> fail, CancellationToken cancel) where T : Result
    {
        var keys = new List<string>();
        var kept = false;
        try
        {
            foreach (var photo in photos)
            {
                await using var stream = photo.OpenReadStream();
                var saved = await files.SaveAsync(stream, photo.FileName, cancel);
                if (!saved.Succeeded) return fail(saved.Error);
                keys.Add(saved.Value);
            }
            var result = await work([.. keys]);
            kept = result.Succeeded;
            return result;
        }
        finally { if (!kept) files.Delete(keys); }
    }

    private async Task<bool> SeesAsync(int userId, VehiclePhotoData photo) => me.Role switch
    {
        Statuses.AppUserRole.Admin => true,
        Statuses.AppUserRole.Manager or Statuses.AppUserRole.Supervisor => me.MunicipalityId == photo.CityId,
        Statuses.AppUserRole.TeamLeader or Statuses.AppUserRole.TeamMember => (await teams.FindForMemberAsync(userId))?.VehicleId == photo.VehicleId,
        _ => false,
    };
}
