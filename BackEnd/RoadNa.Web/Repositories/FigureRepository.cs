using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>The money of one department in one year. <paramref name="Budget"/> is null while nobody set one, which is not the same as a budget of 0.</summary>
public sealed record DepartmentMoneyItem(int DepartmentId, string Name, int Year, decimal? Budget, decimal Spent)
{
    /// <summary>What is left of the budget; null without one.</summary>
    public decimal? Remaining => Budget - Spent;
}
public sealed record OverdueItem(int WorkOrderId, string Code, int ReportId, int TeamId, DateTime DueAt, int ReworkCount);
public sealed record TeamStatusItem(int TeamId, string Name, string Status);
public sealed record AreaCount(int? AreaId, string? AreaName, decimal? Lat, decimal? Lng, int Reports);
/// <summary>What one repair (work order) cost in total, with the names the Finance page shows.</summary>
public sealed record RepairCostItem(int WorkOrderId, string Reference, string Title, int DepartmentId, string Department, string? Area, decimal Cost, DateTime? ClosedAt, int Days);
/// <summary>A report that has a cost, and the department of the crew that cost belongs to.</summary>
public sealed record CostedReport(int DepartmentId, int ReportId);
/// <summary>One cost as it was written down, with the job it belongs to. <paramref name="WrittenBy"/> is null for a person who left the city.</summary>
public sealed record CostLine(int Id, int WorkOrderId, string Job, string Reference, string Report, string? Area, int DepartmentId, string Department, string Kind, decimal Amount,
    string? Note, string? WrittenBy, DateTime WrittenAt, DateTime ReportedAt, DateTime? ClosedAt,
    DateTime? VoidedAt = null, string? VoidedBy = null, string? VoidReason = null, bool Replaced = false)
{
    /// <summary>False for a line that was corrected or cancelled: it is shown, and it is in no sum.</summary>
    public bool Counts => VoidedAt is null;
}
public sealed record CategoryCount(int CategoryId, string Name, int Reports);
/// <summary>A job the supervisor approved. <paramref name="FirstTime"/>: it was never sent back to the crew. <paramref name="Priority"/> is the one its report has now.</summary>
public sealed record ApprovedJob(DateTime At, bool OnTime, int OrderId, int TeamId, bool FirstTime, string Priority);
/// <summary>One finished job with its words, for "How the day ended".</summary>
public sealed record FinishedJob(int OrderId, string Title, string Category, string Crew, DateTime At, DateTime DueAt)
{
    /// <summary>The rule of <see cref="ApprovedJob.OnTime"/>.</summary>
    public bool OnTime => At <= DueAt;
}
/// <summary>A step of a job and when the crew pressed it.</summary>
public sealed record SavedStep(int OrderId, string Step, DateTime At);
/// <summary>The stars of one report. <paramref name="TeamId"/> is the crew on its last job.</summary>
public sealed record CrewRating(int? TeamId, int Stars);
/// <summary>What a resident wrote with their stars. <paramref name="Name"/> is null when they do not want it shown, or live in another city.</summary>
public sealed record ResidentWords(string Comment, int Stars, string? Name, string? Crew);
/// <summary>One city's open reports, and its jobs approved since a date: how many, and how many before their deadline.</summary>
public sealed record CityWork(int MunicipalityId, int Open, int Approved, int OnTime);

/// <summary>
/// The worked-out figures. They read the SQL views, always joined to a table that has the city filter
/// (department, work order, team, report), so a person only ever gets their own city's numbers.
/// </summary>
public interface IFigureRepository
{
    // A year here is a year in Jordan: it starts at midnight there, three hours before the UTC year.
    Task<DepartmentMoneyItem?> GetDepartmentMoneyAsync(int departmentId, int year);
    /// <summary>Every department of the city, also the ones without a budget or without costs.</summary>
    Task<List<DepartmentMoneyItem>> ListDepartmentMoneyAsync(int year);
    /// <summary>The years in which the city has a budget or a cost.</summary>
    Task<List<int>> ListMoneyYearsAsync();
    /// <summary>Open jobs whose deadline (with extensions) has passed, most late first.</summary>
    Task<List<OverdueItem>> ListOverdueAsync(DateTime now);
    Task<List<TeamStatusItem>> ListTeamStatusAsync();
    /// <summary>Jobs approved since a date: how many, and how many were approved before their deadline.</summary>
    Task<(int Total, int OnTime)> CountApprovedOnTimeAsync(DateTime since);
    /// <summary>The same jobs one by one: when each was approved, and whether that was before its deadline.</summary>
    Task<List<ApprovedJob>> ListApprovedAsync(DateTime since);
    /// <summary>The same jobs approved from one moment until another, the first one first; with a supervisor, only those of their crews.</summary>
    Task<List<FinishedJob>> ListFinishedAsync(DateTime from, DateTime until, int? supervisorId);
    /// <summary>How many repairs came back in that time: sent back by the supervisor or reopened by the resident. Each counts once.</summary>
    Task<int> CountCameBackAsync(DateTime from, DateTime until, int? supervisorId);
    /// <summary>The newest words a resident wrote with a rating in that time, or null.</summary>
    Task<ResidentWords?> FindWordsAsync(DateTime from, DateTime until, int? supervisorId);
    /// <summary>The steps of these jobs, in the order they happened.</summary>
    Task<List<SavedStep>> ListStepsAsync(IReadOnlyCollection<int> orderIds);
    /// <summary>The ratings given since a date, the ones the dashboard counts, each with its crew.</summary>
    Task<List<CrewRating>> ListCrewRatingsAsync(DateTime since);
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
    /// <summary>The reports with a cost written down in a year, each once for every department that paid for it. Counted from the same costs as <see cref="DepartmentMoneyItem.Spent"/>.</summary>
    Task<List<CostedReport>> ListCostedReportsAsync(int year);
}

public sealed class FigureRepository(ApplicationDbContext db) : IFigureRepository
{
    public async Task<DepartmentMoneyItem?> GetDepartmentMoneyAsync(int departmentId, int year) =>
        (await ListMoneyAsync(year, departmentId)).FirstOrDefault();

    public Task<List<DepartmentMoneyItem>> ListDepartmentMoneyAsync(int year) => ListMoneyAsync(year, null);

    // Starts from the departments, not from the budgets: the view has no row for a department without a budget, and its costs would be lost.
    private async Task<List<DepartmentMoneyItem>> ListMoneyAsync(int year, int? departmentId)
    {
        var departments = await (from d in db.Departments // Departments carries the city filter
                                 where departmentId == null || d.Id == departmentId
                                 orderby d.Name
                                 select new { d.Id, d.Name, Budget = db.DepartmentMoney.Where(m => m.DepartmentId == d.Id && m.Year == year).Select(m => (decimal?)m.Budget).FirstOrDefault() }).ToListAsync();
        var ids = departments.Select(d => d.Id).ToList();
        var (start, end) = YearOf(year);
        // The filter on the city stands on the departments above, the same way the view was read. It is off here only because a cost stays
        // with the department of its crew, also when the report itself went to another city.
        var spent = await (from c in db.WorkCosts.Where(CostRules.Counts)
                           join w in db.WorkOrders on c.WorkOrderId equals w.Id
                           join t in db.Teams on w.TeamId equals t.Id
                           where ids.Contains(t.DepartmentId) && c.RecordedAt >= start && c.RecordedAt < end
                           group c.Amount by t.DepartmentId into g
                           select new { g.Key, Sum = g.Sum() }).IgnoreQueryFilters().ToDictionaryAsync(g => g.Key, g => g.Sum);
        return departments.Select(d => new DepartmentMoneyItem(d.Id, d.Name, year, d.Budget, spent.GetValueOrDefault(d.Id))).ToList();
    }

    public async Task<List<int>> ListMoneyYearsAsync()
    {
        var budgets = await db.Budgets.Where(b => db.Departments.Any(d => d.Id == b.DepartmentId)).Select(b => (int)b.Year).Distinct().ToListAsync();
        var costs = await (from c in db.WorkCosts.Where(CostRules.Counts)
                           join w in db.WorkOrders on c.WorkOrderId equals w.Id
                           join t in db.Teams on w.TeamId equals t.Id
                           select c.RecordedAt.AddHours(3).Year).Distinct().ToListAsync();
        return budgets.Union(costs).Order().ToList();
    }

    private static (DateTime Start, DateTime End) YearOf(int year) => (AmmanTime.YearStart(year), AmmanTime.YearStart(year + 1));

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
        var approved = await Approved(since).Select(a => new { a.At, a.DueAt, a.Order.Id, a.Order.TeamId, a.SentBack, a.Order.Report.Priority }).ToListAsync();
        return approved.Select(a => new ApprovedJob(a.At, a.At <= a.DueAt, a.Id, a.TeamId, a.SentBack == 0, a.Priority)).ToList();
    }

    private sealed class ApprovedLine
    {
        public required WorkOrder Order { get; init; }
        public DateTime At { get; init; }
        public DateTime DueAt { get; init; }
        public int SentBack { get; init; }
    }

    // A finished job is one the supervisor approved, at that moment. Its deadline is the one with every extension.
    private IQueryable<ApprovedLine> Approved(DateTime since) =>
        from w in db.WorkOrders
        join due in db.WorkOrderDue on w.Id equals due.WorkOrderId
        join c in db.WorkChecks on w.Id equals c.WorkOrderId
        where w.Status == Statuses.WorkOrderStatus.Approved
              && c.Decision == Statuses.WorkCheckDecision.Approved && c.CheckedAt >= since
        select new ApprovedLine { Order = w, At = c.CheckedAt, DueAt = due.DueAt, SentBack = due.ReworkCount };

    public async Task<List<FinishedJob>> ListFinishedAsync(DateTime from, DateTime until, int? supervisorId)
    {
        var jobs = await (from a in Approved(@from)
                          join r in db.Reports on a.Order.ReportId equals r.Id
                          join t in db.Teams on a.Order.TeamId equals t.Id
                          where a.At < until && (supervisorId == null || t.SupervisorId == supervisorId)
                          orderby a.At, a.Order.Id
                          select new { a.Order.Id, r.Title, Category = r.Category.Name, Crew = t.Name, a.At, a.DueAt }).ToListAsync();
        return jobs.Select(j => new FinishedJob(j.Id, j.Title, j.Category, j.Crew, j.At, j.DueAt)).ToList();
    }

    public async Task<int> CountCameBackAsync(DateTime from, DateTime until, int? supervisorId)
    {
        var mine = db.WorkOrders.Where(w => supervisorId == null || w.Team.SupervisorId == supervisorId);
        var sentBack = from c in db.WorkChecks
                       join w in mine on c.WorkOrderId equals w.Id
                       where c.Decision == Statuses.WorkCheckDecision.SentBack && c.CheckedAt >= @from && c.CheckedAt < until
                       select w.ReportId;
        var reopened = from q in db.ReopenRequests
                       join r in db.Reports.OfSupervisor(db, supervisorId) on q.ReportId equals r.Id
                       where q.CreatedAt >= @from && q.CreatedAt < until
                       select r.Id;
        return await sentBack.Union(reopened).CountAsync();
    }

    public async Task<ResidentWords?> FindWordsAsync(DateTime from, DateTime until, int? supervisorId)
    {
        var rows = await (from x in db.Ratings
                          join r in db.Reports.OfSupervisor(db, supervisorId) on x.ReportId equals r.Id
                          where x.CreatedAt >= @from && x.CreatedAt < until && x.Comment != null && x.Comment != ""
                          join u in db.AppUsers on r.ReporterId equals u.Id into people   // the city filter hides the name of a visitor
                          from u in people.DefaultIfEmpty()
                          join s in db.UserSettings on r.ReporterId equals s.UserId into settings
                          from s in settings.DefaultIfEmpty()
                          orderby x.CreatedAt descending
                          select new
                          {
                              x.Comment, x.Stars, Name = s == null || s.ShowFirstName ? (string?)u.FullName : null,
                              Crew = db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => w.Team.Name).FirstOrDefault(),
                          }).ToListAsync();
        return rows.Where(x => !string.IsNullOrWhiteSpace(x.Comment))
            .Select(x => new ResidentWords(x.Comment!.Trim(), x.Stars, x.Name is null ? null : CrewText.FirstName(x.Name), x.Crew)).FirstOrDefault();
    }

    public async Task<List<SavedStep>> ListStepsAsync(IReadOnlyCollection<int> orderIds) =>
        (await (from e in db.WorkOrderEvents
                join w in db.WorkOrders on e.WorkOrderId equals w.Id   // work orders carry the city filter
                where orderIds.Contains(w.Id)
                orderby e.CreatedAt, e.Id
                select new { w.Id, e.Step, e.CreatedAt }).ToListAsync())
        .Select(e => new SavedStep(e.Id, e.Step, e.CreatedAt)).ToList();

    public async Task<List<CrewRating>> ListCrewRatingsAsync(DateTime since) =>
        (await (from x in db.Ratings
                join r in db.Reports on x.ReportId equals r.Id
                where x.CreatedAt >= since
                select new
                {
                    Stars = (int)x.Stars,
                    TeamId = db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => (int?)w.TeamId).FirstOrDefault(),
                }).ToListAsync())
        .Select(x => new CrewRating(x.TeamId, x.Stars)).ToList();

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
        var (start, end) = YearOf(year);
        var rows = await (from c in db.WorkCosts.Where(CostRules.Counts)
                          join w in db.WorkOrders on c.WorkOrderId equals w.Id // work orders carry the city filter
                          where c.RecordedAt >= start && c.RecordedAt < end
                          select new { c.RecordedAt, c.Amount }).ToListAsync();
        var months = new decimal[12];
        foreach (var row in rows) months[AmmanTime.ToLocal(row.RecordedAt).Month - 1] += row.Amount;
        return months;
    }

    public async Task<List<RepairCostItem>> ListRepairCostsAsync(int year, int take)
    {
        var (start, end) = YearOf(year);
        var costs = await (from c in db.WorkCosts.Where(CostRules.Counts)
                           join w in db.WorkOrders on c.WorkOrderId equals w.Id
                           join t in db.Teams on w.TeamId equals t.Id
                           join d in db.Departments on t.DepartmentId equals d.Id
                           where c.RecordedAt >= start && c.RecordedAt < end
                           select new { w.Id, w.ReportId, t.DepartmentId, Department = d.Name, c.Amount }).ToListAsync();
        var top = costs.GroupBy(c => c.Id).Select(g => new { OrderId = g.Key, g.First().ReportId, g.First().DepartmentId, g.First().Department, Cost = g.Sum(x => x.Amount) })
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
            return new RepairCostItem(x.OrderId, r.Reference, r.Title, x.DepartmentId, x.Department, r.Area, x.Cost, r.ClosedAt, days);
        }).ToList();
    }

    // Names the city itself, on top of the filter on the tables.
    public Task<List<CostLine>> ListCostsAsync(int cityId, int year)
    {
        var (start, end) = YearOf(year);
        return (from c in db.WorkCosts
         join w in db.WorkOrders on c.WorkOrderId equals w.Id
         join t in db.Teams on w.TeamId equals t.Id
         join d in db.Departments on t.DepartmentId equals d.Id
         join r in db.Reports on w.ReportId equals r.Id
         where c.RecordedAt >= start && c.RecordedAt < end && d.MunicipalityId == cityId && r.MunicipalityId == cityId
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
    }

    public async Task<List<CostedReport>> ListCostedReportsAsync(int year)
    {
        var ids = await db.Departments.Select(d => d.Id).ToListAsync();   // Departments carries the city filter, as in ListMoneyAsync
        var (start, end) = YearOf(year);
        // The same costs as the money spent, so the two can be divided: the date of the cost counts, not the day the report was closed.
        return (await (from c in db.WorkCosts.Where(CostRules.Counts)
                       join w in db.WorkOrders on c.WorkOrderId equals w.Id
                       join t in db.Teams on w.TeamId equals t.Id
                       where ids.Contains(t.DepartmentId) && c.RecordedAt >= start && c.RecordedAt < end
                       select new { t.DepartmentId, w.ReportId }).Distinct().IgnoreQueryFilters().ToListAsync())
            .Select(x => new CostedReport(x.DepartmentId, x.ReportId)).ToList();
    }
}
