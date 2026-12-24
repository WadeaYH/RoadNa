using RoadNa.Web.Infrastructure;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Notifications;

/// <summary>The kinds of message a person can get. Stored as text in notification.kind.</summary>
public static class NotificationKinds
{
    public const string Received = "report_received";
    public const string NewReport = "report_new";
    public const string TaskPaused = "task_paused";
    public const string InProgress = "report_in_progress";
    public const string Fixed = "report_fixed";
    public const string Rejected = "report_rejected";
    public const string Merged = "report_merged";
    public const string DeadlineMoved = "deadline_moved";
    public const string NewTask = "task_new";
    public const string WorkSubmitted = "work_submitted";
    public const string WorkSentBack = "work_sent_back";
    public const string JobReturned = "job_returned";
    public const string Reopened = "report_reopened";
    public const string Escalated = "escalated";
    public const string EscalationDecided = "escalation_decided";
    public const string ProposalDecided = "proposal_decided";
    public const string Comment = "report_comment";
    public const string PolicyChanged = "volunteer_policy";
    public const string VolunteerAnswer = "volunteer_answer";
    public const string VolunteerInvite = "volunteer_invite";
    public const string CrewChanged = "crew_changed";
}

public interface INotificationService
{
    /// <summary>Adds one message about a report (or none). It is saved when the caller saves the unit of work.</summary>
    void Send(int userId, Report? report, string kind, string body);

    /// <summary>Tells the person who reported it and everyone following it.</summary>
    Task SendToReportPeopleAsync(Report report, string kind, string body);

    /// <summary>The newest messages, for a short preview.</summary>
    Task<List<Notification>> ListAsync(int userId);
    Task<Paged<Notification>> PageAsync(int userId, bool unreadOnly, int page);
    Task<int> CountUnreadAsync(int userId);
    Task MarkAllReadAsync(int userId);
}

public sealed class NotificationService(
    INotificationRepository notifications,
    IRepository<ReportFollow> follows,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : INotificationService
{
    // Linked by navigation so a message about a brand-new report can be saved in the same save as the report.
    public void Send(int userId, Report? report, string kind, string body) =>
        notifications.Add(new Notification { UserId = userId, Report = report, Kind = kind, Body = body.Length > 300 ? body[..300] : body, CreatedAt = clock.GetUtcNow().UtcDateTime });

    public async Task SendToReportPeopleAsync(Report report, string kind, string body)
    {
        var followers = (await follows.ListAsync(f => f.ReportId == report.Id)).Select(f => f.UserId);
        foreach (var userId in followers.Append(report.ReporterId).Distinct())
            Send(userId, report, kind, body);
    }

    public Task<List<Notification>> ListAsync(int userId) => notifications.ListForUserAsync(userId);
    public Task<Paged<Notification>> PageAsync(int userId, bool unreadOnly, int page) => notifications.PageForUserAsync(userId, unreadOnly, page, Paging.Rows);

    public Task<int> CountUnreadAsync(int userId) => notifications.CountUnreadAsync(userId);

    public async Task MarkAllReadAsync(int userId)
    {
        await notifications.MarkAllReadAsync(userId);
        await unitOfWork.SaveChangesAsync();
    }
}
