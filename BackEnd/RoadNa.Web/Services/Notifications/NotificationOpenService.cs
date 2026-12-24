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
        if (note?.ReportId is not int reportId || user.Role is not { } role) return null;

        // The report carries the city filter, so one of another city is not found.
        var report = await reports.FindAsync(reportId);
        if (report is null) return null;

        note.IsRead = true;
        await unitOfWork.SaveChangesAsync();

        var jobs = await orders.ListAsync(w => w.ReportId == reportId);
        // An escalation that still waits for the manager opens where it is decided.
        if (note.Kind == NotificationKinds.Escalated && role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin && await WaitsForDecisionAsync(jobs))
            return "/admin/dashboard#escalated";

        var newest = jobs.MaxBy(w => w.Id);
        var supervisorId = newest is null ? null : (await teams.FindAsync(newest.TeamId))?.SupervisorId;
        return StaffPages.ForReport(report.Reference, report.Stage, supervisorId, role, me);
    }

    private async Task<bool> WaitsForDecisionAsync(List<WorkOrder> jobs)
    {
        var jobIds = jobs.Select(w => w.Id).ToList();
        var raised = (await escalations.ListAsync(e => jobIds.Contains(e.WorkOrderId))).Select(e => e.Id).ToList();
        return raised.Count > 0 && await decisions.CountAsync(d => raised.Contains(d.EscalationId)) < raised.Count;
    }
}
