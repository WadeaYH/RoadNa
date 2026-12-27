using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Repositories;

public sealed record AskingNote(int Id, int? ReportId, string Kind);

/// <summary>The last time a reviewer asked the resident for a photo, and when a new photo came after it (null while it is awaited).</summary>
public sealed record PhotoAskRow(DateTime AskedAt, string Body, DateTime? AddedAt);

public interface INotificationRepository : IRepository<Notification>
{
    /// <summary>A person's messages, newest first, each with its report and the report's category.</summary>
    Task<List<Notification>> ListForUserAsync(int userId, int take = 50);
    /// <summary>One page of all of this person's messages, newest first; optionally only the unread ones.</summary>
    Task<Paged<Notification>> PageForUserAsync(int userId, bool unreadOnly, int page, int size);
    /// <summary>This person's messages about something that still waits for them: the work decides, not whether the message was read.</summary>
    Task<List<AskingNote>> ListAskingAsync(int userId, DateTime now);
    /// <summary>One page of all of this person's messages: these ones first, then the rest, each newest first.</summary>
    Task<Paged<Notification>> PageForStaffAsync(int userId, IReadOnlyCollection<int> first, int page, int size);
    /// <summary>The city's messages to send by email now, oldest first, each with its person and report: the person asked for this kind before
    /// the message came, has not read it, it still waits for them, and it was not emailed. At night only the dangerous ones.</summary>
    Task<List<Notification>> ListToEmailAsync(DateTime now, bool dangerousOnly, int take);
    /// <summary>The reports among these that were asked for a photo, by report.</summary>
    Task<Dictionary<int, PhotoAskRow>> ListPhotoAsksAsync(IReadOnlyCollection<int> reportIds);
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

    public Task<List<AskingNote>> ListAskingAsync(int userId, DateTime now) =>
        Asking(now).Where(n => n.UserId == userId).Select(n => new AskingNote(n.Id, n.ReportId, n.Kind)).ToListAsync();

    public Task<Paged<Notification>> PageForStaffAsync(int userId, IReadOnlyCollection<int> first, int page, int size) =>
        Set.Where(n => n.UserId == userId).OrderByDescending(n => first.Contains(n.Id)).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).ToPagedAsync(page, size);

    public Task<List<Notification>> ListToEmailAsync(DateTime now, bool dangerousOnly, int take) =>
        Asking(now).Include(n => n.User).Include(n => n.Report)
            .Where(n => n.EmailedAt == null && !n.IsRead && n.User.IsActive && (!dangerousOnly || n.Report!.Priority == Statuses.ReportPriority.Critical)
                && Db.UserSettings.Any(s => s.UserId == n.UserId && (
                    (EmailChoices.JobLateKinds.Contains(n.Kind) && s.EmailJobLateSince <= n.CreatedAt)
                    || (EmailChoices.DecisionKinds.Contains(n.Kind) && s.EmailDecisionSince <= n.CreatedAt)
                    || (EmailChoices.SentBackKinds.Contains(n.Kind) && s.EmailSentBackSince <= n.CreatedAt))))
            .OrderBy(n => n.CreatedAt).ThenBy(n => n.Id).Take(take).ToListAsync();

    public async Task<Dictionary<int, PhotoAskRow>> ListPhotoAsksAsync(IReadOnlyCollection<int> reportIds)
    {
        if (reportIds.Count == 0) return [];
        var rows = await Set.Where(n => n.ReportId != null && reportIds.Contains(n.ReportId.Value) && (n.Kind == NotificationKinds.PhotoAsked || n.Kind == NotificationKinds.PhotoAdded))
            .Select(n => new { n.Id, ReportId = n.ReportId!.Value, n.Kind, n.Body, n.CreatedAt }).ToListAsync();
        return rows.Where(n => n.Kind == NotificationKinds.PhotoAsked).GroupBy(n => n.ReportId).ToDictionary(g => g.Key, g =>
        {
            var asked = g.MaxBy(n => n.Id)!;
            var added = rows.Where(n => n.ReportId == g.Key && n.Kind == NotificationKinds.PhotoAdded && n.Id > asked.Id).MinBy(n => n.Id);
            return new PhotoAskRow(asked.CreatedAt, asked.Body, added?.CreatedAt);
        });
    }

    // What each message waits for. Reports and jobs carry the city filter, so work of another city never asks.
    private static readonly string[] ToReview = [NotificationKinds.NewReport, NotificationKinds.JobReturned, NotificationKinds.JobTakenBack, NotificationKinds.Reopened, NotificationKinds.CrewAsked];
    private static readonly string[] ToCheck = [NotificationKinds.WorkSubmitted, NotificationKinds.Reopened];

    private IQueryable<Notification> Asking(DateTime now) => Set.Where(n =>
        // The reviewer: the report still has no crew
        (ToReview.Contains(n.Kind) && n.User.Role == Statuses.AppUserRole.Reviewer
            && (n.Report!.Stage == Statuses.ReportStage.Review || n.Report.Stage == Statuses.ReportStage.Waiting))
        // The reviewer: a photo they asked for came, and nobody decided yet
        || (n.Kind == NotificationKinds.PhotoAdded && n.User.Role == Statuses.AppUserRole.Reviewer && n.Report!.Stage == Statuses.ReportStage.Review)
        // The supervisor: the work still waits for the check, or the job is still late
        || (ToCheck.Contains(n.Kind) && Db.WorkOrders.Any(w => w.ReportId == n.ReportId && w.Status == Statuses.WorkOrderStatus.Checking && w.Team.SupervisorId == n.UserId))
        || (n.Kind == NotificationKinds.JobLate && Db.WorkOrders.Any(w => w.ReportId == n.ReportId && Statuses.OpenWorkOrderStatuses.Contains(w.Status)
            && w.Team.SupervisorId == n.UserId && Db.WorkOrderDue.Any(d => d.WorkOrderId == w.Id && d.DueAt < now)))
        // The manager: no decision yet
        || (n.Kind == NotificationKinds.Escalated && Db.Escalations.Any(e => e.WorkOrder.ReportId == n.ReportId && e.SentToId == n.UserId
            && !Db.EscalationDecisions.Any(d => d.EscalationId == e.Id)))
        // The leader: the job still has to be corrected, or is new and the message was not read yet
        || (n.Kind == NotificationKinds.WorkSentBack && Db.WorkOrders.Any(w => w.ReportId == n.ReportId && w.Status == Statuses.WorkOrderStatus.SentBack && w.Team.LeaderId == n.UserId))
        || (!n.IsRead && (n.Kind == NotificationKinds.NewTask || n.Kind == NotificationKinds.TaskPaused)
            && Db.WorkOrders.Any(w => w.ReportId == n.ReportId && w.Status == Statuses.WorkOrderStatus.Assigned && w.Team.LeaderId == n.UserId))
        // Everybody: a message about a job that is still open
        || (!n.IsRead && n.Kind == NotificationKinds.JobMessage && Db.WorkOrders.Any(w => w.ReportId == n.ReportId && Statuses.OpenWorkOrderStatuses.Contains(w.Status))));

    public Task<int> CountUnreadAsync(int userId) => Set.CountAsync(n => n.UserId == userId && !n.IsRead);

    public async Task MarkAllReadAsync(int userId)
    {
        var unread = await Set.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
    }
}
