using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>
/// The counts behind "For you". Every read and delete here is for one person in one city; there is no question that lists
/// what people did, so no page can show it to somebody else.
/// </summary>
public interface IUserActivityRepository : IRepository<UserActivity>
{
    /// <summary>One more time for a row that exists. False when this week has no such row yet.</summary>
    Task<bool> AddOneAsync(UserActivity row);
    /// <summary>Another role starts from nothing: removes what this person did here in other roles, and their cards with it.</summary>
    Task StartAgainAsync(int userId, int cityId, string role);
    /// <summary>Deletes every count and card of this person in this city, at once.</summary>
    Task ForgetAsync(int userId, int cityId);
    /// <summary>Deletes the counts of weeks before this one.</summary>
    Task PurgeAsync(DateOnly before);
}

public sealed class UserActivityRepository(ApplicationDbContext db) : Repository<UserActivity>(db), IUserActivityRepository
{
    public async Task<bool> AddOneAsync(UserActivity row) =>
        await Set.Where(a => a.UserId == row.UserId && a.MunicipalityId == row.MunicipalityId && a.Role == row.Role
                             && a.WeekStart == row.WeekStart && a.Kind == row.Kind && a.Name == row.Name)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Times, a => a.Times + 1)) > 0;

    public async Task StartAgainAsync(int userId, int cityId, string role)
    {
        var old = await Set.Where(a => a.UserId == userId && a.MunicipalityId == cityId && a.Role != role).ExecuteDeleteAsync();
        if (old > 0) await Db.ForYouCards.Where(c => c.UserId == userId && c.MunicipalityId == cityId).ExecuteDeleteAsync();
    }

    public async Task ForgetAsync(int userId, int cityId)
    {
        await Set.Where(a => a.UserId == userId && a.MunicipalityId == cityId).ExecuteDeleteAsync();
        await Db.ForYouCards.Where(c => c.UserId == userId && c.MunicipalityId == cityId).ExecuteDeleteAsync();
    }

    public Task PurgeAsync(DateOnly before) => Set.Where(a => a.WeekStart < before).ExecuteDeleteAsync();
}
