using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>What the order of a crew's jobs is worked out from. <see cref="DueAt"/> is the deadline now, with any extra time.
/// <see cref="Paused"/>: the crew was going there and was called to an emergency.</summary>
public sealed record CrewJobPoint(int OrderId, int TeamId, string Status, string Priority, DateTime DueAt, decimal Lat, decimal Lng, bool Paused = false);

public sealed record CrewPlace(decimal Lat, decimal Lng);

/// <summary>Reads for <c>Services/Work/CrewOrder.cs</c>, which has the rule itself.</summary>
public interface ICrewOrderRepository
{
    /// <summary>The jobs these crews still have to do, or those of every crew of the city. In no order.</summary>
    Task<List<CrewJobPoint>> ListJobsAsync(IReadOnlyCollection<int>? teamIds);
    /// <summary>The crews among these whose vehicle has ever sent its place.</summary>
    Task<List<int>> ListTrackedAsync(IReadOnlyCollection<int> teamIds);
    /// <summary>For each crew the last time a job was given, taken, moved on, handed in, checked or got more time.</summary>
    Task<Dictionary<int, DateTime>> LastChangesAsync(IReadOnlyCollection<int> teamIds);
    /// <summary>The last known place of the crew's vehicle between two moments.</summary>
    Task<CrewPlace?> FindPlaceAsync(int teamId, DateTime since, DateTime until);
}

public sealed class CrewOrderRepository(ApplicationDbContext db) : ICrewOrderRepository
{
    public async Task<List<CrewJobPoint>> ListJobsAsync(IReadOnlyCollection<int>? teamIds) =>
        (await (from w in db.WorkOrders
                join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
                join r in db.Reports on w.ReportId equals r.Id   // the city filter is on the report
                where Statuses.TodoWorkOrderStatuses.Contains(w.Status) && (teamIds == null || teamIds.Contains(w.TeamId))
                select new
                {
                    w.Id, w.TeamId, w.Status, r.Priority, due.DueAt, r.Lat, r.Lng,
                    // Only an emergency puts a job back to "assigned" after the crew set out (ReviewService.AssignAsync), so its own steps tell it.
                    Paused = w.Status == Statuses.WorkOrderStatus.Assigned && db.WorkOrderEvents.Any(e => e.WorkOrderId == w.Id && e.Step == Statuses.WorkOrderEventStep.OnWay),
                }).ToListAsync())
        .Select(x => new CrewJobPoint(x.Id, x.TeamId, x.Status, x.Priority, x.DueAt, x.Lat, x.Lng, x.Paused)).ToList();

    public Task<List<int>> ListTrackedAsync(IReadOnlyCollection<int> teamIds) =>
        db.Teams.Where(t => teamIds.Contains(t.Id) && db.VehiclePositions.Any(p => p.VehicleId == t.VehicleId)).Select(t => t.Id).ToListAsync();

    public async Task<Dictionary<int, DateTime>> LastChangesAsync(IReadOnlyCollection<int> teamIds)
    {
        var orders = db.WorkOrders.Where(w => teamIds.Contains(w.TeamId));
        var steps = await (from w in orders join e in db.WorkOrderEvents on w.Id equals e.WorkOrderId group e.CreatedAt by w.TeamId into g select new { g.Key, At = g.Max() }).ToListAsync();
        var checks = await (from w in orders join c in db.WorkChecks on w.Id equals c.WorkOrderId group c.CheckedAt by w.TeamId into g select new { g.Key, At = g.Max() }).ToListAsync();
        var moved = await (from w in orders join x in db.DeadlineExtensions on w.Id equals x.WorkOrderId group x.CreatedAt by w.TeamId into g select new { g.Key, At = g.Max() }).ToListAsync();
        return steps.Concat(checks).Concat(moved).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Max(x => x.At));
    }

    public async Task<CrewPlace?> FindPlaceAsync(int teamId, DateTime since, DateTime until) =>
        await (from t in db.Teams
               join p in db.VehiclePositions on t.VehicleId equals (int?)p.VehicleId
               where t.Id == teamId && p.RecordedAt >= since && p.RecordedAt <= until
               orderby p.RecordedAt descending
               select new CrewPlace(p.Lat, p.Lng)).FirstOrDefaultAsync();
}
