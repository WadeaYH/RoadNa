using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>A late or stuck job goes from the supervisor to the city manager, who decides what to do. Also moves deadlines.</summary>
public interface IEscalationService
{
    Task<Result> RaiseAsync(int orderId, int supervisorId, string reason);
    /// <summary>The manager answers. Choosing "extend" needs the new due date.</summary>
    Task<Result> DecideAsync(int escalationId, int managerId, string choice, string message, DateTime? newDueAt = null);
    Task<Result> ExtendDeadlineAsync(int orderId, int personId, DateTime newDueAt, string reason, string? note = null, bool residentsTold = true);
    /// <summary>One more hour from the deadline, or from now when it has passed. A short wait, so the residents are not told.</summary>
    Task<Result> GiveHourAsync(int orderId, int personId);
    Task<List<Escalation>> ListOpenAsync(int managerId);
}

public sealed class EscalationService(
    IEscalationRepository escalations,
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IReportRepository reports,
    IRepository<AppUser> users,
    IRepository<EscalationDecision> decisions,
    IRepository<DeadlineExtension> extensions,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IEscalationService
{
    public const int MaxReason = 500;

    public async Task<Result> RaiseAsync(int orderId, int supervisorId, string reason)
    {
        var order = await workOrders.FindAsync(orderId);
        if (order is null) return Result.Fail("Job not found.");
        var team = await teams.FindAsync(order.TeamId);
        var report = await reports.FindAsync(order.ReportId);
        if (team is null || report is null) return Result.Fail("Job not found.");
        if (team.SupervisorId != supervisorId) return Result.Fail("Only the supervisor of the crew can escalate its job.");
        if (!Statuses.OpenWorkOrderStatuses.Contains(order.Status)) return Result.Fail("This job is already finished.");
        reason = reason.Trim();
        if (reason.Length is < 5 or > MaxReason) return Result.Fail($"Say why (5 to {MaxReason} characters).");
        if (await escalations.FindOpenForOrderAsync(orderId) is not null) return Result.Fail("This job is already escalated.");

        var manager = (await users.ListAsync(u => u.MunicipalityId == report.MunicipalityId && u.Role == Statuses.AppUserRole.Manager && u.IsActive))
            .OrderBy(u => u.Id).FirstOrDefault();
        if (manager is null) return Result.Fail("This city has no manager to send it to.");

        escalations.Add(new Escalation { WorkOrderId = orderId, RaisedById = supervisorId, SentToId = manager.Id, Reason = reason, RaisedAt = clock.GetUtcNow().UtcDateTime });
        notifications.Send(manager.Id, report, NotificationKinds.Escalated, $"{order.Code} for {report.Reference} needs your decision: {reason}", "on the dashboard");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> DecideAsync(int escalationId, int managerId, string choice, string message, DateTime? newDueAt = null)
    {
        var escalation = await escalations.FindAsync(escalationId);
        if (escalation is null || escalation.SentToId != managerId) return Result.Fail("Escalation not found.");
        if (await decisions.AnyAsync(d => d.EscalationId == escalationId)) return Result.Fail("This escalation already has a decision.");
        if (!Statuses.EscalationDecisionChoice.All.Contains(choice)) return Result.Fail("Choose one of the listed decisions.");
        message = message.Trim();
        if (message.Length is < 5 or > 600) return Result.Fail("Write the message for the supervisor (5 to 600 characters).");

        var order = await workOrders.FindAsync(escalation.WorkOrderId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || report is null) return Result.Fail("Job not found.");

        if (choice == Statuses.EscalationDecisionChoice.Extend)
        {
            if (newDueAt is null) return Result.Fail("Give the new due date.");
            var moved = await AddExtensionAsync(order, report, managerId, newDueAt.Value, Statuses.DeadlineExtensionReason.Other, message, residentsTold: true);
            if (!moved.Succeeded) return moved;
        }

        decisions.Add(new EscalationDecision { EscalationId = escalationId, DecidedById = managerId, Choice = choice, Message = message, DecidedAt = clock.GetUtcNow().UtcDateTime });
        notifications.Send(escalation.RaisedById, report, NotificationKinds.EscalationDecided, $"Decision for {order.Code}: {message}", "on the job page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> ExtendDeadlineAsync(int orderId, int personId, DateTime newDueAt, string reason, string? note = null, bool residentsTold = true)
    {
        var order = await workOrders.FindAsync(orderId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var person = await users.FindAsync(personId);
        if (order is null || report is null || team is null || person is null) return Result.Fail("Job not found.");

        // The supervisor of the crew, or a manager (or the super admin), may move a deadline.
        var allowed = team.SupervisorId == personId || person.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin;
        if (!allowed) return Result.Fail("Only the supervisor or a manager can move a deadline.");

        var moved = await AddExtensionAsync(order, report, personId, newDueAt, reason, note, residentsTold);
        if (!moved.Succeeded) return moved;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> GiveHourAsync(int orderId, int personId)
    {
        if (await workOrders.FindAsync(orderId) is not { } order) return Result.Fail("Job not found.");
        var (due, now) = (await DeadlineAsync(order), clock.GetUtcNow().UtcDateTime);
        return await ExtendDeadlineAsync(orderId, personId, (due < now ? now : due).AddHours(1), Statuses.DeadlineExtensionReason.Other, "1 more hour", residentsTold: false);
    }

    public Task<List<Escalation>> ListOpenAsync(int managerId) => escalations.ListOpenForManagerAsync(managerId);

    // The deadline now is the newest extension, or the order's own due date.
    private async Task<DateTime> DeadlineAsync(WorkOrder order) =>
        (await extensions.ListAsync(e => e.WorkOrderId == order.Id)).MaxBy(e => e.CreatedAt)?.NewDueAt ?? order.DueAt;

    // Adds the extension row and tells the residents; the caller saves.
    private async Task<Result> AddExtensionAsync(WorkOrder order, Report report, int personId, DateTime newDueAt, string reason, string? note, bool residentsTold)
    {
        if (!Statuses.OpenWorkOrderStatuses.Contains(order.Status)) return Result.Fail("This job is already finished.");
        if (!Statuses.DeadlineExtensionReason.All.Contains(reason)) return Result.Fail("Choose one of the listed reasons.");

        if (newDueAt <= await DeadlineAsync(order)) return Result.Fail("The new date must be later than the current deadline.");

        extensions.Add(new DeadlineExtension
        {
            WorkOrderId = order.Id, ExtendedById = personId, NewDueAt = newDueAt, Reason = reason,
            Note = note is null ? null : NoteText.Fit(note), ResidentsTold = residentsTold, CreatedAt = clock.GetUtcNow().UtcDateTime,
        });
        // Residents never see a promised date, only that it takes longer.
        if (residentsTold)
            await notifications.SendToReportPeopleAsync(report, NotificationKinds.DeadlineMoved, $"The repair of {report.Reference} needs more time.");
        return Result.Ok();
    }
}
