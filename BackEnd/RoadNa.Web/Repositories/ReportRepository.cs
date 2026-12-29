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
    /// <summary>One page of one person's reports. <paramref name="stages"/> null means every stage; the words look in the title, number, category and area.</summary>
    Task<Paged<Report>> PageForReporterAsync(int reporterId, IReadOnlyCollection<string>? stages, string? words, bool oldestFirst, int page, int size);
    /// <summary>How many of this person's reports are in each stage, for the same words.</summary>
    Task<Dictionary<string, int>> CountForReporterAsync(int reporterId, string? words);
    /// <summary>The reports in one stage, oldest first (the review queue is stage "review").</summary>
    Task<List<Report>> ListByStageAsync(string stage);
    /// <summary>
    /// One page of the reviewer's queue: the reports of a stage, critical first and then the oldest. <paramref name="returned"/> keeps only
    /// those whose last crew gave the job back (true) or leaves them out (false). The words look in the number, title, area and kind of problem.
    /// </summary>
    Task<Paged<Report>> PageQueueAsync(string stage, bool? returned, string? words, int page, int size);
    Task<int> CountQueueAsync(string stage, bool? returned, string? words);
    /// <summary>The report that waits longest at this step, whatever its priority.</summary>
    Task<Report?> OldestAsync(string stage);
    /// <summary>The first critical report nobody has reviewed yet.</summary>
    Task<Report?> FirstEmergencyAsync();
    /// <summary>The first waiting report of these kinds of problem in a city, in the order of the queue.</summary>
    Task<Report?> FirstWaitingAsync(int municipalityId, IReadOnlyCollection<int> categoryIds);
    Task<Dictionary<string, int>> CountByStageAsync(int? supervisorId = null);
    /// <summary>The next free reference for a year, for example RN-2026-0432. Looks at every city: a reference is unique everywhere.</summary>
    Task<string> NextReferenceAsync(int year);
    /// <summary>Open reports of the same category within some metres of a point: candidates for "this is a duplicate".</summary>
    Task<List<Report>> FindNearbyOpenAsync(int categoryId, decimal lat, decimal lng, int meters);
}

public sealed class ReportRepository(ApplicationDbContext db) : Repository<Report>(db), IReportRepository
{
    public Task<Report?> GetWithDetailsAsync(int id) =>
        // Never include the reporter: the account of a resident of another city is hidden, and the whole report would be lost with it.
        Set.Include(r => r.Category).Include(r => r.Area).Include(r => r.Municipality).FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Report>> ListForReporterAsync(int reporterId) =>
        Set.Include(r => r.Category).Include(r => r.Area).Include(r => r.Municipality).Where(r => r.ReporterId == reporterId).OrderByDescending(r => r.CreatedAt).ToListAsync();

    public Task<Paged<Report>> PageForReporterAsync(int reporterId, IReadOnlyCollection<string>? stages, string? words, bool oldestFirst, int page, int size)
    {
        var mine = Mine(reporterId, words);
        if (stages is not null) mine = mine.Where(r => stages.Contains(r.Stage));
        var ordered = oldestFirst ? mine.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id) : mine.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id);
        return ordered.Include(r => r.Category).Include(r => r.Area).Include(r => r.Municipality).ToPagedAsync(page, size);
    }

    public Task<Dictionary<string, int>> CountForReporterAsync(int reporterId, string? words) =>
        Mine(reporterId, words).GroupBy(r => r.Stage).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);

    private IQueryable<Report> Mine(int reporterId, string? words)
    {
        var mine = Set.Where(r => r.ReporterId == reporterId);
        return words is null ? mine
            : mine.WhereFound(words, r => r.Reference.Contains(words),
                part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Category.Name).Contains(part) || NameSearch.Folded(r.Area!.Name).Contains(part));
    }

    public Task<List<Report>> ListByStageAsync(string stage) =>
        Set.Where(r => r.Stage == stage).OrderBy(r => r.CreatedAt).ToListAsync();

    public Task<Paged<Report>> PageQueueAsync(string stage, bool? returned, string? words, int page, int size) =>
        Urgent(Queue(stage, returned, words)).ToPagedAsync(page, size);

    public Task<int> CountQueueAsync(string stage, bool? returned, string? words) => Queue(stage, returned, words).CountAsync();

    public Task<Report?> OldestAsync(string stage) => Set.Where(r => r.Stage == stage).OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).FirstOrDefaultAsync();

    public Task<Report?> FirstEmergencyAsync() =>
        Urgent(Set.Where(r => r.Stage == Statuses.ReportStage.Review && r.Priority == Statuses.ReportPriority.Critical)).FirstOrDefaultAsync();

    public Task<Report?> FirstWaitingAsync(int municipalityId, IReadOnlyCollection<int> categoryIds) =>
        Urgent(Set.Where(r => r.Stage == Statuses.ReportStage.Waiting && r.MunicipalityId == municipalityId && categoryIds.Contains(r.CategoryId))).FirstOrDefaultAsync();

    private IQueryable<Report> Queue(string stage, bool? returned, string? words)
    {
        var queue = Set.Where(r => r.Stage == stage);
        if (returned is bool back)
            queue = queue.Where(r => (Db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => w.Status).FirstOrDefault()
                == Statuses.WorkOrderStatus.Returned) == back);
        if (words is not null)
            queue = queue.WhereFound(words, r => r.Reference.Contains(words),
                part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Area!.Name).Contains(part) || NameSearch.Folded(r.Category.Name).Contains(part));
        return queue;
    }

    private static IQueryable<Report> Urgent(IQueryable<Report> queue) =>
        queue.OrderByDescending(r => r.Priority == Statuses.ReportPriority.Critical ? 3 : r.Priority == Statuses.ReportPriority.High ? 2 : r.Priority == Statuses.ReportPriority.Medium ? 1 : 0)
            .ThenBy(r => r.CreatedAt).ThenBy(r => r.Id);

    public async Task<Dictionary<string, int>> CountByStageAsync(int? supervisorId = null) =>
        await Set.OfSupervisor(Db, supervisorId).GroupBy(r => r.Stage).Select(g => new { Stage = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Stage, x => x.Count);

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
