using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>The supervisor's side (steps 11 to 13): approve and close, or send back for rework.</summary>
public interface IWorkCheckService
{
    /// <summary>The jobs the supervisor's crews have submitted, oldest first.</summary>
    Task<List<WorkOrder>> ListToCheckAsync(int supervisorId);
    /// <param name="home">The two photos the supervisor ticked for the home page, or null: then none of this repair is public.</param>
    Task<Result> ApproveAsync(int orderId, int supervisorId, string? note = null, HomePhotos? home = null);
    /// <summary>After the approval: shows two photos on the home page, or (null) none any more. For the crew's supervisor and the city manager.</summary>
    Task<Result> SetHomePhotosAsync(int orderId, int personId, HomePhotos? home);
    /// <summary>The reason is for the crew. The AI reassessment (step 13) is optional text saved with it.</summary>
    Task<Result> SendBackAsync(int orderId, int supervisorId, string reason, string? aiReassessment = null);
}

/// <summary>One before and one after photo of the same job.</summary>
public sealed record HomePhotos(int BeforeId, int AfterId);

public sealed class WorkCheckService(
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IRepository<AppUser> users,
    IReportRepository reports,
    IRepository<WorkCheck> checks,
    IRepository<WorkPhoto> photos,
    IEscalationService escalations,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IWorkCheckService
{
    // A job sent back this many times goes to the manager on its own.
    private const int SendBacksBeforeEscalation = 2;
    /// <summary>In the history of a job that a closed crew cannot do again, before the reason (all of it stands in the check itself).</summary>
    public const string ClosedCrew = " is closed, so the work needs another crew. ";

    public Task<List<WorkOrder>> ListToCheckAsync(int supervisorId) =>
        workOrders.ListByStatusForSupervisorAsync(supervisorId, Statuses.WorkOrderStatus.Checking);

    public async Task<Result> ApproveAsync(int orderId, int supervisorId, string? note = null, HomePhotos? home = null)
    {
        var loaded = await LoadAsync(orderId, supervisorId);
        if (!loaded.Succeeded) return loaded;
        var (order, _, report) = loaded.Value;

        // Also without a tick: what was public before the report was reopened is not public again by itself.
        if (await ShowOnHomeAsync(order, supervisorId, home) is { Succeeded: false } refused) return refused;
        AddCheck(order, supervisorId, Statuses.WorkCheckDecision.Approved, note, null);
        order.Status = Statuses.WorkOrderStatus.Approved;
        report.Stage = Statuses.ReportStage.Closed;
        history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.Closed);
        await notifications.SendToReportPeopleAsync(report, NotificationKinds.Fixed, $"{report.Reference} is fixed. You can rate the repair.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> SetHomePhotosAsync(int orderId, int personId, HomePhotos? home)
    {
        var order = await workOrders.FindAsync(orderId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || team is null || report is null) return Result.Fail("Job not found.");
        if (team.SupervisorId != personId && !CityManagers.Manages(await users.FindAsync(personId), report.MunicipalityId))
            return Result.Fail("Only the supervisor of the crew or the city manager can change this.");
        if (home is not null && (order.Status != Statuses.WorkOrderStatus.Approved || report.Stage != Statuses.ReportStage.Closed))
            return Result.Fail("Only photos of a finished repair can be on the home page.");

        if (await ShowOnHomeAsync(order, personId, home) is { Succeeded: false } refused) return refused;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // Ticks these two photos and no other photo of the report; the caller saves.
    private async Task<Result> ShowOnHomeAsync(WorkOrder order, int personId, HomePhotos? home)
    {
        var all = await photos.ListAsync(p => p.WorkOrder.ReportId == order.ReportId);
        var before = all.FirstOrDefault(p => p.Id == home?.BeforeId && p.WorkOrderId == order.Id && p.Kind == Statuses.WorkPhotoKind.Before);
        var after = all.FirstOrDefault(p => p.Id == home?.AfterId && p.WorkOrderId == order.Id && p.Kind == Statuses.WorkPhotoKind.After);
        if (home is not null && (before is null || after is null)) return Result.Fail("The home page needs one before and one after photo of this job.");

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var photo in all)
        {
            var show = photo == before || photo == after;
            if (show && photo.PublicAt is null) (photo.PublicAt, photo.PublicById) = (now, personId);
            else if (!show) (photo.PublicAt, photo.PublicById) = (null, null);
        }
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
            history.RecordWork(order, supervisorId, Statuses.WorkOrderEventStep.Returned, $"{team.Name}{ClosedCrew}{reason}");
            history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.Reviewed, "Waiting for a team.");
            foreach (var reviewer in await users.ListAsync(u => u.MunicipalityId == report.MunicipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive))
                notifications.Send(reviewer.Id, report, NotificationKinds.JobReturned, $"{report.Reference} needs more work and {team.Name} is closed: {reason}", "in Review and assign");
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        }

        var earlierSendBacks = await checks.CountAsync(c => c.WorkOrderId == orderId && c.Decision == Statuses.WorkCheckDecision.SentBack);
        AddCheck(order, supervisorId, Statuses.WorkCheckDecision.SentBack, reason, aiReassessment);
        order.Status = Statuses.WorkOrderStatus.SentBack;
        report.Stage = Statuses.ReportStage.InProgress; // the resident still sees "In progress"
        history.RecordReport(report, supervisorId, Statuses.ReportEventEventType.InProgress, "The repair is being corrected.");
        notifications.Send(team.LeaderId, report, NotificationKinds.WorkSentBack, $"{order.Code} was sent back: {reason}", "on the job page");

        if (earlierSendBacks + 1 >= SendBacksBeforeEscalation)
        {
            // This saves everything above too. If it is refused (no manager, already escalated) the save below still keeps the send-back.
            await escalations.RaiseAsync(orderId, supervisorId, NoteText.Fit($"Sent back {earlierSendBacks + 1} times. Last reason: {reason}", "on the job page", EscalationService.MaxReason));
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
