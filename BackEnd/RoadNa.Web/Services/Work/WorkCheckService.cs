using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>The supervisor's side (steps 11 to 13): approve and close, or send back for rework.</summary>
public interface IWorkCheckService
{
    /// <summary>The jobs the supervisor's crews have submitted, oldest first.</summary>
    Task<List<WorkOrder>> ListToCheckAsync(int supervisorId);
    Task<Result> ApproveAsync(int orderId, int supervisorId, string? note = null);
    /// <summary>The reason is for the crew. The AI reassessment (step 13) is optional text saved with it.</summary>
    Task<Result> SendBackAsync(int orderId, int supervisorId, string reason, string? aiReassessment = null);
}

public sealed class WorkCheckService(
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IRepository<AppUser> users,
    IReportRepository reports,
    IRepository<WorkCheck> checks,
    IEscalationService escalations,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IWorkCheckService
{
    // A job sent back this many times goes to the manager on its own.
    private const int SendBacksBeforeEscalation = 2;

    public Task<List<WorkOrder>> ListToCheckAsync(int supervisorId) =>
        workOrders.ListByStatusForSupervisorAsync(supervisorId, Statuses.WorkOrderStatus.Checking);

    public async Task<Result> ApproveAsync(int orderId, int supervisorId, string? note = null)
    {
        var loaded = await LoadAsync(orderId, supervisorId);
        if (!loaded.Succeeded) return loaded;
        var (order, _, report) = loaded.Value;

        AddCheck(order, supervisorId, Statuses.WorkCheckDecision.Approved, note, null);
        order.Status = Statuses.WorkOrderStatus.Approved;
        report.Stage = Statuses.ReportStage.Closed;
        history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.Closed);
        await notifications.SendToReportPeopleAsync(report, NotificationKinds.Fixed, $"{report.Reference} is fixed. You can rate the repair.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> SendBackAsync(int orderId, int supervisorId, string reason, string? aiReassessment = null)
    {
        reason = reason.Trim();
        if (reason.Length is < 5 or > 500) return Result.Fail("Tell the crew what to correct (5 to 500 characters).");
        if (aiReassessment is { Length: > 1000 }) return Result.Fail("The reassessment is too long (up to 1000 characters).");
        var loaded = await LoadAsync(orderId, supervisorId);
        if (!loaded.Succeeded) return loaded;
        var (order, team, report) = loaded.Value;

        if (team.ClosedAt is not null)
        {
            // Only a reopened report gets here: a crew cannot be closed while a job of theirs waits for a check.
            AddCheck(order, supervisorId, Statuses.WorkCheckDecision.SentBack, reason, aiReassessment);
            order.Status = Statuses.WorkOrderStatus.Returned;
            report.Stage = Statuses.ReportStage.Waiting;
            var why = $"{team.Name} is closed, so the work needs another crew. {reason}";
            history.RecordWork(order, supervisorId, Statuses.WorkOrderEventStep.Returned, why.Length > 300 ? why[..300] : why);
            history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.Reviewed, "Waiting for a team.");
            foreach (var reviewer in await users.ListAsync(u => u.MunicipalityId == report.MunicipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive))
                notifications.Send(reviewer.Id, report, NotificationKinds.JobReturned, $"{report.Reference} needs more work and {team.Name} is closed: {reason}");
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        }

        var earlierSendBacks = await checks.CountAsync(c => c.WorkOrderId == orderId && c.Decision == Statuses.WorkCheckDecision.SentBack);
        AddCheck(order, supervisorId, Statuses.WorkCheckDecision.SentBack, reason, aiReassessment);
        order.Status = Statuses.WorkOrderStatus.SentBack;
        report.Stage = Statuses.ReportStage.InProgress; // the resident still sees "In progress"
        history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.InProgress, "The repair is being corrected.");
        notifications.Send(team.LeaderId, report, NotificationKinds.WorkSentBack, $"{order.Code} was sent back: {reason}");

        if (earlierSendBacks + 1 >= SendBacksBeforeEscalation)
        {
            // This saves everything above too. If it is refused (no manager, already escalated) the save below still keeps the send-back.
            await escalations.RaiseAsync(orderId, supervisorId, $"Sent back {earlierSendBacks + 1} times. Last reason: {reason}");
        }

        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private void AddCheck(WorkOrder order, int supervisorId, string decision, string? reason, string? aiReassessment) =>
        checks.Add(new WorkCheck
        {
            WorkOrderId = order.Id, SupervisorId = supervisorId, Decision = decision,
            Reason = reason?.Trim(), AiReassessment = aiReassessment, CheckedAt = clock.GetUtcNow().UtcDateTime,
        });

    private sealed record Loaded(WorkOrder Order, Team Team, Report Report);

    private async Task<Result<Loaded>> LoadAsync(int orderId, int supervisorId)
    {
        var order = await workOrders.FindAsync(orderId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || team is null || report is null) return Result<Loaded>.Fail("Job not found.");
        if (team.SupervisorId != supervisorId) return Result<Loaded>.Fail("Only the supervisor of this crew can check its work.");
        if (order.Status != Statuses.WorkOrderStatus.Checking) return Result<Loaded>.Fail("This job is not waiting to be checked.");
        return Result<Loaded>.Ok(new Loaded(order, team, report));
    }
}
