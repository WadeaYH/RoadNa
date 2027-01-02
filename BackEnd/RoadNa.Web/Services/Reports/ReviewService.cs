using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Reports;

public enum AssignOutcome { Assigned, Waiting }

/// <summary>What happened when a reviewer confirmed a report: a team got the job, or the report waits for a free team.</summary>
/// <param name="PausedOrder">For an emergency: the job of the crew that was stopped to take this one.</param>
public sealed record AssignResult(AssignOutcome Outcome, WorkOrder? Order, WorkOrder? PausedOrder = null);

/// <summary>
/// The municipality's side of steps 3 and 4: review, assign a team, reject, merge duplicates. seenPhotos is what the reviewer's page showed
/// (<see cref="ReportPhotos.Seen"/>): when the resident changed the photos since then, the decision is not saved. Null when no page is involved.
/// </summary>
public interface IReviewService
{
    Task<List<Report>> GetToReviewAsync();
    Task<List<Report>> GetWaitingAsync();
    /// <summary>
    /// Gives the report to a team of the right department. No teamId = the free team with the fewest jobs. None free = waiting list.
    /// The reviewer may correct the priority and the category (the department follows the category).
    /// </summary>
    Task<Result<AssignResult>> AssignAsync(int reportId, int reviewerId, int? teamId = null, string? priority = null, int? categoryId = null, string? seenPhotos = null);
    Task<Result> RejectAsync(int reportId, int reviewerId, string reason, string? seenPhotos = null);
    Task<Result> MergeAsync(int reportId, int intoReportId, int reviewerId, string? seenPhotos = null);
}

public sealed class ReviewService(
    IReportRepository reports,
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IDepartmentRepository departments,
    IRepository<ReportPhoto> photos,
    ISlaService sla,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IReviewService
{
    public Task<List<Report>> GetToReviewAsync() => reports.ListByStageAsync(Statuses.ReportStage.Review);

    public Task<List<Report>> GetWaitingAsync() => reports.ListByStageAsync(Statuses.ReportStage.Waiting);

    public async Task<Result<AssignResult>> AssignAsync(int reportId, int reviewerId, int? teamId = null, string? priority = null, int? categoryId = null, string? seenPhotos = null)
    {
        if ((await reports.FindAsync(reportId))?.MunicipalityId is not int cityId) return Result<AssignResult>.Fail("Report not found.");
        // Waits while someone changes the city's crews, so a job never goes to a crew that is being closed.
        try
        {
            return await unitOfWork.LockedAsync(CrewRules.LockName(cityId), () => unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), async () =>
                await ChangedAsync(reportId, seenPhotos) ? Result<AssignResult>.Fail(ReportPhotos.Changed) : await AssignLockedAsync(reportId, reviewerId, teamId, priority, categoryId)));
        }
        catch (BusyException)
        {
            return Result<AssignResult>.Fail("The crews are being changed. Try again in a moment.");
        }
    }

    private async Task<Result<AssignResult>> AssignLockedAsync(int reportId, int reviewerId, int? teamId, string? priority, int? categoryId)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null) return Result<AssignResult>.Fail("Report not found.");
        if (report.Stage is not (Statuses.ReportStage.Review or Statuses.ReportStage.Waiting))
            return Result<AssignResult>.Fail("This report is not waiting for a decision.");
        if (priority is not null)
        {
            if (!Statuses.ReportPriority.All.Contains(priority)) return Result<AssignResult>.Fail("Unknown priority.");
            report.Priority = priority;
        }

        var department = await departments.FindForCategoryAsync(report.MunicipalityId, categoryId ?? report.CategoryId);
        if (department is null) return Result<AssignResult>.Fail("No department fixes this kind of problem in this city yet.");
        if (categoryId is int corrected) report.CategoryId = corrected;

        var free = await teams.ListFreeForDepartmentAsync(department.Id);
        Team? team;
        if (teamId is int chosen)
        {
            team = free.FirstOrDefault(t => t.Id == chosen);
            if (team is null) return Result<AssignResult>.Fail("That crew is busy, is going to an emergency, or does not belong to the right department.");
        }
        else
        {
            team = await FewestJobsAsync(free);
        }

        // A critical report with no free crew may stop a crew that has not started working yet (emergency).
        WorkOrder? paused = null;
        if (team is null && report.Priority == Statuses.ReportPriority.Critical && teamId is null)
        {
            paused = await PullableJobAsync(department.Id);
            if (paused is not null) team = await teams.FindAsync(paused.TeamId);
        }

        // Nobody free: the report goes to the waiting list and a reviewer assigns it later.
        if (team is null)
        {
            if (report.Stage == Statuses.ReportStage.Review)
            {
                report.Stage = Statuses.ReportStage.Waiting;
                history.RecordReport(report, reviewerId, Statuses.ReportEventEventType.Reviewed, "Waiting for a free team.");
                await unitOfWork.SaveChangesAsync();
            }
            return Result<AssignResult>.Ok(new AssignResult(AssignOutcome.Waiting, null));
        }

        if (await workOrders.FindOpenForReportAsync(report.Id) is not null) return Result<AssignResult>.Fail("This report already has an open job.");

        var earlier = (await workOrders.ListAsync(w => w.ReportId == report.Id)).MaxBy(w => w.Id); // a returned job: this one is its rework
        var order = new WorkOrder
        {
            Code = await workOrders.NextCodeAsync(AmmanTime.Today(clock.GetUtcNow().UtcDateTime).Year),
            ReportId = report.Id, TeamId = team.Id, AssignedById = reviewerId, ReworkOfId = earlier?.Id,
            Status = Statuses.WorkOrderStatus.Assigned,
            QueuePosition = paused is not null ? (short)0 : (short)(await workOrders.CountAsync(w => w.TeamId == team.Id && Statuses.OpenWorkOrderStatuses.Contains(w.Status)) + 1),
            DueAt = await sla.FixDueAsync(report.MunicipalityId, report.Priority),
        };
        workOrders.Add(order);
        report.Stage = Statuses.ReportStage.Assigned;
        history.RecordReport(report, reviewerId, Statuses.ReportEventEventType.Assigned, $"Given to {team.Name}.");
        history.RecordWork(order, reviewerId, earlier is null ? Statuses.WorkOrderEventStep.Assigned : Statuses.WorkOrderEventStep.Reassigned);
        await notifications.SendToReportPeopleAsync(report, NotificationKinds.InProgress, $"{report.Reference} is being handled by a maintenance team.");
        notifications.Send(team.LeaderId, report, NotificationKinds.NewTask, $"New task {order.Code}: {report.Title}.");
        if (paused is not null)
        {
            // The stopped job goes back to "assigned" (the crew has not started the work).
            // CrewOrder knows it by its "on my way" step and puts it behind what is urgent and before the rest; the queue position does not decide that.
            paused.Status = Statuses.WorkOrderStatus.Assigned;
            paused.QueuePosition = 1;
            history.RecordWork(paused, reviewerId, Statuses.WorkOrderEventStep.Reassigned, $"Paused for the emergency {report.Reference}.");
            notifications.Send(team.LeaderId, report, NotificationKinds.TaskPaused, $"{paused.Code} is paused. Go to the emergency {order.Code} first.");
        }

        await unitOfWork.SaveChangesAsync();
        return Result<AssignResult>.Ok(new AssignResult(AssignOutcome.Assigned, order, paused));
    }

    private async Task<bool> ChangedAsync(int reportId, string? seenPhotos) =>
        seenPhotos is not null && ReportPhotos.Seen((await photos.ListAsync(p => p.ReportId == reportId)).Select(p => p.Id)) != seenPhotos;

    private async Task<Result> DecideAsync(int reportId, string? seenPhotos, Func<Task<Result>> work)
    {
        try { return await unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), async () => await ChangedAsync(reportId, seenPhotos) ? Result.Fail(ReportPhotos.Changed) : await work()); }
        catch (BusyException) { return Result.Fail("The resident is changing the photos. Try again in a moment."); }
    }

    public Task<Result> RejectAsync(int reportId, int reviewerId, string reason, string? seenPhotos = null) =>
        DecideAsync(reportId, seenPhotos, () => RejectLockedAsync(reportId, reviewerId, reason));

    public Task<Result> MergeAsync(int reportId, int intoReportId, int reviewerId, string? seenPhotos = null) =>
        DecideAsync(reportId, seenPhotos, () => MergeLockedAsync(reportId, intoReportId, reviewerId));

    private async Task<Result> RejectLockedAsync(int reportId, int reviewerId, string reason)
    {
        var report = await reports.FindAsync(reportId);
        if (report is null) return Result.Fail("Report not found.");
        if (report.Stage is not (Statuses.ReportStage.Review or Statuses.ReportStage.Waiting)) return Result.Fail("This report is not waiting for a decision.");
        reason = reason.Trim();
        if (reason.Length is < 5 or > 300) return Result.Fail("Write the reason the resident will read (5 to 300 characters).");

        report.Stage = Statuses.ReportStage.Rejected;
        history.RecordReport(report, reviewerId, Statuses.ReportEventEventType.Rejected, reason);
        await notifications.SendToReportPeopleAsync(report, NotificationKinds.Rejected, $"{report.Reference} was not accepted. Reason: {reason}", "on the report page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private async Task<Result> MergeLockedAsync(int reportId, int intoReportId, int reviewerId)
    {
        if (reportId == intoReportId) return Result.Fail("A report cannot be merged into itself.");
        var report = await reports.FindAsync(reportId);
        var target = await reports.FindAsync(intoReportId);
        if (report is null || target is null) return Result.Fail("Report not found.");
        if (report.Stage is not (Statuses.ReportStage.Review or Statuses.ReportStage.Waiting)) return Result.Fail("This report is not waiting for a decision.");
        if (report.MunicipalityId != target.MunicipalityId) return Result.Fail("Reports of different cities cannot be merged.");
        if (!Statuses.OpenReportStages.Contains(target.Stage)) return Result.Fail("The other report is already finished.");

        report.DuplicateOfId = target.Id;
        report.Stage = Statuses.ReportStage.Merged;
        history.RecordReport(report, reviewerId, Statuses.ReportEventEventType.Merged, $"Merged into {target.Reference}.");
        await notifications.SendToReportPeopleAsync(report, NotificationKinds.Merged, $"{report.Reference} is the same problem as {target.Reference}. You will get updates on that one.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // The job of the lowest priority whose crew is only on the way (or just arrived); the newest one, so the least time is lost.
    private async Task<WorkOrder?> PullableJobAsync(int departmentId) =>
        (await workOrders.ListPullableAsync(departmentId))
            .OrderBy(w => Array.IndexOf(Statuses.ReportPriority.All, w.Report.Priority)).ThenByDescending(w => w.Id).FirstOrDefault();

    // The free team with the fewest open jobs; ties go to the lowest id so the answer is always the same.
    private async Task<Team?> FewestJobsAsync(List<Team> free)
    {
        Team? best = null;
        var bestCount = int.MaxValue;
        foreach (var team in free.OrderBy(t => t.Id))
        {
            var count = await workOrders.CountAsync(w => w.TeamId == team.Id && Statuses.OpenWorkOrderStatuses.Contains(w.Status));
            if (count < bestCount) (best, bestCount) = (team, count);
        }
        return best;
    }
}
