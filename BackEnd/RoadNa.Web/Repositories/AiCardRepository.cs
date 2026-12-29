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
}
