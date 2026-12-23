using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public interface IReportRepository : IRepository<Report>
{
    /// <summary>One report with its category, area and reporter, or null (also null when it belongs to another city).</summary>
    Task<Report?> GetWithDetailsAsync(int id);
    Task<List<Report>> ListForReporterAsync(int reporterId);
    /// <summary>The reports in one stage, oldest first (the review queue is stage "review").</summary>
    Task<List<Report>> ListByStageAsync(string stage);
    Task<Dictionary<string, int>> CountByStageAsync();
    /// <summary>The next free reference for a year, for example RN-2026-0432. Looks at every city: a reference is unique everywhere.</summary>
    Task<string> NextReferenceAsync(int year);
    /// <summary>Open reports of the same category within some metres of a point: candidates for "this is a duplicate".</summary>
    Task<List<Report>> FindNearbyOpenAsync(int categoryId, decimal lat, decimal lng, int meters);
}

public sealed class ReportRepository(ApplicationDbContext db) : Repository<Report>(db), IReportRepository
{
    public Task<Report?> GetWithDetailsAsync(int id) =>
        Set.Include(r => r.Category).Include(r => r.Area).Include(r => r.Reporter).FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Report>> ListForReporterAsync(int reporterId) =>
        Set.Include(r => r.Category).Include(r => r.Area).Where(r => r.ReporterId == reporterId).OrderByDescending(r => r.CreatedAt).ToListAsync();

    public Task<List<Report>> ListByStageAsync(string stage) =>
        Set.Where(r => r.Stage == stage).OrderBy(r => r.CreatedAt).ToListAsync();

    public async Task<Dictionary<string, int>> CountByStageAsync() =>
        await Set.GroupBy(r => r.Stage).Select(g => new { Stage = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Stage, x => x.Count);

    public async Task<string> NextReferenceAsync(int year)
    {
        var prefix = $"RN-{year}-";
        // IgnoreQueryFilters: the city filter would hide other cities' numbers and two cities would get the same one.
        var last = await Set.IgnoreQueryFilters().Where(r => r.Reference.StartsWith(prefix))
            .OrderByDescending(r => r.Reference).Select(r => r.Reference).FirstOrDefaultAsync();
        var next = last is not null && int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
        // If two people save at the same moment the unique index on reference refuses the second: the service tries again.
        return $"{prefix}{next:0000}";
    }

    public Task<List<Report>> FindNearbyOpenAsync(int categoryId, decimal lat, decimal lng, int meters)
    {
        // A box around the point is close enough to suggest duplicates (1 degree of latitude is about 111 km).
        var latDelta = meters / 111_000m;
        var lngDelta = meters / (111_000m * (decimal)Math.Cos((double)lat * Math.PI / 180));
        return Set.Where(r => r.CategoryId == categoryId
                              && Statuses.OpenReportStages.Contains(r.Stage)
                              && r.Lat >= lat - latDelta && r.Lat <= lat + latDelta
                              && r.Lng >= lng - lngDelta && r.Lng <= lng + lngDelta)
            .OrderBy(r => r.CreatedAt).ToListAsync();
    }
}
