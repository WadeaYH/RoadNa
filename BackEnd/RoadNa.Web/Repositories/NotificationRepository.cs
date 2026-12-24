using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface INotificationRepository : IRepository<Notification>
{
    /// <summary>A person's messages, newest first, each with its report and the report's category.</summary>
    Task<List<Notification>> ListForUserAsync(int userId, int take = 50);
    /// <summary>One page of all of this person's messages, newest first; optionally only the unread ones.</summary>
    Task<Paged<Notification>> PageForUserAsync(int userId, bool unreadOnly, int page, int size);
    Task<int> CountUnreadAsync(int userId);
    /// <summary>Marks the person's unread messages as read. Call the unit of work to save.</summary>
    Task MarkAllReadAsync(int userId);
}

public sealed class NotificationRepository(ApplicationDbContext db) : Repository<Notification>(db), INotificationRepository
{
    public Task<List<Notification>> ListForUserAsync(int userId, int take = 50) =>
        Set.Include(n => n.Report!.Category).Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(take).ToListAsync();

    public Task<Paged<Notification>> PageForUserAsync(int userId, bool unreadOnly, int page, int size) =>
        Set.Include(n => n.Report!.Category).Where(n => n.UserId == userId && (!unreadOnly || !n.IsRead))
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).ToPagedAsync(page, size);

    public Task<int> CountUnreadAsync(int userId) => Set.CountAsync(n => n.UserId == userId && !n.IsRead);

    public async Task MarkAllReadAsync(int userId)
    {
        var unread = await Set.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
    }
}
