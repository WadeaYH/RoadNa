using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A repair that came back once: the supervisor sent it back, or the resident reopened the report.</summary>
public sealed record ReturnRow(int ReportId, string Title, string? Area, DateTime At, bool ByResident);

/// <summary>A crew and its leader.</summary>
public sealed record CrewNameRow(int TeamId, string Name, string Leader, string Department, int LeaderId);

/// <summary>A job a crew still has to do.</summary>
public sealed record CrewJobRow(int TeamId, string Title, string? Area, string Status, string Priority, DateTime DueAt);

/// <summary>How many jobs a crew handed in during a time, and how many of all its jobs wait for the supervisor.</summary>
public sealed record CrewDoneRow(int TeamId, int Done, int Checking);

/// <summary>
/// The rows behind the dashboard's trends. It only reads. Every query starts from (or joins) a table that has the city
/// filter: reports, work orders or teams. So a person only ever gets their own city.
/// </summary>
public interface ITrendRepository
{
    /// <summary>When each report was received, since a moment.</summary>
    Task<List<DateTime>> ListReceivedTimesAsync(DateTime since);
    /// <summary>The same without the rejected, repeated and withdrawn ones: when problems get reported.</summary>
    Task<List<DateTime>> ListProblemTimesAsync(DateTime since);
    /// <summary>When each closed report was closed, since a moment.</summary>
    Task<List<DateTime>> ListClosedTimesAsync(DateTime since);
    Task<List<int>> ListStarsAsync(DateTime since);
    Task<List<ReturnRow>> ListReturnsAsync(DateTime since);
    /// <summary>How many times a supervisor checked a job since a moment (approved or sent back).</summary>
    Task<int> CountChecksAsync(DateTime since);
    Task<List<CrewNameRow>> ListCrewsAsync();
    /// <summary>The jobs crews still have to do. The one the crew is on comes first, then the queue.</summary>
    Task<List<CrewJobRow>> ListCrewJobsAsync();
    /// <summary>What each crew handed in from <paramref name="since"/> until <paramref name="until"/> (or until now).</summary>
    Task<List<CrewDoneRow>> ListCrewDoneAsync(DateTime since, DateTime? until = null);
}

public sealed class TrendRepository(ApplicationDbContext db) : ITrendRepository
{
    // A sent-back job is still the crew's to do.
    private static readonly string[] ToDo = [.. Statuses.BusyWorkOrderStatuses, Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.SentBack];
    private static readonly string[] HandedIn = [Statuses.WorkOrderStatus.Checking, Statuses.WorkOrderStatus.Approved];

    public Task<List<DateTime>> ListReceivedTimesAsync(DateTime since) =>
        db.Reports.Where(r => r.CreatedAt >= since).Select(r => r.CreatedAt).ToListAsync();

    public Task<List<DateTime>> ListProblemTimesAsync(DateTime since) =>
        db.Reports.Where(r => r.CreatedAt >= since && !MapRules.NotCounted.Contains(r.Stage)).Select(r => r.CreatedAt).ToListAsync();

    public Task<List<DateTime>> ListClosedTimesAsync(DateTime since) =>
        (from r in db.Reports
         join c in db.ReportClosed on r.Id equals c.ReportId
         where r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= since
         select c.ClosedAt).ToListAsync();

    public Task<List<int>> ListStarsAsync(DateTime since) =>
        (from x in db.Ratings join r in db.Reports on x.ReportId equals r.Id where x.CreatedAt >= since select (int)x.Stars).ToListAsync();

    public async Task<List<ReturnRow>> ListReturnsAsync(DateTime since)
    {
        var sentBack = await (from c in db.WorkChecks
                              join w in db.WorkOrders on c.WorkOrderId equals w.Id
                              join r in db.Reports on w.ReportId equals r.Id
                              join a in db.Areas on r.AreaId equals a.Id into areas
                              from a in areas.DefaultIfEmpty()
                              where c.Decision == Statuses.WorkCheckDecision.SentBack && c.CheckedAt >= since
                              select new { r.Id, r.Title, Area = a.Name, At = c.CheckedAt }).ToListAsync();
        var reopened = await (from q in db.ReopenRequests
                              join r in db.Reports on q.ReportId equals r.Id
                              join a in db.Areas on r.AreaId equals a.Id into areas
                              from a in areas.DefaultIfEmpty()
                              where q.CreatedAt >= since
                              select new { r.Id, r.Title, Area = a.Name, At = q.CreatedAt }).ToListAsync();
        return sentBack.Select(x => new ReturnRow(x.Id, x.Title, x.Area, x.At, false))
            .Concat(reopened.Select(x => new ReturnRow(x.Id, x.Title, x.Area, x.At, true))).ToList();
    }

    public Task<int> CountChecksAsync(DateTime since) =>
        (from c in db.WorkChecks join w in db.WorkOrders on c.WorkOrderId equals w.Id where c.CheckedAt >= since select c.Id).CountAsync();

    public async Task<List<CrewNameRow>> ListCrewsAsync() =>
        (await (from t in db.Teams.Open()
                join d in db.Departments on t.DepartmentId equals d.Id
                join l in db.AppUsers on t.LeaderId equals l.Id
                orderby t.Name
                select new { t.Id, t.Name, t.LeaderId, Leader = l.FullName, Department = d.Name }).ToListAsync())
        .Select(x => new CrewNameRow(x.Id, x.Name, x.Leader, x.Department, x.LeaderId)).ToList();

    public async Task<List<CrewJobRow>> ListCrewJobsAsync() =>
        (await (from w in db.WorkOrders
                join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
                join r in db.Reports on w.ReportId equals r.Id
                join a in db.Areas on r.AreaId equals a.Id into areas
                from a in areas.DefaultIfEmpty()
                where ToDo.Contains(w.Status)
                orderby Statuses.BusyWorkOrderStatuses.Contains(w.Status) ? 0 : 1, w.QueuePosition, w.CreatedAt
                select new { w.TeamId, r.Title, Area = a.Name, w.Status, r.Priority, due.DueAt }).ToListAsync())
        .Select(x => new CrewJobRow(x.TeamId, x.Title, x.Area, x.Status, x.Priority, x.DueAt)).ToList();

    public async Task<List<CrewDoneRow>> ListCrewDoneAsync(DateTime since, DateTime? until = null)
    {
        // Reopening a report also writes a "submitted" step, by the resident. That is not work the crew did.
        var orders = await (from w in db.WorkOrders
                            where HandedIn.Contains(w.Status)
                            let done = db.WorkOrderEvents.Any(e => e.WorkOrderId == w.Id && e.Step == Statuses.WorkOrderEventStep.Submitted && e.CreatedAt >= since && (until == null || e.CreatedAt < until)
                                && !db.ReopenRequests.Any(q => q.WorkOrderId == w.Id && q.RequestedById == e.ActorId))
                            where done || w.Status == Statuses.WorkOrderStatus.Checking
                            select new { w.TeamId, w.Status, Done = done }).ToListAsync();
        return orders.GroupBy(o => o.TeamId)
            .Select(g => new CrewDoneRow(g.Key, g.Count(o => o.Done), g.Count(o => o.Status == Statuses.WorkOrderStatus.Checking))).ToList();
    }
}
