using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

public interface INotificationRepository : IRepository<Notification>
{
    /// <summary>A person's messages, newest first, each with its report and the report's category.</summary>
    Task<List<Notification>> ListForUserAsync(int userId, int take = 50);
    Task<int> CountUnreadAsync(int userId);
    /// <summary>Marks the person's unread messages as read. Call the unit of work to save.</summary>
    Task MarkAllReadAsync(int userId);
}

public sealed class NotificationRepository(ApplicationDbContext db) : Repository<Notification>(db), INotificationRepository
{
    public Task<List<Notification>> ListForUserAsync(int userId, int take = 50) =>
        Set.Include(n => n.Report!.Category).Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).Take(take).ToListAsync();

    public Task<int> CountUnreadAsync(int userId) => Set.CountAsync(n => n.UserId == userId && !n.IsRead);

    public async Task MarkAllReadAsync(int userId)
    {
        var unread = await Set.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
    }
}
