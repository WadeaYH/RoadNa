using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>An escalation waiting for the manager, with the names the dashboard shows.</summary>
public sealed record EscalationRow(int Id, string Code, string Title, string Reference, string Reason, string RaisedByName, DateTime RaisedAt);

/// <summary>An open job that is late or close to its deadline.</summary>
public sealed record AttentionRow(
    int WorkOrderId, string Code, int ReportId, string Reference, string Title, string Priority,
    string Department, string? Area, string Owner, string Status, DateTime DueAt);

/// <summary>Reports received and reports closed on one day (a day in Jordan).</summary>
public sealed record DayCount(DateTime Day, int Received, int Closed);

/// <summary>How many crews a department has and how many of them are busy.</summary>
public sealed record DepartmentLoad(int DepartmentId, string Name, int Teams, int Busy);

/// <summary>One report as a point on the heatmap.</summary>
/// <summary>A report as a pin on the operations map: where it is and which stage it has reached.</summary>
public sealed record MapReport(int Id, string Reference, string Title, decimal Lat, decimal Lng, string Stage, string Priority, string? Area, string? Address, DateTime CreatedAt);

public sealed record ReportPoint(int Id, string Reference, string Title, decimal Lat, decimal Lng, int CategoryId, int? AreaId, DateTime CreatedAt);

public sealed record RatingSummary(double? Average, int Count);

/// <summary>
/// A finished report for the archive (closed, rejected, merged or withdrawn). <see cref="BeforeUrl"/> is the crew's before photo or else the resident's own,
/// <see cref="AfterUrl"/> the newest after photo; a report without photos is shown by its place.
/// </summary>
public sealed record ArchiveRow(
    int ReportId, string Reference, string Title, string Category, string? Area, string Stage, string Priority,
    string? Department, DateTime CreatedAt, DateTime? ClosedAt, int? Stars,
    string? Team, string? BeforeUrl, string? AfterUrl, decimal Lat, decimal Lng);

/// <summary>An open work order with what the Deadlines screen shows. <paramref name="Escalated"/>: it waits for the manager's decision.</summary>
public sealed record OrderRow(
    int WorkOrderId, string Code, int ReportId, string Reference, string Title, string Priority, string Status,
    string Department, string Team, string? Area, string Leader, DateTime CreatedAt, DateTime DueAt, int ReworkCount, string Category,
    int SupervisorId, bool Escalated);

/// <summary>
/// Read queries that join several tables for the staff screens (dashboard, SLA, archive). Like <see cref="IFigureRepository"/>
/// each one starts from a table that has the city filter, so a person only gets their own city.
/// </summary>
public interface IOverviewRepository
{
    Task<List<EscalationRow>> ListEscalationsAsync(int managerId);
    /// <summary>Open jobs due before the given moment (late ones included), the most late first.</summary>
    Task<List<AttentionRow>> ListDueBeforeAsync(DateTime until, int take);
    Task<List<OrderRow>> ListOpenOrdersAsync();
    /// <summary>One entry per day from <paramref name="since"/> to <paramref name="until"/>, empty days included.</summary>
    Task<List<DayCount>> CountPerDayAsync(DateTime since, DateTime until);
    Task<int> CountOpenReportsAsync();
    Task<int> CountReceivedSinceAsync(DateTime since);
    Task<List<DepartmentLoad>> ListDepartmentLoadAsync();
    Task<RatingSummary> GetRatingSummaryAsync(DateTime since);
    Task<List<ArchiveRow>> ListArchiveAsync(int take);
    /// <summary>Every report received since a date, newest first, as a point (at most <paramref name="take"/>).</summary>
    Task<List<ReportPoint>> ListReportPointsAsync(DateTime since, int take);
    /// <summary>The reports that are still open, plus the ones closed since a date, newest first (at most <paramref name="take"/>).</summary>
    Task<List<MapReport>> ListMapReportsAsync(DateTime closedSince, int take);
}

public sealed class OverviewRepository(ApplicationDbContext db) : IOverviewRepository
{
    public async Task<List<EscalationRow>> ListEscalationsAsync(int managerId)
    {
        var rows = await (from e in db.Escalations
                          join w in db.WorkOrders on e.WorkOrderId equals w.Id          // work orders carry the city filter
                          join r in db.Reports on w.ReportId equals r.Id
                          join u in db.AppUsers on e.RaisedById equals u.Id
                          where e.SentToId == managerId && !db.EscalationDecisions.Any(d => d.EscalationId == e.Id)
                          orderby e.RaisedAt
                          select new { e.Id, w.Code, r.Title, r.Reference, e.Reason, u.FullName, e.RaisedAt }).ToListAsync();
        return rows.Select(x => new EscalationRow(x.Id, x.Code, x.Title, x.Reference, x.Reason, x.FullName, x.RaisedAt)).ToList();
    }

    public async Task<List<AttentionRow>> ListDueBeforeAsync(DateTime until, int take) =>
        (await OrderQuery().Where(o => o.DueAt < until).OrderBy(o => o.DueAt).Take(take).ToListAsync()).Select(ToAttention).ToList();

    public async Task<List<OrderRow>> ListOpenOrdersAsync() =>
        (await OrderQuery().OrderBy(o => o.DueAt).ToListAsync())
        .Select(o => new OrderRow(o.WorkOrderId, o.Code, o.ReportId, o.Reference, o.Title, o.Priority, o.Status,
            o.Department, o.Team, o.Area, o.Owner, o.CreatedAt, o.DueAt, o.ReworkCount, o.Category, o.SupervisorId, o.Escalated)).ToList();

    // One query shape for "open work orders with their report, crew, department, leader and deadline".
    private IQueryable<OrderLine> OrderQuery() =>
        from w in db.WorkOrders
        join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
        join r in db.Reports on w.ReportId equals r.Id
        join t in db.Teams on w.TeamId equals t.Id
        join d in db.Departments on t.DepartmentId equals d.Id
        join l in db.AppUsers on t.LeaderId equals l.Id
        join a in db.Areas on r.AreaId equals a.Id into areas
        from a in areas.DefaultIfEmpty()
        where Statuses.OpenWorkOrderStatuses.Contains(w.Status)
        select new OrderLine
        {
            WorkOrderId = w.Id, Code = w.Code, ReportId = r.Id, Reference = r.Reference, Title = r.Title, Priority = r.Priority,
            Status = w.Status, Department = d.Name, Team = t.Name, Area = a.Name, Owner = l.FullName,
            CreatedAt = w.CreatedAt, DueAt = due.DueAt, ReworkCount = due.ReworkCount, Category = r.Category.Name, SupervisorId = t.SupervisorId,
            Escalated = db.Escalations.Any(e => e.WorkOrderId == w.Id && !db.EscalationDecisions.Any(d => d.EscalationId == e.Id)),
        };

    private static AttentionRow ToAttention(OrderLine o) =>
        new(o.WorkOrderId, o.Code, o.ReportId, o.Reference, o.Title, o.Priority, o.Department, o.Area, o.Owner, o.Status, o.DueAt);

    // A plain class (not a record) so EF can fill it with object initialisers and the rows can still be filtered before they are built.
    private sealed class OrderLine
    {
        public int WorkOrderId { get; init; }
        public string Code { get; init; } = "";
        public int ReportId { get; init; }
        public string Reference { get; init; } = "";
        public string Title { get; init; } = "";
        public string Priority { get; init; } = "";
        public string Status { get; init; } = "";
        public string Department { get; init; } = "";
        public string Team { get; init; } = "";
        public string? Area { get; init; }
        public string Category { get; init; } = "";
        public string Owner { get; init; } = "";
        public DateTime CreatedAt { get; init; }
        public DateTime DueAt { get; init; }
        public int ReworkCount { get; init; }
        public int SupervisorId { get; init; }
        public bool Escalated { get; init; }
    }

    public async Task<List<DayCount>> CountPerDayAsync(DateTime since, DateTime until)
    {
        var received = await db.Reports.Where(r => r.CreatedAt >= since).Select(r => r.CreatedAt).ToListAsync();
        var closed = await (from r in db.Reports join c in db.ReportClosed on r.Id equals c.ReportId
                            where r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= since select c.ClosedAt).ToListAsync();
        // A day is a day in Jordan: a report sent at 1 am belongs to that night's date, not to the day before.
        var start = AmmanTime.ToLocal(since).Date;
        var days = (int)(AmmanTime.ToLocal(until).Date.AddDays(1) - start).TotalDays;
        return Enumerable.Range(0, Math.Max(days, 1)).Select(i =>
        {
            var day = start.AddDays(i);
            return new DayCount(day, received.Count(x => AmmanTime.ToLocal(x).Date == day), closed.Count(x => AmmanTime.ToLocal(x).Date == day));
        }).ToList();
    }

    public Task<int> CountOpenReportsAsync() => db.Reports.CountAsync(r => Statuses.OpenReportStages.Contains(r.Stage));

    public Task<int> CountReceivedSinceAsync(DateTime since) => db.Reports.CountAsync(r => r.CreatedAt >= since);

    public async Task<List<DepartmentLoad>> ListDepartmentLoadAsync()
    {
        var teams = await (from t in db.Teams
                           join d in db.Departments on t.DepartmentId equals d.Id
                           join s in db.TeamStatus on t.Id equals s.TeamId
                           select new { d.Id, d.Name, s.Status }).ToListAsync();
        var departments = await db.Departments.OrderBy(d => d.Name).Select(d => new { d.Id, d.Name }).ToListAsync();
        return departments.Select(d => new DepartmentLoad(d.Id, d.Name, teams.Count(t => t.Id == d.Id), teams.Count(t => t.Id == d.Id && t.Status == "busy"))).ToList();
    }

    public async Task<RatingSummary> GetRatingSummaryAsync(DateTime since)
    {
        var stars = await (from x in db.Ratings join r in db.Reports on x.ReportId equals r.Id where x.CreatedAt >= since select (int)x.Stars).ToListAsync();
        return new RatingSummary(stars.Count == 0 ? null : stars.Average(), stars.Count);
    }

    public async Task<List<ArchiveRow>> ListArchiveAsync(int take)
    {
        var rows = await (from r in db.Reports
                          where !Statuses.OpenReportStages.Contains(r.Stage)
                          join c in db.ReportClosed on r.Id equals c.ReportId into closed
                          from c in closed.DefaultIfEmpty()
                          join a in db.Areas on r.AreaId equals a.Id into areas
                          from a in areas.DefaultIfEmpty()
                          join x in db.Ratings on r.Id equals x.ReportId into ratings
                          from x in ratings.DefaultIfEmpty()
                          orderby r.CreatedAt descending
                          select new { r.Id, r.Reference, r.Title, Category = r.Category.Name, Area = a.Name, r.Stage, r.Priority, r.CreatedAt, ClosedAt = (DateTime?)c.ClosedAt, Stars = (int?)x.Stars, r.Lat, r.Lng })
                         .Take(take).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        // The crew that did the work (the one on the report's last work order) and its department.
        var crews = await (from w in db.WorkOrders
                                 where ids.Contains(w.ReportId)
                                 join t in db.Teams on w.TeamId equals t.Id
                                 join d in db.Departments on t.DepartmentId equals d.Id
                                 orderby w.Id
                                 select new { w.ReportId, Department = d.Name, Team = t.Name }).ToListAsync();
        var byReport = crews.GroupBy(c => c.ReportId).ToDictionary(g => g.Key, g => g.Last());
        var work = await (from p in db.WorkPhotos
                          join w in db.WorkOrders on p.WorkOrderId equals w.Id
                          where ids.Contains(w.ReportId)
                          orderby p.TakenAt
                          select new { w.ReportId, p.Kind, p.Url }).ToListAsync();
        var before = work.Where(p => p.Kind == Statuses.WorkPhotoKind.Before).GroupBy(p => p.ReportId).ToDictionary(g => g.Key, g => g.First().Url);
        var after = work.Where(p => p.Kind == Statuses.WorkPhotoKind.After).GroupBy(p => p.ReportId).ToDictionary(g => g.Key, g => g.Last().Url);
        var fromResident = (await db.ReportPhotos.Where(p => ids.Contains(p.ReportId)).OrderBy(p => p.Id).Select(p => new { p.ReportId, p.Url }).ToListAsync())
            .GroupBy(p => p.ReportId).ToDictionary(g => g.Key, g => g.First().Url);
        return rows.Select(r => new ArchiveRow(r.Id, r.Reference, r.Title, r.Category, r.Area, r.Stage, r.Priority,
            byReport.GetValueOrDefault(r.Id)?.Department, r.CreatedAt, r.ClosedAt, r.Stars,
            byReport.GetValueOrDefault(r.Id)?.Team, before.GetValueOrDefault(r.Id) ?? fromResident.GetValueOrDefault(r.Id), after.GetValueOrDefault(r.Id), r.Lat, r.Lng)).ToList();
    }

    public async Task<List<ReportPoint>> ListReportPointsAsync(DateTime since, int take) =>
        (await db.Reports.Where(r => r.CreatedAt >= since).OrderByDescending(r => r.CreatedAt).Take(take)
            .Select(r => new { r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.CategoryId, r.AreaId, r.CreatedAt }).ToListAsync())
        .Select(r => new ReportPoint(r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.CategoryId, r.AreaId, r.CreatedAt)).ToList();

    public async Task<List<MapReport>> ListMapReportsAsync(DateTime closedSince, int take)
    {
        var rows = await (from r in db.Reports
                          join c in db.ReportClosed on r.Id equals c.ReportId into closed
                          from c in closed.DefaultIfEmpty()
                          join a in db.Areas on r.AreaId equals a.Id into areas
                          from a in areas.DefaultIfEmpty()
                          where Statuses.OpenReportStages.Contains(r.Stage) || (r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= closedSince)
                          orderby r.CreatedAt descending
                          select new { r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.Stage, r.Priority, Area = a.Name, r.Address, r.CreatedAt })
                         .Take(take).ToListAsync();
        return rows.Select(r => new MapReport(r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.Stage, r.Priority, r.Area, r.Address, r.CreatedAt)).ToList();
    }
}
