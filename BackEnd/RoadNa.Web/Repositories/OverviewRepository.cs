using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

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
public sealed record DepartmentLoad(int DepartmentId, string Name, int Teams, int Busy, int OpenJobs);

/// <summary>One report as a point on the heatmap.</summary>
public sealed record ReportPoint(int Id, string Reference, string Title, decimal Lat, decimal Lng, int CategoryId, int? AreaId, DateTime CreatedAt);

public sealed record RatingSummary(double? Average, int Count);

/// <summary>
/// A finished report for the archive (closed, rejected, merged or withdrawn). <see cref="BeforeUrl"/> is the crew's before photo or else the resident's own,
/// <see cref="AfterUrl"/> the newest after photo; a report without photos is shown by its place.
/// </summary>
public sealed record ArchiveRow(
    int ReportId, string Reference, string Title, string Category, string? Area, string Stage, string Priority,
    string? Department, DateTime CreatedAt, DateTime? ClosedAt, int? Stars,
    string? Team, string? BeforeUrl, string? AfterUrl, decimal Lat, decimal Lng)
{
    /// <summary>How it ended: "fixed", "merged", "withdrawn" or "rejected".</summary>
    public string Outcome => Stage switch
    {
        Statuses.ReportStage.Closed => "fixed",
        Statuses.ReportStage.Merged => "merged",
        Statuses.ReportStage.Withdrawn => "withdrawn",
        _ => "rejected",
    };
}

/// <summary>The open work orders by how close their deadline is. <see cref="All"/> includes the other two.</summary>
public sealed record OrderCounts(int All, int Close, int Late)
{
    public int OnTrack => All - Close - Late;
}

/// <summary>An accepted report that waits for a crew. It has no time to be fixed yet, only the time the city promises to answer in.
/// <paramref name="AskBody"/> and <paramref name="AskedAt"/>: the newest question to the reviewers (see CrewAsk).</summary>
public sealed record WaitingRow(
    int ReportId, string Reference, string Title, string Priority, string Category, string? Area, DateTime CreatedAt, DateTime AnswerBy,
    string? AskBody, DateTime? AskedAt);

/// <summary>How many reports wait for a crew, and how many of them past the time to answer.</summary>
public sealed record WaitingCounts(int All, int TooLong);

/// <summary>
/// A card of the Work board. <paramref name="Limit"/> is the deadline of its job, or for a report without a crew the time to answer; null when it has none.
/// <paramref name="SentAt"/>: when the crew sent it for a check. <paramref name="Photos"/> are the resident's and the crew's together.
/// </summary>
public sealed record BoardRow(
    int ReportId, string Reference, string Title, string Priority, string Category, string? Area, decimal Lat, decimal Lng, DateTime CreatedAt,
    DateTime? Limit, DateTime? ClosedAt, int? OrderId, string? Team, DateTime? SentAt, string? PhotoUrl, int Photos, int Notes);

/// <summary>The archive's search and filters. Empty values filter nothing. <paramref name="SupervisorId"/>: only what this supervisor's crews did.</summary>
public sealed record ArchiveFilter(string? Words = null, string? Outcome = null, string? Department = null, DateTime? Since = null, int? CityId = null, int? SupervisorId = null,
    DateOnly? SentIn = null);

/// <summary>An open report that a shorter period of the heat map does not count.</summary>
public sealed record OlderReport(int CategoryId, int? AreaId, DateTime CreatedAt);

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
    /// <summary>One page of the open work orders, soonest deadline first. <paramref name="level"/> is null, "risk", "breach" or "fixing" (not sent for a check yet).</summary>
    Task<Paged<OrderRow>> PageOpenOrdersAsync(string? words, string? level, DateTime now, int page, int size, int? supervisorId = null);
    /// <summary>
    /// The first cards of every column of the Work board (<see cref="WorkColumn"/>): late or waiting too long first, then critical, then the oldest report.
    /// What was done today comes newest first. With a supervisor, the columns that have a crew hold only that supervisor's crews.
    /// </summary>
    Task<Dictionary<string, List<BoardRow>>> ListBoardAsync(int? supervisorId, DateTime now, int take);
    /// <summary>How many open work orders there are: all of them, the ones close to their deadline and the late ones.</summary>
    Task<OrderCounts> CountOpenOrdersAsync(string? words, DateTime now);
    /// <summary>One page of the reports that wait for a crew, the longest waiting first, optionally only those that match the words.</summary>
    Task<Paged<WaitingRow>> PageWaitingAsync(string? words, int page, int size);
    Task<WaitingCounts> CountWaitingAsync(DateTime now);
    /// <summary>One entry per day from <paramref name="since"/> to <paramref name="until"/>, empty days included.</summary>
    Task<List<DayCount>> CountPerDayAsync(DateTime since, DateTime until);
    /// <summary>The reports sent from one moment until another, by the stage they have now.</summary>
    Task<Dictionary<string, int>> CountSentByStageAsync(DateTime from, DateTime until);
    Task<int> CountOpenReportsAsync();
    Task<int> CountReceivedSinceAsync(DateTime since);
    Task<List<DepartmentLoad>> ListDepartmentLoadAsync();
    Task<RatingSummary> GetRatingSummaryAsync(DateTime since);
    /// <summary>One page of finished reports, newest closing first. The filters look in all of them.</summary>
    Task<Paged<ArchiveRow>> PageArchiveAsync(ArchiveFilter filter, int page, int size);
    /// <summary>The departments that did work on a finished report, for the archive's filter.</summary>
    Task<List<string>> ListArchiveDepartmentsAsync();
    /// <summary>Every problem reported since a day, fixed ones too: not the rejected, repeated or withdrawn ones.</summary>
    Task<List<ReportPoint>> ListReportPointsAsync(DateTime since);
    /// <summary>The open reports sent before a day: the heat map's shorter periods do not reach them.</summary>
    Task<List<OlderReport>> ListOpenBeforeAsync(DateTime before);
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
        (await OrderQuery().OrderBy(o => o.DueAt).ThenBy(o => o.WorkOrderId).ToListAsync()).Select(ToOrderRow).ToList();

    public async Task<Paged<OrderRow>> PageOpenOrdersAsync(string? words, string? level, DateTime now, int page, int size, int? supervisorId = null)
    {
        var orders = OrderQuery(words);
        if (supervisorId is int id) orders = orders.Where(o => o.SupervisorId == id);
        orders = level switch { "breach" => Late(orders, now), "risk" => Close(orders, now), "fixing" => orders.Where(o => o.Status != Statuses.WorkOrderStatus.Checking), _ => orders };
        var found = await orders.OrderBy(o => o.DueAt).ThenBy(o => o.WorkOrderId).ToPagedAsync(page, size);
        return found.With(found.Items.Select(ToOrderRow).ToList());
    }

    public async Task<OrderCounts> CountOpenOrdersAsync(string? words, DateTime now) =>
        new(await OrderQuery(words).CountAsync(), await Close(OrderQuery(words), now).CountAsync(), await Late(OrderQuery(words), now).CountAsync());

    private IQueryable<OrderLine> OrderQuery(string? words) => words is null ? OrderQuery()
        : OrderQuery().WhereFound(words, o => o.Code.Contains(words) || o.Reference.Contains(words),
            part => o => NameSearch.Folded(o.Title).Contains(part) || NameSearch.Folded(o.Team).Contains(part)
                || NameSearch.Folded(o.Department).Contains(part) || NameSearch.Folded(o.Area).Contains(part));

    // The same two rules as SlaLine.From: late once the deadline passed, close while less than a fifth of the time is left.
    private static IQueryable<OrderLine> Late(IQueryable<OrderLine> orders, DateTime now) => orders.Where(o => o.DueAt < now);

    private static IQueryable<OrderLine> Close(IQueryable<OrderLine> orders, DateTime now) =>
        orders.Where(o => o.DueAt >= now && EF.Functions.DateDiffSecond(now, o.DueAt) * 5 < EF.Functions.DateDiffSecond(o.CreatedAt, o.DueAt));

    private static OrderRow ToOrderRow(OrderLine o) => new(o.WorkOrderId, o.Code, o.ReportId, o.Reference, o.Title, o.Priority, o.Status,
        o.Department, o.Team, o.Area, o.Owner, o.CreatedAt, o.DueAt, o.ReworkCount, o.Category, o.SupervisorId, o.Escalated);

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

    public async Task<Paged<WaitingRow>> PageWaitingAsync(string? words, int page, int size)
    {
        var waiting = WaitingQuery();
        if (words is not null)
            waiting = waiting.WhereFound(words, r => r.Reference.Contains(words),
                part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Area).Contains(part));
        var found = await waiting.OrderBy(r => r.CreatedAt).ThenBy(r => r.ReportId).ToPagedAsync(page, size);

        var ids = found.Items.Select(r => r.ReportId).ToList();
        var asks = (await db.Notifications.Where(n => n.Kind == NotificationKinds.CrewAsked && n.ReportId != null && ids.Contains(n.ReportId.Value))
            .Select(n => new { n.Id, n.ReportId, n.Body, n.CreatedAt }).ToListAsync()).GroupBy(n => n.ReportId!.Value).ToDictionary(g => g.Key, g => g.MaxBy(n => n.Id)!);
        return found.With(found.Items.Select(r =>
        {
            var ask = asks.GetValueOrDefault(r.ReportId);
            return new WaitingRow(r.ReportId, r.Reference, r.Title, r.Priority, r.Category, r.Area, r.CreatedAt, r.AnswerBy, ask?.Body, ask?.CreatedAt);
        }).ToList());
    }

    public async Task<WaitingCounts> CountWaitingAsync(DateTime now) =>
        new(await WaitingQuery().CountAsync(), await WaitingQuery().CountAsync(r => r.AnswerBy < now));

    // The same rule as "waiting too long" on the maps (LiveMapService): the time to answer counts from when the report was sent.
    // The Work board asks for the reports in review with it too: the same promise counts for them.
    private IQueryable<WaitingLine> WaitingQuery(string stage = Statuses.ReportStage.Waiting) =>
        from r in db.Reports
        where r.Stage == stage
        select new WaitingLine
        {
            ReportId = r.Id, Reference = r.Reference, Title = r.Title, Priority = r.Priority, Category = r.Category.Name,
            Area = db.Areas.Where(a => a.Id == r.AreaId).Select(a => a.Name).FirstOrDefault(), CreatedAt = r.CreatedAt,
            AnswerBy = r.CreatedAt.AddHours(db.SlaTargets.Where(t => t.MunicipalityId == r.MunicipalityId && t.Priority == r.Priority)
                .Select(t => (int?)t.RespondHours).FirstOrDefault() ?? SlaService.DefaultRespondHours),
        };

    private sealed class WaitingLine
    {
        public int ReportId { get; init; }
        public string Reference { get; init; } = "";
        public string Title { get; init; } = "";
        public string Priority { get; init; } = "";
        public string Category { get; init; } = "";
        public string? Area { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime AnswerBy { get; init; }
    }

    public async Task<Dictionary<string, List<BoardRow>>> ListBoardAsync(int? supervisorId, DateTime now, int take)
    {
        var today = AmmanTime.DayStart(now);
        var found = new Dictionary<string, List<BoardTop>>
        {
            [WorkColumn.Review] = await NoCrewAsync(Statuses.ReportStage.Review),
            [WorkColumn.Waiting] = await NoCrewAsync(Statuses.ReportStage.Waiting),
            [WorkColumn.Fixing] = await WithCrewAsync([Statuses.ReportStage.Assigned, Statuses.ReportStage.InProgress]),
            [WorkColumn.Check] = await WithCrewAsync([Statuses.ReportStage.Checking]),
            // The same rule as the dashboard's "closed" (FigureRepository.CountClosedSinceAsync)
            [WorkColumn.Done] = await (from r in db.Reports.OfSupervisor(db, supervisorId)
                                       join c in db.ReportClosed on r.Id equals c.ReportId
                                       where r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= today
                                       orderby c.ClosedAt descending, r.Id descending
                                       select new BoardTop(r.Id, null, c.ClosedAt)).Take(take).ToListAsync(),
        };
        var rows = await ToBoardRowsAsync(found.Values.SelectMany(v => v).ToList());
        return found.ToDictionary(f => f.Key, f => f.Value.Select(t => rows[t.ReportId]).ToList());

        Task<List<BoardTop>> NoCrewAsync(string stage) =>
            WaitingQuery(stage).OrderByDescending(r => r.AnswerBy < now).ThenByDescending(r => r.Priority == Statuses.ReportPriority.Critical)
                .ThenBy(r => r.CreatedAt).ThenBy(r => r.ReportId).Take(take).Select(r => new BoardTop(r.ReportId, r.AnswerBy, null)).ToListAsync();

        // From the stage of the report, like the counts, and not from its job: a report whose job is missing still counts and still shows.
        async Task<List<BoardTop>> WithCrewAsync(string[] stages) =>
            (await (from r in db.Reports.OfSupervisor(db, supervisorId)
                    where stages.Contains(r.Stage)
                    select new { r.Id, r.Priority, r.CreatedAt, DueAt = db.WorkOrderDue.Where(d => d.WorkOrderId == db.WorkOrders.Where(w => w.ReportId == r.Id).Max(w => (int?)w.Id)).Select(d => (DateTime?)d.DueAt).FirstOrDefault() })
                .OrderByDescending(r => r.DueAt != null && r.DueAt < now).ThenByDescending(r => r.Priority == Statuses.ReportPriority.Critical)
                .ThenBy(r => r.CreatedAt).ThenBy(r => r.Id).Take(take).ToListAsync())
            .Select(r => new BoardTop(r.Id, r.DueAt, null)).ToList();
    }

    private sealed record BoardTop(int ReportId, DateTime? Limit, DateTime? ClosedAt);

    // The place, the crew, the newest picture and the counts of the cards of all columns together.
    private async Task<Dictionary<int, BoardRow>> ToBoardRowsAsync(IReadOnlyList<BoardTop> cards)
    {
        var ids = cards.Select(c => c.ReportId).ToList();
        var reports = await (from r in db.Reports
                             where ids.Contains(r.Id)
                             join a in db.Areas on r.AreaId equals a.Id into areas
                             from a in areas.DefaultIfEmpty()
                             select new { r.Id, r.Reference, r.Title, r.Priority, Category = r.Category.Name, Area = a.Name, r.Lat, r.Lng, r.CreatedAt }).ToDictionaryAsync(r => r.Id);
        var jobs = (await (from w in db.WorkOrders
                           where ids.Contains(w.ReportId)
                           select new { w.Id, w.ReportId, Team = w.Team.Name, Notes = db.WorkNotes.Count(n => n.WorkOrderId == w.Id),
                               SentAt = db.WorkOrderEvents.Where(e => e.WorkOrderId == w.Id && e.Step == Statuses.WorkOrderEventStep.Submitted).Max(e => (DateTime?)e.CreatedAt) }).ToListAsync())
            .ToLookup(w => w.ReportId);
        var work = (await (from p in db.WorkPhotos
                           join w in db.WorkOrders on p.WorkOrderId equals w.Id
                           where ids.Contains(w.ReportId)
                           orderby p.TakenAt, p.Id
                           select new { w.ReportId, p.Url }).ToListAsync()).ToLookup(p => p.ReportId, p => p.Url);
        var sent = (await db.ReportPhotos.Where(p => ids.Contains(p.ReportId)).OrderBy(p => p.Id).Select(p => new { p.ReportId, p.Url }).ToListAsync())
            .ToLookup(p => p.ReportId, p => p.Url);

        return cards.ToDictionary(c => c.ReportId, c =>
        {
            var r = reports[c.ReportId];
            var crew = jobs[r.Id].MaxBy(w => w.Id);
            return new BoardRow(r.Id, r.Reference, r.Title, r.Priority, r.Category, r.Area, r.Lat, r.Lng, r.CreatedAt, c.Limit, c.ClosedAt,
                crew?.Id, crew?.Team, crew?.SentAt, work[r.Id].LastOrDefault() ?? sent[r.Id].FirstOrDefault(),
                sent[r.Id].Count() + work[r.Id].Count(), jobs[r.Id].Sum(w => w.Notes));
        });
    }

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

    public Task<Dictionary<string, int>> CountSentByStageAsync(DateTime from, DateTime until) =>
        db.Reports.Where(r => r.CreatedAt >= from && r.CreatedAt < until)
            .GroupBy(r => r.Stage).Select(g => new { Stage = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Stage, g => g.Count);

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
        var emergencies = db.WorkOrders.Where(CrewRules.IsEmergencyAhead);
        var teams = await (from t in db.Teams.Open()
                           join d in db.Departments on t.DepartmentId equals d.Id
                           join s in db.TeamStatus on t.Id equals s.TeamId
                           select new { d.Id, d.Name, Status = emergencies.Any(w => w.TeamId == t.Id) ? "busy" : s.Status }).ToListAsync();
        var departments = await db.Departments.OrderBy(d => d.Name).Select(d => new { d.Id, d.Name }).ToListAsync();
        // The same jobs as "Open" on Team tasks. A job belongs to the department of its crew.
        var jobs = await (from w in db.WorkOrders
                          join t in db.Teams on w.TeamId equals t.Id
                          where Statuses.TodoWorkOrderStatuses.Contains(w.Status)
                          group w by t.DepartmentId into g
                          select new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count);
        return departments.Select(d => new DepartmentLoad(d.Id, d.Name, teams.Count(t => t.Id == d.Id), teams.Count(t => t.Id == d.Id && t.Status == "busy"), jobs.GetValueOrDefault(d.Id))).ToList();
    }

    public async Task<RatingSummary> GetRatingSummaryAsync(DateTime since)
    {
        var stars = await (from x in db.Ratings join r in db.Reports on x.ReportId equals r.Id where x.CreatedAt >= since select (int)x.Stars).ToListAsync();
        return new RatingSummary(stars.Count == 0 ? null : stars.Average(), stars.Count);
    }

    public async Task<Paged<ArchiveRow>> PageArchiveAsync(ArchiveFilter filter, int page, int size)
    {
        var found = from r in db.Reports.OfSupervisor(db, filter.SupervisorId)
                    where !Statuses.OpenReportStages.Contains(r.Stage) && (filter.CityId == null || r.MunicipalityId == filter.CityId)
                    join c in db.ReportClosed on r.Id equals c.ReportId into closed
                    from c in closed.DefaultIfEmpty()
                    join a in db.Areas on r.AreaId equals a.Id into areas
                    from a in areas.DefaultIfEmpty()
                    select new { Report = r, Area = a.Name, ClosedAt = (DateTime?)c.ClosedAt };

        // The crew of a report is the one on its last work order.
        var crews = from w in db.WorkOrders
                    join t in db.Teams on w.TeamId equals t.Id
                    join d in db.Departments on t.DepartmentId equals d.Id
                    select new { w.ReportId, w.Id, Team = t.Name, Department = d.Name };

        found = filter.Outcome switch
        {
            "fixed" => found.Where(x => x.Report.Stage == Statuses.ReportStage.Closed),
            "merged" => found.Where(x => x.Report.Stage == Statuses.ReportStage.Merged),
            "withdrawn" => found.Where(x => x.Report.Stage == Statuses.ReportStage.Withdrawn),
            "rejected" => found.Where(x => x.Report.Stage != Statuses.ReportStage.Closed && x.Report.Stage != Statuses.ReportStage.Merged && x.Report.Stage != Statuses.ReportStage.Withdrawn),
            _ => found,
        };
        if (filter.Department is { } department)
            found = found.Where(x => crews.Where(c => c.ReportId == x.Report.Id).OrderByDescending(c => c.Id).Select(c => c.Department).FirstOrDefault() == department);
        if (filter.Since is { } since)
            found = found.Where(x => (x.ClosedAt ?? x.Report.CreatedAt) >= since);
        if (filter.SentIn is { } month)
        {
            var (from, until) = SentMonth.Range(month);
            found = found.Where(x => x.Report.CreatedAt >= from && x.Report.CreatedAt < until);
        }
        if (filter.Words is { } words)
            found = found.WhereFound(words, x => x.Report.Reference.Contains(words),
                part => x => NameSearch.Folded(x.Report.Title).Contains(part) || NameSearch.Folded(x.Area).Contains(part)
                    || crews.Where(c => c.ReportId == x.Report.Id).OrderByDescending(c => c.Id).Take(1)
                        .Any(c => NameSearch.Folded(c.Team).Contains(part) || NameSearch.Folded(c.Department).Contains(part)));

        var paged = await (from x in found
                           join rating in db.Ratings on x.Report.Id equals rating.ReportId into ratings
                           from rating in ratings.DefaultIfEmpty()
                           orderby x.ClosedAt ?? x.Report.CreatedAt descending, x.Report.Id descending
                           select new ArchiveLine0(x.Report.Id, x.Report.Reference, x.Report.Title, x.Report.Category.Name, x.Area, x.Report.Stage, x.Report.Priority,
                               x.Report.CreatedAt, x.ClosedAt, (int?)rating.Stars, x.Report.Lat, x.Report.Lng))
            .ToPagedAsync(page, size);
        // The Excel file asks for thousands of rows at once: their crews and photos are read a thousand at a time.
        var rows = new List<ArchiveRow>(paged.Items.Count);
        foreach (var part in paged.Items.Chunk(1000)) rows.AddRange(await ToArchiveRowsAsync(part));
        return paged.With(rows);
    }

    public Task<List<string>> ListArchiveDepartmentsAsync() =>
        (from w in db.WorkOrders
         join r in db.Reports on w.ReportId equals r.Id
         where !Statuses.OpenReportStages.Contains(r.Stage)
         join t in db.Teams on w.TeamId equals t.Id
         join d in db.Departments on t.DepartmentId equals d.Id
         select d.Name).Distinct().OrderBy(n => n).ToListAsync();

    private sealed record ArchiveLine0(int Id, string Reference, string Title, string Category, string? Area, string Stage, string Priority,
        DateTime CreatedAt, DateTime? ClosedAt, int? Stars, decimal Lat, decimal Lng);

    // The crew and the photos of the reports of one page.
    private async Task<List<ArchiveRow>> ToArchiveRowsAsync(IReadOnlyList<ArchiveLine0> rows)
    {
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

    public async Task<List<ReportPoint>> ListReportPointsAsync(DateTime since) =>
        (await db.Reports.Where(r => r.CreatedAt >= since && !MapRules.NotCounted.Contains(r.Stage)).OrderByDescending(r => r.CreatedAt)
            .Select(r => new { r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.CategoryId, r.AreaId, r.CreatedAt }).ToListAsync())
        .Select(r => new ReportPoint(r.Id, r.Reference, r.Title, r.Lat, r.Lng, r.CategoryId, r.AreaId, r.CreatedAt)).ToList();

    public async Task<List<OlderReport>> ListOpenBeforeAsync(DateTime before) =>
        (await db.Reports.Where(r => r.CreatedAt < before && Statuses.OpenReportStages.Contains(r.Stage))
            .Select(r => new { r.CategoryId, r.AreaId, r.CreatedAt }).ToListAsync())
        .Select(r => new OlderReport(r.CategoryId, r.AreaId, r.CreatedAt)).ToList();
}
