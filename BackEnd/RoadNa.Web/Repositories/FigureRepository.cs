using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public sealed record DepartmentMoneyItem(int DepartmentId, string Name, int Year, decimal Budget, decimal Spent)
{
    public decimal Remaining => Budget - Spent;
}
public sealed record OverdueItem(int WorkOrderId, string Code, int ReportId, int TeamId, DateTime DueAt, int ReworkCount);
public sealed record TeamStatusItem(int TeamId, string Name, string Status);
public sealed record AreaCount(int? AreaId, string? AreaName, decimal? Lat, decimal? Lng, int Reports);
/// <summary>What one repair (work order) cost in total, with the names the Finance page shows.</summary>
public sealed record RepairCostItem(int WorkOrderId, string Reference, string Title, int DepartmentId, string? Area, decimal Cost, DateTime? ClosedAt, int Days);
/// <summary>One cost as it was written down, with the job it belongs to. <paramref name="WrittenBy"/> is null for a person who left the city.</summary>
public sealed record CostLine(int Id, int WorkOrderId, string Job, string Reference, string Report, string? Area, int DepartmentId, string Department, string Kind, decimal Amount,
    string? Note, string? WrittenBy, DateTime WrittenAt, DateTime ReportedAt, DateTime? ClosedAt,
    DateTime? VoidedAt = null, string? VoidedBy = null, string? VoidReason = null, bool Replaced = false)
{
    /// <summary>False for a line that was corrected or cancelled: it is shown, and it is in no sum.</summary>
    public bool Counts => VoidedAt is null;
}
public sealed record CategoryCount(int CategoryId, string Name, int Reports);
/// <summary>A job the supervisor approved.</summary>
public sealed record ApprovedJob(DateTime At, bool OnTime);
/// <summary>One city's open reports, and its jobs approved since a date: how many, and how many before their deadline.</summary>
public sealed record CityWork(int MunicipalityId, int Open, int Approved, int OnTime);

/// <summary>
/// The worked-out figures. They read the SQL views, always joined to a table that has the city filter
/// (department, work order, team, report), so a person only ever gets their own city's numbers.
/// </summary>
public interface IFigureRepository
{
    Task<DepartmentMoneyItem?> GetDepartmentMoneyAsync(int departmentId, int year);
    Task<List<DepartmentMoneyItem>> ListDepartmentMoneyAsync(int year);
    /// <summary>Open jobs whose deadline (with extensions) has passed, most late first.</summary>
    Task<List<OverdueItem>> ListOverdueAsync(DateTime now);
    Task<List<TeamStatusItem>> ListTeamStatusAsync();
    /// <summary>Jobs approved since a date: how many, and how many were approved before their deadline.</summary>
    Task<(int Total, int OnTime)> CountApprovedOnTimeAsync(DateTime since);
    /// <summary>The same jobs one by one: when each was approved, and whether that was before its deadline.</summary>
    Task<List<ApprovedJob>> ListApprovedAsync(DateTime since);
    /// <summary>The same two rules counted per city. Only a page that may see every city gets more than one row.</summary>
    Task<List<CityWork>> ListCityWorkAsync(DateTime since);
    /// <summary>Average hours from "received" to "closed" for reports closed since a date, or null if none.</summary>
    Task<double?> AverageFixHoursAsync(DateTime since);
    /// <summary>Reports closed since a date; with a supervisor, only the ones their crews fixed.</summary>
    Task<int> CountClosedSinceAsync(DateTime since, int? supervisorId = null);
    Task<List<AreaCount>> CountReportsByAreaAsync(DateTime since);
    Task<List<CategoryCount>> CountReportsByCategoryAsync(DateTime since);
    /// <summary>Money recorded per month of a year (12 entries, January first).</summary>
    Task<decimal[]> ListMonthlyCostsAsync(int year);
    /// <summary>The repairs with a recorded cost in a year, the dearest first.</summary>
    Task<List<RepairCostItem>> ListRepairCostsAsync(int year, int take);
    /// <summary>Every cost of one city in a year, for the Excel file, with the corrected and cancelled ones too (<see cref="CostLine.Counts"/>).</summary>
    Task<List<CostLine>> ListCostsAsync(int cityId, int year);
    /// <summary>Reports closed in a year, per department of the crew that fixed them.</summary>
    Task<Dictionary<int, int>> CountFixedByDepartmentAsync(int year);
}

public sealed class FigureRepository(ApplicationDbContext db) : IFigureRepository
{
    public Task<DepartmentMoneyItem?> GetDepartmentMoneyAsync(int departmentId, int year) =>
        MoneyQuery(year, departmentId).FirstOrDefaultAsync();

    public Task<List<DepartmentMoneyItem>> ListDepartmentMoneyAsync(int year) =>
        MoneyQuery(year, null).ToListAsync();

    // Filters first and builds the record last: EF cannot filter or sort on a property of a record it has not built yet.
    private IQueryable<DepartmentMoneyItem> MoneyQuery(int year, int? departmentId) =>
        (from m in db.DepartmentMoney
         join d in db.Departments on m.DepartmentId equals d.Id // Departments carries the city filter
         where m.Year == year && (departmentId == null || d.Id == departmentId)
         orderby d.Name
         select new { d.Id, d.Name, m.Year, m.Budget, m.Spent })
        .Select(x => new DepartmentMoneyItem(x.Id, x.Name, x.Year, x.Budget, x.Spent));

    public Task<List<OverdueItem>> ListOverdueAsync(DateTime now) =>
        (from w in db.WorkOrders
         join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
         where Statuses.OpenWorkOrderStatuses.Contains(w.Status) && due.DueAt < now
         orderby due.DueAt
         select new OverdueItem(w.Id, w.Code, w.ReportId, w.TeamId, due.DueAt, due.ReworkCount)).ToListAsync();

    // The database view knows only the crews that are out; a crew with an emergency ahead is not free either.
    public Task<List<TeamStatusItem>> ListTeamStatusAsync()
    {
        var emergencies = db.WorkOrders.Where(CrewRules.IsEmergencyAhead);
        return (from t in db.Teams.Open()
                join s in db.TeamStatus on t.Id equals s.TeamId
                orderby t.Name
                select new TeamStatusItem(t.Id, t.Name, emergencies.Any(w => w.TeamId == t.Id) ? "busy" : s.Status)).ToListAsync();
    }

    public async Task<(int Total, int OnTime)> CountApprovedOnTimeAsync(DateTime since)
    {
        var approved = await ListApprovedAsync(since);
        return (approved.Count, approved.Count(a => a.OnTime));
    }

    public async Task<List<ApprovedJob>> ListApprovedAsync(DateTime since)
    {
        var approved = await (from w in db.WorkOrders
                              join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
                              join c in db.WorkChecks on w.Id equals c.WorkOrderId
                              where w.Status == Statuses.WorkOrderStatus.Approved
                                    && c.Decision == Statuses.WorkCheckDecision.Approved && c.CheckedAt >= since
                              select new { c.CheckedAt, due.DueAt }).ToListAsync();
        return approved.Select(a => new ApprovedJob(a.CheckedAt, a.CheckedAt <= a.DueAt)).ToList();
    }

    public async Task<List<CityWork>> ListCityWorkAsync(DateTime since)
    {
        var open = await db.Reports.Where(r => Statuses.OpenReportStages.Contains(r.Stage))
            .GroupBy(r => r.MunicipalityId).Select(g => new { City = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.City, g => g.Count);
        var approved = (await (from w in db.WorkOrders
                               join r in db.Reports on w.ReportId equals r.Id
                               join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
                               join c in db.WorkChecks on w.Id equals c.WorkOrderId
                               where w.Status == Statuses.WorkOrderStatus.Approved
                                     && c.Decision == Statuses.WorkCheckDecision.Approved && c.CheckedAt >= since
                               select new { r.MunicipalityId, c.CheckedAt, due.DueAt }).ToListAsync()).ToLookup(a => a.MunicipalityId);
        return open.Keys.Union(approved.Select(g => g.Key)).Order()
            .Select(city => new CityWork(city, open.GetValueOrDefault(city), approved[city].Count(), approved[city].Count(a => a.CheckedAt <= a.DueAt))).ToList();
    }

    public async Task<double?> AverageFixHoursAsync(DateTime since)
    {
        var minutes = await (from r in db.Reports
                             join c in db.ReportClosed on r.Id equals c.ReportId
                             where r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= since
                                 && c.ClosedAt >= r.CreatedAt // a repair cannot take less than no time (bad data is never counted)
                             select EF.Functions.DateDiffMinute(r.CreatedAt, c.ClosedAt)).ToListAsync();
        return minutes.Count == 0 ? null : minutes.Average() / 60.0;
    }

    public Task<int> CountClosedSinceAsync(DateTime since, int? supervisorId = null) =>
        (from r in db.Reports.OfSupervisor(db, supervisorId)
         join c in db.ReportClosed on r.Id equals c.ReportId
         where r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= since
         select r.Id).CountAsync();

    public async Task<List<AreaCount>> CountReportsByAreaAsync(DateTime since)
    {
        // Two simple queries (counts, then the areas) are easier to read than one grouped left join.
        var counts = await db.Reports.Where(r => r.CreatedAt >= since && !MapRules.NotCounted.Contains(r.Stage))
            .GroupBy(r => r.AreaId).Select(g => new { AreaId = g.Key, Reports = g.Count() }).ToListAsync();
        var areas = await db.Areas.ToDictionaryAsync(a => a.Id);
        return counts.OrderByDescending(c => c.Reports)
            .Select(c => areas.TryGetValue(c.AreaId ?? 0, out var a)
                ? new AreaCount(c.AreaId, a.Name, a.CenterLat, a.CenterLng, c.Reports)
                : new AreaCount(c.AreaId, null, null, null, c.Reports)).ToList();
    }

    public Task<List<CategoryCount>> CountReportsByCategoryAsync(DateTime since) =>
        (from r in db.Reports
         where r.CreatedAt >= since && !MapRules.NotCounted.Contains(r.Stage)
         group r by new { r.CategoryId, r.Category.Name } into g
         orderby g.Count() descending
         select new CategoryCount(g.Key.CategoryId, g.Key.Name, g.Count())).ToListAsync();

    public async Task<decimal[]> ListMonthlyCostsAsync(int year)
    {
        var rows = await (from c in db.WorkCosts.Where(CostRules.Counts)
                          join w in db.WorkOrders on c.WorkOrderId equals w.Id // work orders carry the city filter
                          where c.RecordedAt.Year == year
                          select new { c.RecordedAt.Month, c.Amount }).ToListAsync();
        var months = new decimal[12];
        foreach (var row in rows) months[row.Month - 1] += row.Amount;
        return months;
    }

    public async Task<List<RepairCostItem>> ListRepairCostsAsync(int year, int take)
    {
        var costs = await (from c in db.WorkCosts.Where(CostRules.Counts)
                           join w in db.WorkOrders on c.WorkOrderId equals w.Id
                           join t in db.Teams on w.TeamId equals t.Id
                           where c.RecordedAt.Year == year
                           select new { w.Id, w.ReportId, t.DepartmentId, c.Amount }).ToListAsync();
        var top = costs.GroupBy(c => c.Id).Select(g => new { OrderId = g.Key, g.First().ReportId, g.First().DepartmentId, Cost = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Cost).Take(take).ToList();
        var reportIds = top.Select(x => x.ReportId).ToList();
        var reports = await (from r in db.Reports
                             where reportIds.Contains(r.Id)
                             join a in db.Areas on r.AreaId equals a.Id into areas
                             from a in areas.DefaultIfEmpty()
                             join c in db.ReportClosed on r.Id equals c.ReportId into closed
                             from c in closed.DefaultIfEmpty()
                             select new { r.Id, r.Reference, r.Title, r.CreatedAt, Area = a.Name, ClosedAt = (DateTime?)c.ClosedAt })
                            .ToDictionaryAsync(x => x.Id);
        return top.Where(x => reports.ContainsKey(x.ReportId)).Select(x =>
        {
            var r = reports[x.ReportId];
            var days = r.ClosedAt is null ? 0 : Math.Max(0, (int)Math.Round((r.ClosedAt.Value - r.CreatedAt).TotalDays));
            return new RepairCostItem(x.OrderId, r.Reference, r.Title, x.DepartmentId, r.Area, x.Cost, r.ClosedAt, days);
        }).ToList();
    }

    // Names the city itself, on top of the filter on the tables.
    public Task<List<CostLine>> ListCostsAsync(int cityId, int year) =>
        (from c in db.WorkCosts
         join w in db.WorkOrders on c.WorkOrderId equals w.Id
         join t in db.Teams on w.TeamId equals t.Id
         join d in db.Departments on t.DepartmentId equals d.Id
         join r in db.Reports on w.ReportId equals r.Id
         where c.RecordedAt.Year == year && d.MunicipalityId == cityId && r.MunicipalityId == cityId
         join a in db.Areas on r.AreaId equals a.Id into areas
         from a in areas.DefaultIfEmpty()
         join u in db.Users on c.RecordedById equals u.Id into people
         from u in people.DefaultIfEmpty()
         join x in db.Users on c.VoidedById equals (int?)x.Id into correctors
         from x in correctors.DefaultIfEmpty()
         join e in db.ReportClosed on r.Id equals e.ReportId into closed
         from e in closed.DefaultIfEmpty()
         select new CostLine(c.Id, w.Id, w.Code, r.Reference, r.Title, a.Name, d.Id, d.Name, c.Kind, c.Amount, c.Note, u.FullName, c.RecordedAt, r.CreatedAt, (DateTime?)e.ClosedAt,
             c.VoidedAt, x.FullName, c.VoidReason, c.ReplacedById != null)).ToListAsync();

    public async Task<Dictionary<int, int>> CountFixedByDepartmentAsync(int year)
    {
        var rows = await (from c in db.ReportClosed
                          where c.ClosedAt.Year == year
                          join r in db.Reports on c.ReportId equals r.Id
                          join w in db.WorkOrders on r.Id equals w.ReportId
                          join t in db.Teams on w.TeamId equals t.Id
                          where r.Stage == Statuses.ReportStage.Closed && w.Status == Statuses.WorkOrderStatus.Approved
                          select new { t.DepartmentId, r.Id }).Distinct().ToListAsync();
        return rows.GroupBy(x => x.DepartmentId).ToDictionary(g => g.Key, g => g.Count());
    }
}
