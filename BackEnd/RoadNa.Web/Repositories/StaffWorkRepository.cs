using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>The review queue at a glance: how many waiting reports are critical or high, and when the oldest one arrived.</summary>
public sealed record ReviewQueueFigures(int Urgent, DateTime? OldestAt);

/// <summary>
/// The small counts behind the work card on the staff sidebar (the reviewer's queue and shift, the supervisor's checks).
/// Reports carry the city filter, so every count stays inside the signed-in person's city.
/// </summary>
public interface IStaffWorkRepository
{
    Task<ReviewQueueFigures> GetReviewQueueAsync();
    /// <summary>Reports this person assigned, put on the waiting list, rejected or merged since <paramref name="since"/>.</summary>
    Task<int> CountReviewedByAsync(int userId, DateTime since);
    /// <summary>Jobs this supervisor approved or sent back since <paramref name="since"/>.</summary>
    Task<int> CountChecksByAsync(int userId, DateTime since);
    /// <summary>Jobs sent back to their crew and not yet submitted again.</summary>
    Task<int> CountSentBackAsync();
}

public sealed class StaffWorkRepository(ApplicationDbContext db) : IStaffWorkRepository
{
    private static readonly string[] Urgent = [Statuses.ReportPriority.Critical, Statuses.ReportPriority.High];
    private static readonly string[] ReviewDecisions =
        [Statuses.ReportEventEventType.Assigned, Statuses.ReportEventEventType.Reviewed, Statuses.ReportEventEventType.Rejected, Statuses.ReportEventEventType.Merged];

    public async Task<ReviewQueueFigures> GetReviewQueueAsync()
    {
        var waiting = db.Reports.Where(r => r.Stage == Statuses.ReportStage.Review);
        return new ReviewQueueFigures(
            await waiting.CountAsync(r => Urgent.Contains(r.Priority)),
            await waiting.MinAsync(r => (DateTime?)r.CreatedAt));
    }

    public Task<int> CountReviewedByAsync(int userId, DateTime since) =>
        (from e in db.ReportEvents
         join r in db.Reports on e.ReportId equals r.Id
         where e.ActorId == userId && e.CreatedAt >= since && ReviewDecisions.Contains(e.EventType)
         select e.ReportId).Distinct().CountAsync();

    public Task<int> CountChecksByAsync(int userId, DateTime since) =>
        (from c in db.WorkChecks
         join o in db.WorkOrders on c.WorkOrderId equals o.Id
         join r in db.Reports on o.ReportId equals r.Id
         where c.SupervisorId == userId && c.CheckedAt >= since
         select c.Id).CountAsync();

    public Task<int> CountSentBackAsync() =>
        (from o in db.WorkOrders
         join r in db.Reports on o.ReportId equals r.Id
         where o.Status == Statuses.WorkOrderStatus.SentBack
         select o.Id).CountAsync();
}
