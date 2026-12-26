using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

/// <summary>Tells the supervisor of a crew, once, when its job passes the deadline. A deadline that is moved and passes again is told again.</summary>
public interface ILateJobService
{
    /// <summary>Looks at one city. Returns how many jobs became late.</summary>
    Task<int> TellAsync(int cityId);
}

public sealed class LateJobService(IWorkOrderRepository workOrders, INotificationService notifications, IUnitOfWork unitOfWork, TimeProvider clock) : ILateJobService
{
    // The lock keeps a second running copy of the site from telling the same job.
    public Task<int> TellAsync(int cityId) => unitOfWork.LockedAsync($"late-jobs-{cityId}", async () =>
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var late = await workOrders.ListNewlyLateAsync(now);
        foreach (var job in late)
        {
            job.LateToldAt = now;
            var body = job.Status == Statuses.WorkOrderStatus.Checking
                ? $"{job.Report.Reference} is past its deadline and waits for your check: {job.Report.Title}"
                : $"{job.Team.Name} is past the deadline of {job.Report.Reference}: {job.Report.Title}";
            notifications.Send(job.Team.SupervisorId, job.Report, NotificationKinds.JobLate, body);
        }
        await unitOfWork.SaveChangesAsync();
        return late.Count;
    });
}
