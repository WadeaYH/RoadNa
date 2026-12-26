using System.Collections.Concurrent;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Auth;

/// <summary>
/// Keeps the day (Jordan time, never the hour) a member of staff or a crew was last here. Only the super admin sees it, on Accounts.
/// Residents are never written down.
/// </summary>
public interface ILastSeen
{
    /// <summary>The signed-in person opened a page or did something. Written once a day for each person; after that it costs nothing.</summary>
    Task MarkAsync();
}

/// <summary>Who is already written down today, in memory, so the database is asked once a day for each person and not on every page.</summary>
public sealed class SeenToday
{
    private readonly ConcurrentDictionary<int, DateOnly> _days = new();
    public bool Has(int userId, DateOnly day) => _days.TryGetValue(userId, out var last) && last == day;
    public void Add(int userId, DateOnly day) => _days[userId] = day;
}

public sealed class LastSeen(ICurrentUser user, IStaffRepository staff, SeenToday today, TimeProvider clock, ILogger<LastSeen> logger) : ILastSeen
{
    public async Task MarkAsync()
    {
        if (user is not { UserId: { } me, Role: { } role } || role == Statuses.AppUserRole.Resident) return;
        var day = AmmanTime.Today(clock.GetUtcNow().UtcDateTime);
        if (today.Has(me, day)) return;
        try
        {
            await staff.MarkSeenAsync(me, day);
            today.Add(me, day);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not save the day a person was last here.");   // never breaks the page
        }
    }
}
