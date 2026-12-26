using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>One job as the staff see it. <see cref="Talk"/> is null for those who do not read the messages (the manager).</summary>
public sealed record JobSheet(TaskDetail Detail, CrewView? Crew, JobTalk? Talk, bool CanGiveHour, bool CanTakeBack);

/// <summary>The read side of the staff's job page. The actions are in <see cref="IEscalationService"/>, <see cref="IWorkOrderService"/> and <see cref="IJobMessageService"/>.</summary>
public interface IJobPageService
{
    /// <summary>The job, or null when it does not exist in this person's city.</summary>
    Task<JobSheet?> GetAsync(int orderId, int userId, string? role);
}

public sealed class JobPageService(ITaskBoardService board, ICrewService crews, IJobMessageService talk, ITeamRepository teams) : IJobPageService
{
    public async Task<JobSheet?> GetAsync(int orderId, int userId, string? role)
    {
        if (await board.GetTaskAsync(orderId, userId, allCrews: true) is not { } detail) return null;
        var order = detail.Order;
        var theirs = role == Statuses.AppUserRole.Supervisor && (await teams.FindAsync(order.TeamId))?.SupervisorId == userId;
        var open = Statuses.OpenWorkOrderStatuses.Contains(order.Status);
        return new JobSheet(detail, await crews.GetCrewAsync(order.TeamId), await talk.GetAsync(orderId, userId),
            CanGiveHour: open && (theirs || role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin),
            CanTakeBack: theirs && order.Status == Statuses.WorkOrderStatus.Assigned);
    }
}
