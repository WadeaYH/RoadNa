using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// The personal photo of an account. Who sees it: colleagues see colleagues of their own city, the super admin sees every member of staff, and a resident sees only their own.
/// Every photo is asked for here, each time it is opened, so a removed photo is gone for everybody at the next page.
/// </summary>
public interface IPersonPhotoService
{
    /// <summary>Opens a photo for this viewer, or null: there is none, or it is not for them. The two look the same.</summary>
    Task<Stream?> OpenAsync(int personId, bool large);
    /// <summary>The photo of this person for this viewer, as a word that changes with the photo, or null. Asks the database once for a whole page.</summary>
    Task<string?> MarkAsync(int personId);
    Task<Result> SetAsync(int userId, Stream small, Stream large);
    /// <summary>Your own photo, or as the super admin the photo of a member of staff.</summary>
    Task<Result> RemoveAsync(int byId, int personId);
}

public sealed class PersonPhotoService(IRepository<AppUser> users, IStaffRepository staff, IPersonPhotoFiles files, ICurrentUser me, IUnitOfWork unitOfWork) : IPersonPhotoService
{
    private Dictionary<int, string>? marks;

    public async Task<Stream?> OpenAsync(int personId, bool large) =>
        me.IsSignedIn && await users.FindAsync(personId) is { PhotoKey: { } key } person && Sees(person.Id, person.Role != Statuses.AppUserRole.Resident, person.MunicipalityId) ? files.Open(key, large) : null;

    public async Task<string?> MarkAsync(int personId)
    {
        if (me.UserId is not int id) return null;
        marks ??= me.Role == Statuses.AppUserRole.Resident
            ? await users.FindAsync(id) is { PhotoKey: { } own } ? new() { [id] = own } : []
            : (await staff.ListPhotosAsync()).Where(p => Sees(p.UserId, isStaff: true, p.CityId)).ToDictionary(p => p.UserId, p => p.Key);
        return marks.TryGetValue(personId, out var key) ? key[..8] : null;
    }

    public async Task<Result> SetAsync(int userId, Stream small, Stream large)
    {
        if (await users.FindAsync(userId) is not { } user) return Result.Fail("Account not found.");
        var saved = await files.SaveAsync(small, large);
        if (!saved.Succeeded) return saved;
        var old = user.PhotoKey;
        user.PhotoKey = saved.Value;
        await unitOfWork.SaveChangesAsync();
        files.Archive(old);
        return Result.Ok();
    }

    public async Task<Result> RemoveAsync(int byId, int personId)
    {
        var person = await users.FindAsync(personId);
        var allowed = person is not null && (byId == personId || person.Role != Statuses.AppUserRole.Resident && await users.FindAsync(byId) is { Role: Statuses.AppUserRole.Admin, MunicipalityId: null });
        if (!allowed) return Result.Fail("Photo not found.");
        var old = person!.PhotoKey;
        person.PhotoKey = null;
        await unitOfWork.SaveChangesAsync();
        files.Archive(old);
        return Result.Ok();
    }

    // Not only the city filter: this says it again in one place. It holds for a page and for the photo's own address.
    private bool Sees(int personId, bool isStaff, int? cityId) => personId == me.UserId
        || isStaff && me.Role is not (null or Statuses.AppUserRole.Resident)
        && (me.Role == Statuses.AppUserRole.Admin || cityId is not null && cityId == me.MunicipalityId);
}
