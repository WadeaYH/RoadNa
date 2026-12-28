using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Services.Work;

/// <summary>One job as the staff see it. <see cref="Talk"/> is null for those who do not read the messages (the manager), and
/// <see cref="Costs"/> for those who may not see what a repair costs (the reviewer, a supervisor of another crew).
/// <see cref="Decisions"/>: what the manager wrote to the supervisor about an escalation, only for the one who asked, the crew's supervisor and the managers.</summary>
public sealed record JobSheet(TaskDetail Detail, CrewView? Crew, JobTalk? Talk, bool CanGiveHour, bool CanTakeBack,
    JobCosts? Costs = null, bool CanShowPhotos = false, IReadOnlyList<TaskHistoryLine>? Decisions = null);

/// <summary>The read side of the staff's job page. The actions are in <see cref="IEscalationService"/>, <see cref="IWorkOrderService"/> and <see cref="IJobMessageService"/>.</summary>
public interface IJobPageService
{
    /// <summary>The job, or null when it does not exist in this person's city.</summary>
    Task<JobSheet?> GetAsync(int orderId, int userId, string? role);
}

public sealed class JobPageService(ITaskBoardService board, ICrewService crews, IJobMessageService talk, ITeamRepository teams, IFinanceService finance,
    IRepository<Escalation> escalations, IRepository<EscalationDecision> decisions, IRepository<AppUser> users) : IJobPageService
{
    public async Task<JobSheet?> GetAsync(int orderId, int userId, string? role)
    {
        if (await board.GetTaskAsync(orderId, userId, allCrews: true) is not { } detail) return null;
        var order = detail.Order;
        var theirs = role == Statuses.AppUserRole.Supervisor && (await teams.FindAsync(order.TeamId))?.SupervisorId == userId;
        var open = Statuses.OpenWorkOrderStatuses.Contains(order.Status);
        return new JobSheet(detail, await crews.GetCrewAsync(order.TeamId), await talk.GetAsync(orderId, userId),
            CanGiveHour: open && (theirs || role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin),
            CanTakeBack: theirs && order.Status == Statuses.WorkOrderStatus.Assigned,
            Costs: await finance.GetJobCostsAsync(orderId, userId),
            CanShowPhotos: (theirs || role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin)
                && order.Status == Statuses.WorkOrderStatus.Approved && detail.Report.Stage == Statuses.ReportStage.Closed,
            Decisions: await DecisionsAsync(orderId, theirs || role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin ? null : userId));
    }

    private async Task<IReadOnlyList<TaskHistoryLine>> DecisionsAsync(int orderId, int? onlyAskedBy)
    {
        var raised = (await escalations.ListAsync(e => e.WorkOrderId == orderId && (onlyAskedBy == null || e.RaisedById == onlyAskedBy))).Select(e => e.Id).ToList();
        if (raised.Count == 0) return [];
        var made = await decisions.ListAsync(d => raised.Contains(d.EscalationId));
        var ids = made.Select(d => d.DecidedById).Distinct().ToList();
        var names = (await users.ListAsync(u => ids.Contains(u.Id))).ToDictionary(u => u.Id, u => u.FullName);
        return made.Select(d => new TaskHistoryLine(d.DecidedAt, names.GetValueOrDefault(d.DecidedById, "The manager"), $"Decided on the escalation: {d.Message}")).ToList();
    }
}
