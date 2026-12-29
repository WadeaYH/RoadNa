using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public interface IAiCardRepository : IRepository<AiCard>
{
    /// <summary>The next report card for the AI in all cities, new ones first, then the ones it could not answer before. Null when nothing is due.</summary>
    Task<int?> NextReportDueAsync(DateTime now, IReadOnlyCollection<int> except);
    /// <summary>A report card that still waits for its answer, with its report. Null when it is finished or the report was decided. <paramref name="toRead"/>: nothing will be changed.</summary>
    Task<AiCard?> OpenReportCardAsync(int cardId, bool toRead);
    /// <summary>The cards of a report that are not finished.</summary>
    Task<List<AiCard>> ListOpenAsync(int reportId);
    /// <summary>The newest card of a report. Only to read.</summary>
    Task<AiCard?> ReadLatestAsync(int reportId);
    Task<int> CountOfReportAsync(int reportId);
    /// <summary>All cards of these reports, the reviewer's and the crew's. Only to read.</summary>
    Task<List<AiCard>> ListForJobsAsync(IReadOnlyCollection<int> reportIds);
    /// <summary>What the residents ticked in these reports and in the reports that were joined into them.</summary>
    Task<List<(int ReportId, string Flag)>> ListTicksAsync(IReadOnlyCollection<int> reportIds);
    /// <summary>A report whose crew still has to go there and that has no sentence for them as it is now, in all cities. The nearest deadline first. Null when nothing is due.</summary>
    Task<int?> NextJobDueAsync(DateTime now, IReadOnlyCollection<int> except);
}

public sealed class AiCardRepository(ApplicationDbContext db) : Repository<AiCard>(db), IAiCardRepository
{
    private IQueryable<AiCard> OfReports => Set.Where(c => c.Kind == Statuses.AiCardKind.Report);
    // A report that was decided needs no card any more.
    private IQueryable<AiCard> Open => OfReports.Where(c => c.FinishedAt == null && (c.Report!.Stage == Statuses.ReportStage.Review || c.Report.Stage == Statuses.ReportStage.Waiting));

    public Task<int?> NextReportDueAsync(DateTime now, IReadOnlyCollection<int> except) =>
        Open.Where(c => (c.NextTryAt == null || c.NextTryAt <= now) && !except.Contains(c.Id)).OrderBy(c => c.Tries).ThenBy(c => c.AskedAt).Select(c => (int?)c.Id).FirstOrDefaultAsync();

    public Task<AiCard?> OpenReportCardAsync(int cardId, bool toRead) =>
        (toRead ? Open.AsNoTracking() : Open).Include(c => c.Report).FirstOrDefaultAsync(c => c.Id == cardId);

    public Task<List<AiCard>> ListOpenAsync(int reportId) => OfReports.Where(c => c.ReportId == reportId && c.FinishedAt == null).ToListAsync();

    public Task<AiCard?> ReadLatestAsync(int reportId) => OfReports.AsNoTracking().Where(c => c.ReportId == reportId).OrderByDescending(c => c.Id).FirstOrDefaultAsync();

    public Task<int> CountOfReportAsync(int reportId) => OfReports.CountAsync(c => c.ReportId == reportId);

    public Task<List<AiCard>> ListForJobsAsync(IReadOnlyCollection<int> reportIds) =>
        Set.AsNoTracking().Where(c => (c.Kind == Statuses.AiCardKind.Report || c.Kind == Statuses.AiCardKind.Crew) && c.ReportId != null && reportIds.Contains(c.ReportId.Value)).ToListAsync();

    public async Task<List<(int ReportId, string Flag)>> ListTicksAsync(IReadOnlyCollection<int> reportIds)
    {
        var into = reportIds.Distinct().ToDictionary(id => id, id => id);
        // A report can be joined into one that is joined into another one later.
        for (var next = into.Keys.ToList(); next.Count > 0;)
        {
            var joined = await Db.Reports.Where(r => r.Stage == Statuses.ReportStage.Merged && r.DuplicateOfId != null && next.Contains(r.DuplicateOfId.Value))
                .Select(r => new { r.Id, Into = r.DuplicateOfId!.Value }).ToListAsync();
            next = joined.Where(j => into.TryAdd(j.Id, into[j.Into])).Select(j => j.Id).ToList();
        }
        var ids = into.Keys.ToList();
        return (await Db.ReportFlags.Where(f => ids.Contains(f.ReportId)).Select(f => new { f.ReportId, f.Flag }).ToListAsync())
            .Select(f => (into[f.ReportId], f.Flag)).Distinct().ToList();
    }

    // A card of the crew counts while no newer card of the reviewer exists: then the report or its photos changed.
    public Task<int?> NextJobDueAsync(DateTime now, IReadOnlyCollection<int> except) =>
        Db.WorkOrders.Where(w => Statuses.TodoWorkOrderStatuses.Contains(w.Status) && !except.Contains(w.ReportId)
                && !Set.Any(c => c.Kind == Statuses.AiCardKind.Crew && c.ReportId == w.ReportId && (c.FinishedAt != null || c.NextTryAt > now)
                    && !Set.Any(r => r.Kind == Statuses.AiCardKind.Report && r.ReportId == w.ReportId && r.Id > c.Id)))
            .OrderBy(w => w.DueAt).ThenBy(w => w.Id).Select(w => (int?)w.ReportId).FirstOrDefaultAsync();
}
