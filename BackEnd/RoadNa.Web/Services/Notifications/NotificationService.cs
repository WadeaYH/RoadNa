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
    /// <summary>The city ended a vote before its date, or cancelled it. Everybody who voted gets the reason, never a count.</summary>
    public const string VoteEndedEarly = "vote_ended_early";
    public const string VoteCancelled = "vote_cancelled";
    public const string Comment = "report_comment";
    public const string PolicyChanged = "volunteer_policy";
    public const string VolunteerAnswer = "volunteer_answer";
    public const string ThingChecked = "thing_checked";
    public const string VolunteerInvite = "volunteer_invite";
    /// <summary>The city asks one person for one report (see VolunteerAskService), takes the question back, or gets the answer.</summary>
    public const string VolunteerAsked = "volunteer_asked";
    public const string VolunteerAskEnded = "volunteer_ask_ended";
    public const string VolunteerAnswered = "volunteer_answered";
    /// <summary>Somebody answered an invitation to an ad (see VolunteerInviteService), or offered a thing for it.</summary>
    public const string VolunteerAdAnswered = "volunteer_ad_answered";
    public const string CrewChanged = "crew_changed";
    public const string JobMessage = "job_message";
    public const string JobTakenBack = "job_taken_back";
    public const string JobLate = "job_late";
    /// <summary>Somebody asks the reviewers for a crew (see CrewAsk).</summary>
    public const string CrewAsked = "crew_asked";
    /// <summary>A reviewer asks the resident for another photo (see PhotoAsk), and the photo that came after it.</summary>
    public const string PhotoAsked = "photo_asked";
    public const string PhotoAdded = "photo_added";
    /// <summary>The super admin asks a resident for their full name (see NameReviewService).</summary>
    public const string NameAsked = "name_asked";
}

/// <summary>One page of a staff or crew member's messages. <see cref="Asking"/>: the ones that still need this person, on every page; they come first.</summary>
public sealed record StaffMessages(Paged<Notification> Rows, IReadOnlySet<int> Asking, int Unread);

public interface INotificationService
{
    /// <summary>Adds one message about a report (or none). It is saved when the caller saves the unit of work.</summary>
    /// <param name="restAt">For words a person wrote: where all of them can be read when they do not fit (see <see cref="NoteText"/>).</param>
    void Send(int userId, Report? report, string kind, string body, string? restAt = null);

    /// <summary>Tells the person who reported it and everyone following it.</summary>
    Task SendToReportPeopleAsync(Report report, string kind, string body, string? restAt = null);

    /// <summary>The newest messages, for a short preview.</summary>
    Task<List<Notification>> ListAsync(int userId);
    Task<Paged<Notification>> PageAsync(int userId, bool unreadOnly, int page);
    /// <summary>For staff and crews: what needs the person now comes first, then the rest, each newest first.</summary>
    Task<StaffMessages> StaffPageAsync(int userId, int page);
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
    public void Send(int userId, Report? report, string kind, string body, string? restAt = null) =>
        notifications.Add(new Notification { UserId = userId, Report = report, Kind = kind, Body = NoteText.Fit(body, restAt), CreatedAt = clock.GetUtcNow().UtcDateTime });

    public async Task SendToReportPeopleAsync(Report report, string kind, string body, string? restAt = null)
    {
        var followers = (await follows.ListAsync(f => f.ReportId == report.Id)).Select(f => f.UserId);
        foreach (var userId in followers.Append(report.ReporterId).Distinct())
            Send(userId, report, kind, body, restAt);
    }

    public Task<List<Notification>> ListAsync(int userId) => notifications.ListForUserAsync(userId);
    public Task<Paged<Notification>> PageAsync(int userId, bool unreadOnly, int page) => notifications.PageForUserAsync(userId, unreadOnly, page, Paging.Rows);

    public async Task<StaffMessages> StaffPageAsync(int userId, int page)
    {
        // Two messages can ask for the same thing (a new report, then the crew that returned it): only the newest one leads.
        var asking = (await notifications.ListAskingAsync(userId, clock.GetUtcNow().UtcDateTime))
            .GroupBy(n => (n.ReportId, IsMessage: n.Kind == NotificationKinds.JobMessage)).Select(g => g.Max(n => n.Id)).ToHashSet();
        return new StaffMessages(await notifications.PageForStaffAsync(userId, asking, page, Paging.Rows), asking, await notifications.CountUnreadAsync(userId));
    }

    public Task<int> CountUnreadAsync(int userId) => notifications.CountUnreadAsync(userId);

    public async Task MarkAllReadAsync(int userId)
    {
        await notifications.MarkAllReadAsync(userId);
        await unitOfWork.SaveChangesAsync();
    }
}
