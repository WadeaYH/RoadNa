using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Notifications;

/// <summary>A staff member presses one of their messages.</summary>
public interface INotificationOpenService
{
    /// <summary>
    /// Marks the message read and returns the page inside the site to open. Null when it is not their message,
    /// or its report is gone or belongs to another city; nothing changes then. Opening it again does no harm.
    /// </summary>
    Task<string?> OpenAsync(int notificationId);
}

public sealed class NotificationOpenService(
    INotificationRepository notifications,
    IReportRepository reports,
    ITeamRepository teams,
    IRepository<WorkOrder> orders,
    IRepository<Escalation> escalations,
    IRepository<EscalationDecision> decisions,
    IUnitOfWork unitOfWork,
    ICurrentUser user) : INotificationOpenService
{
    public async Task<string?> OpenAsync(int notificationId)
    {
        var me = user.UserId ?? 0;
        var note = await notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == me);
        if (note is null || user.Role is not { } role) return null;
        var crew = role is Statuses.AppUserRole.TeamLeader or Statuses.AppUserRole.TeamMember;
        if (note.Kind == NotificationKinds.CrewChanged)
        {
            await MarkReadAsync(note);
            return crew ? "/team/crew" : "/admin/crews";   // about the crew itself, no report
        }
        if (note.Kind == NotificationKinds.VolunteerAnswered)
        {
            await MarkReadAsync(note);
            return "/admin/volunteers?tab=offers";   // the answer stands there, with the report
        }
        if (note.Kind == NotificationKinds.VolunteerAdAnswered)
        {
            await MarkReadAsync(note);
            return "/admin/volunteers";   // the ads stand on the first tab, with everybody who was invited
        }
        if (note.ReportId is not int reportId) return null;

        // The report carries the city filter, so one of another city is not found.
        var report = await reports.FindAsync(reportId);
        if (report is null) return null;

        await MarkReadAsync(note);

        var jobs = await orders.ListAsync(w => w.ReportId == reportId);
        // An escalation that still waits for the manager opens where it is decided.
        if (note.Kind == NotificationKinds.Escalated && role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin && await WaitsForDecisionAsync(jobs))
            return "/admin/dashboard#escalated";

        var newest = jobs.MaxBy(w => w.Id);
        // A crew has one page for a job. For the others, a message about a job opens the job with its messages.
        if (newest is not null && crew) return $"/team/task/{newest.Id}{(note.Kind == NotificationKinds.JobMessage ? "#messages" : "")}";
        if (newest is not null && note.Kind == NotificationKinds.JobMessage) return $"/admin/job/{newest.Id}#messages";
        if (newest is not null && note.Kind is NotificationKinds.JobLate or NotificationKinds.EscalationDecided) return $"/admin/job/{newest.Id}";   // where one more hour can be given, and where all of the decision stands
        if (crew) return "/team/tasks";
        var supervisorId = newest is null ? null : (await teams.FindAsync(newest.TeamId))?.SupervisorId;
        return StaffPages.ForReport(report.Reference, report.Stage, supervisorId, role, me);
    }

    private async Task MarkReadAsync(Notification note)
    {
        note.IsRead = true;
        await unitOfWork.SaveChangesAsync();
    }

    private async Task<bool> WaitsForDecisionAsync(List<WorkOrder> jobs)
    {
        var jobIds = jobs.Select(w => w.Id).ToList();
        var raised = (await escalations.ListAsync(e => jobIds.Contains(e.WorkOrderId))).Select(e => e.Id).ToList();
        return raised.Count > 0 && await decisions.CountAsync(d => raised.Contains(d.EscalationId)) < raised.Count;
    }
}
