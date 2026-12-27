using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Auth;

public sealed record NameToLookAt(int UserId, string Name, string City, DateTime Since, bool Asked);

/// <summary>"Names to look at" on the accounts screen. Only the super admin. Whatever they choose, the account keeps working.</summary>
public interface INameReviewService
{
    Task<List<NameToLookAt>> ListAsync();
    Task<Result> FineAsync(int adminId, int userId);
    /// <summary>Sends the resident a message with a link to the profile.</summary>
    Task<Result> AskAsync(int adminId, int userId);
}

public sealed class NameReviewService(IRepository<AppUser> users, IRepository<Municipality> cities, INotificationService notifications, IUnitOfWork unitOfWork, TimeProvider clock) : INameReviewService
{
    public async Task<List<NameToLookAt>> ListAsync()
    {
        var marked = await users.ListAsync(u => u.NameState != null && u.Role == Statuses.AppUserRole.Resident);
        var names = marked.Count == 0 ? [] : (await cities.ListAsync()).ToDictionary(c => c.Id, c => CityName.Short(c.Name));
        return [.. marked.OrderBy(u => u.NameState == Statuses.NameState.Asked).ThenByDescending(u => u.NameStateAt)
            .Select(u => new NameToLookAt(u.Id, u.FullName, names.GetValueOrDefault(u.MunicipalityId ?? 0, ""), u.NameStateAt ?? u.CreatedAt, u.NameState == Statuses.NameState.Asked))];
    }

    public Task<Result> FineAsync(int adminId, int userId) => ChangeAsync(adminId, userId, user => { user.NameState = null; user.NameStateAt = null; });

    public Task<Result> AskAsync(int adminId, int userId) => ChangeAsync(adminId, userId, user =>
    {
        if (user.NameState == Statuses.NameState.Asked) return;   // asked already: one message is enough
        user.NameState = Statuses.NameState.Asked;
        user.NameStateAt = clock.GetUtcNow().UtcDateTime;
        notifications.Send(user.Id, null, NotificationKinds.NameAsked, "The city uses your name when it answers you. Please write your full name in your profile.");
    });

    private async Task<Result> ChangeAsync(int adminId, int userId, Action<AppUser> change)
    {
        if (await users.FindAsync(adminId) is not { Role: Statuses.AppUserRole.Admin, MunicipalityId: null }) return Result.Fail("Only the super admin can do this.");
        if (await users.FindAsync(userId) is not { NameState: not null, Role: Statuses.AppUserRole.Resident } user) return Result.Fail("This name is not on the list any more.");
        change(user);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }
}
