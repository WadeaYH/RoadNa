using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Figures;

/// <summary>The promise a city makes: how fast it answers and how fast it fixes, per priority.</summary>
public interface ISlaTargetService
{
    /// <summary>The city's targets, most urgent first.</summary>
    Task<List<SlaTarget>> ListAsync();
    Task<Result> SetAsync(int managerId, string priority, int respondHours, int fixHours);
}

public sealed class SlaTargetService(IRepository<SlaTarget> targets, IRepository<AppUser> users, IUnitOfWork unitOfWork, ICurrentUser current) : ISlaTargetService
{
    public async Task<List<SlaTarget>> ListAsync() =>
        (await targets.ListAsync()).OrderByDescending(t => Array.IndexOf(Statuses.SlaTargetPriority.All, t.Priority)).ToList();

    public async Task<Result> SetAsync(int managerId, string priority, int respondHours, int fixHours)
    {
        var manager = await users.FindAsync(managerId);
        if (CityManagers.CityOf(manager, current.MunicipalityId) is not int cityId) return Result.Fail("Only a city manager can change the SLA.");
        if (!Statuses.SlaTargetPriority.All.Contains(priority)) return Result.Fail("Unknown priority.");
        if (respondHours < 1 || fixHours < respondHours || fixHours > 24 * 90) return Result.Fail("Responding must take at least 1 hour and fixing at least as long (up to 90 days).");

        var target = await targets.FirstOrDefaultAsync(t => t.MunicipalityId == cityId && t.Priority == priority);
        if (target is null) targets.Add(new SlaTarget { MunicipalityId = cityId, Priority = priority, RespondHours = (short)respondHours, FixHours = (short)fixHours });
        else
        {
            target.RespondHours = (short)respondHours;
            target.FixHours = (short)fixHours;
        }
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }
}
