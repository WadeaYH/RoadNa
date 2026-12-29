using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>The maintenance crew's side (steps 5 to 10 of the main flow). Each action checks that the person is in the crew of the job.</summary>
public interface IWorkOrderService
{
    /// <summary>The open jobs of the person's crew, as they were given. The order to do them in is <see cref="CrewOrder"/>.</summary>
    Task<List<WorkOrder>> ListMyTasksAsync(int userId);
    Task<Result> OnMyWayAsync(int orderId, int userId);
    Task<Result> ArrivedAsync(int orderId, int userId);
    Task<Result> StartWorkAsync(int orderId, int userId);
    Task<Result> AddNoteAsync(int orderId, int userId, string body);
    Task<Result> AddPhotoAsync(int orderId, int userId, string kind, string url);
    /// <summary>Takes a photo out until the job is sent for checking: the leader any photo, a member only their own. The value is its old address.</summary>
    Task<Result<string?>> RemovePhotoAsync(int orderId, int photoId, int userId);
    /// <summary>The team leader says the work is finished. Needs a before photo and an after photo.</summary>
    Task<Result> SubmitAsync(int orderId, int leaderId);
    /// <summary>The team leader says the crew cannot finish this job. The report goes back to the waiting list.</summary>
    Task<Result> ReturnJobAsync(int orderId, int leaderId, string reason);
    /// <summary>The crew's supervisor takes a job back before the crew sets out, so the reviewer gives it to another crew.</summary>
    Task<Result> TakeBackAsync(int orderId, int supervisorId, string reason);
}

public sealed class WorkOrderService(
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IReportRepository reports,
    IRepository<AppUser> users,
    IRepository<WorkNote> notes,
    IRepository<WorkPhoto> photos,
    IRepository<WorkCheck> checks,
    IRepository<WorkOrderEvent> workEvents,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IWorkOrderService
{
    // The leader moves the job from step to step (owner's decision 2026-12-16), so the times the supervisor and the
    // SLA read come from one person. Members add photos and notes and tell the leader when the job is ready.
    private const string LeaderMoves = "Only the team leader moves the job to the next step. Add photos and notes, and tell your leader when it is ready.";

    // The job, its crew and its report, loaded once and checked once.
    private sealed record Job(WorkOrder Order, Team Team, Report Report);

    public async Task<List<WorkOrder>> ListMyTasksAsync(int userId)
    {
        var team = await teams.FindForMemberAsync(userId);
        return team is null ? [] : await workOrders.ListOpenForTeamAsync(team.Id);
    }

    public async Task<Result> OnMyWayAsync(int orderId, int userId)
    {
        if ((await users.FindAsync(userId))?.MunicipalityId is not int cityId) return Result.Fail("Job not found.");
        // Setting out turns an unstarted job into a started one, so it waits while the city's crews are being changed.
        try
        {
            return await unitOfWork.LockedAsync(CrewRules.LockName(cityId), () => SetOutAsync(orderId, userId));
        }
        catch (BusyException)
        {
            return Result.Fail("The crews are being changed. Try again in a moment.");
        }
    }

    private async Task<Result> SetOutAsync(int orderId, int userId)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return job;
        if (job.Value.Team.LeaderId != userId) return Result.Fail(LeaderMoves);
        var (order, _, _) = job.Value;
        if (order.Status != Statuses.WorkOrderStatus.Assigned) return Result.Fail("This job is not waiting for the crew to leave.");
        if (await CrewIsBusyAsync(order)) return Result.Fail("Finish the job you are on first.");

        order.Status = Statuses.WorkOrderStatus.OnWay;
        history.RecordWork(order, userId, Statuses.WorkOrderEventStep.OnWay);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> ArrivedAsync(int orderId, int userId)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return job;
        if (job.Value.Team.LeaderId != userId) return Result.Fail(LeaderMoves);
        var (order, _, _) = job.Value;
        if (order.Status != Statuses.WorkOrderStatus.OnWay) return Result.Fail("Press \"On my way\" first.");

        order.Status = Statuses.WorkOrderStatus.Arrived;
        history.RecordWork(order, userId, Statuses.WorkOrderEventStep.Arrived);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // Starting, sending and removing a photo wait for each other, so none of them works with photos that are just going away.
    private async Task<T> WithPhotosAsync<T>(int orderId, Func<Task<T>> work, Func<string, T> refuse)
    {
        try { return await unitOfWork.LockedAsync($"job-photos-{orderId}", work); }
        catch (BusyException) { return refuse("Somebody of your crew is changing this job. Try again in a moment."); }
    }

    public Task<Result> StartWorkAsync(int orderId, int userId) => WithPhotosAsync(orderId, () => StartLockedAsync(orderId, userId), Result.Fail);

    private async Task<Result> StartLockedAsync(int orderId, int userId)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return job;
        if (job.Value.Team.LeaderId != userId) return Result.Fail(LeaderMoves);
        var (order, _, report) = job.Value;
        // After a send-back the crew starts again from where it is, without travelling.
        if (order.Status is not (Statuses.WorkOrderStatus.Arrived or Statuses.WorkOrderStatus.SentBack)) return Result.Fail("Confirm that you arrived first.");
        // The page locks the button too; this is the rule itself. A job that was sent back already has its before photo.
        if ((await photos.ListAsync(p => p.WorkOrderId == orderId && p.Kind == Statuses.WorkPhotoKind.Before)).Count == 0) return Result.Fail("Take the before photo first.");
        if (await CrewIsBusyAsync(order)) return Result.Fail("Finish the job you are on first.");

        order.Status = Statuses.WorkOrderStatus.InProgress;
        history.RecordWork(order, userId, Statuses.WorkOrderEventStep.InProgress);
        if (report.Stage != Statuses.ReportStage.InProgress)
        {
            report.Stage = Statuses.ReportStage.InProgress;
            history.RecordReport(report, userId, Statuses.ReportEventEventType.InProgress);
        }
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> AddNoteAsync(int orderId, int userId, string body)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return job;
        if (!IsOnSite(job.Value.Order)) return Result.Fail("Notes can be added once the crew has arrived.");
        body = body.Trim();
        if (body.Length is 0 or > 500) return Result.Fail("A note is 1 to 500 characters.");

        notes.Add(new WorkNote { WorkOrderId = orderId, AuthorId = userId, Body = body, CreatedAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> AddPhotoAsync(int orderId, int userId, string kind, string url)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return job;
        if (!IsOnSite(job.Value.Order)) return Result.Fail("Photos can be added once the crew has arrived.");
        if (!Statuses.WorkPhotoKind.All.Contains(kind)) return Result.Fail("A photo is a \"before\" or an \"after\" photo.");
        url = url.Trim();
        if (url.Length is 0 or > 300) return Result.Fail("The photo address is missing or too long.");

        photos.Add(new WorkPhoto { WorkOrderId = orderId, TakenById = userId, Kind = kind, Url = url, TakenAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public Task<Result<string?>> RemovePhotoAsync(int orderId, int photoId, int userId) =>
        WithPhotosAsync(orderId, () => RemovePhotoLockedAsync(orderId, photoId, userId), Result<string?>.Fail);

    private async Task<Result<string?>> RemovePhotoLockedAsync(int orderId, int photoId, int userId)
    {
        var job = await LoadAsync(orderId, userId);
        if (!job.Succeeded) return Result<string?>.Fail(job.Error);
        var (order, team, _) = job.Value;
        if (order.Status == Statuses.WorkOrderStatus.Checking) return Result<string?>.Fail("The job was already sent for checking, so its photos stay.");
        if (!IsOnSite(order)) return Result<string?>.Fail("The photos of this job stay.");

        var taken = await photos.ListAsync(p => p.WorkOrderId == orderId);
        if (taken.FirstOrDefault(p => p.Id == photoId) is not { } photo) return Result<string?>.Fail("This photo was already removed.");
        if (team.LeaderId != userId && photo.TakenById != userId) return Result<string?>.Fail("You can remove your own photos. Ask your leader about the others.");
        var lastCheck = (await checks.ListAsync(c => c.WorkOrderId == orderId)).Select(c => (DateTime?)c.CheckedAt).Max();
        var started = CrewPhotoRules.StartedAt(await workEvents.ListAsync(e => e.WorkOrderId == orderId));
        if (CrewPhotoRules.WhyItStays(photo, taken, started, lastCheck) is { } why) return Result<string?>.Fail(why);

        photos.Remove(photo);
        await unitOfWork.SaveChangesAsync();
        return Result<string?>.Ok(photo.Url);
    }

    public Task<Result> SubmitAsync(int orderId, int leaderId) => WithPhotosAsync(orderId, () => SubmitLockedAsync(orderId, leaderId), Result.Fail);

    private async Task<Result> SubmitLockedAsync(int orderId, int leaderId)
    {
        var job = await LoadAsync(orderId, leaderId);
        if (!job.Succeeded) return job;
        var (order, team, report) = job.Value;
        if (team.LeaderId != leaderId) return Result.Fail("Only the team leader can submit the work.");
        if (order.Status != Statuses.WorkOrderStatus.InProgress) return Result.Fail("Start the work before submitting it.");

        // After a send-back the "after" photo must be a new one, not the one the supervisor already saw.
        var lastCheck = (await checks.ListAsync(c => c.WorkOrderId == orderId)).MaxBy(c => c.CheckedAt);
        var taken = await photos.ListAsync(p => p.WorkOrderId == orderId);
        if (!taken.Any(p => p.Kind == Statuses.WorkPhotoKind.Before)) return Result.Fail("Add a \"before\" photo first.");
        if (!taken.Any(p => p.Kind == Statuses.WorkPhotoKind.After && (lastCheck is null || p.TakenAt > lastCheck.CheckedAt)))
            return Result.Fail(lastCheck is null ? "Add an \"after\" photo first." : "Add a new \"after\" photo of the corrected work.");

        order.Status = Statuses.WorkOrderStatus.Checking;
        report.Stage = Statuses.ReportStage.Checking;
        history.RecordWork(order, leaderId, Statuses.WorkOrderEventStep.Submitted);
        history.RecordReport(report, leaderId, Statuses.ReportEventEventType.Checking);
        notifications.Send(team.SupervisorId, report, NotificationKinds.WorkSubmitted, $"{order.Code} for {report.Reference} is ready to check.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> ReturnJobAsync(int orderId, int leaderId, string reason)
    {
        var job = await LoadAsync(orderId, leaderId);
        if (!job.Succeeded) return job;
        var (order, team, report) = job.Value;
        if (team.LeaderId != leaderId) return Result.Fail("Only the team leader can return a job.");
        if (order.Status is Statuses.WorkOrderStatus.Checking) return Result.Fail("The work is already with the supervisor.");
        reason = reason.Trim();
        if (reason.Length is < 5 or > 300) return Result.Fail("Say why the crew cannot finish (5 to 300 characters).");

        // The job is closed as "returned"; the report waits for a reviewer to give it to a team again.
        await GiveBackAsync(order, report, leaderId, reason, NotificationKinds.JobReturned, $"{team.Name} returned {report.Reference}: {reason}");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> TakeBackAsync(int orderId, int supervisorId, string reason)
    {
        if ((await users.FindAsync(supervisorId))?.MunicipalityId is not int cityId) return Result.Fail("Job not found.");
        // The leader may press "On my way" at this moment: both take the same lock, so only one of them goes through.
        try
        {
            return await unitOfWork.LockedAsync(CrewRules.LockName(cityId), () => TakeBackLockedAsync(orderId, supervisorId, reason.Trim()));
        }
        catch (BusyException)
        {
            return Result.Fail("The crews are being changed. Try again in a moment.");
        }
    }

    private async Task<Result> TakeBackLockedAsync(int orderId, int supervisorId, string reason)
    {
        var order = await workOrders.FirstOrDefaultAsync(w => w.Id == orderId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || team is null || report is null) return Result.Fail("Job not found.");
        if (team.SupervisorId != supervisorId) return Result.Fail("Only the supervisor of this crew can change it.");
        if (!Statuses.OpenWorkOrderStatuses.Contains(order.Status)) return Result.Fail("This job is already closed.");
        if (order.Status != Statuses.WorkOrderStatus.Assigned) return Result.Fail("The crew has already set out, so it keeps this job.");
        if (reason.Length is < 5 or > 300) return Result.Fail("Say why the job needs another crew (5 to 300 characters).");

        await GiveBackAsync(order, report, supervisorId, reason, NotificationKinds.JobTakenBack, $"{report.Reference} needs another crew. It was with {team.Name}: {reason}");
        notifications.Send(team.LeaderId, report, NotificationKinds.JobTakenBack, $"Your supervisor took back {order.Code}: {reason}", "on the job page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // Closes the job as returned and tells the reviewers; the caller saves.
    private async Task GiveBackAsync(WorkOrder order, Report report, int actorId, string reason, string kind, string message)
    {
        order.Status = Statuses.WorkOrderStatus.Returned;
        report.Stage = Statuses.ReportStage.Waiting;
        history.RecordWork(order, actorId, Statuses.WorkOrderEventStep.Returned, reason);
        history.RecordReport(report, actorId, Statuses.ReportEventEventType.Reviewed, "Waiting for a team.");
        var reviewers = await users.ListAsync(u => u.MunicipalityId == report.MunicipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive);
        foreach (var reviewer in reviewers) notifications.Send(reviewer.Id, report, kind, message, "in Review and assign");
    }

    private async Task<Result<Job>> LoadAsync(int orderId, int userId)
    {
        var order = await workOrders.FindAsync(orderId);
        if (order is null) return Result<Job>.Fail("Job not found.");
        var team = await teams.FindForMemberAsync(userId);
        if (team is null || team.Id != order.TeamId) return Result<Job>.Fail("This job belongs to another crew.");
        var report = await reports.FindAsync(order.ReportId);
        if (report is null) return Result<Job>.Fail("Job not found.");
        return Result<Job>.Ok(new Job(order, team, report));
    }

    private static bool IsOnSite(WorkOrder order) =>
        order.Status is Statuses.WorkOrderStatus.Arrived or Statuses.WorkOrderStatus.InProgress or Statuses.WorkOrderStatus.SentBack;

    // A crew is in one place at a time: another job on the way, on site or in progress blocks it.
    private Task<bool> CrewIsBusyAsync(WorkOrder order) =>
        workOrders.AnyAsync(w => w.TeamId == order.TeamId && w.Id != order.Id && Statuses.BusyWorkOrderStatuses.Contains(w.Status));
}
