using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Web.Services.Figures;

/// <summary>Everything the operations dashboard shows, worked out for the signed-in person's city.</summary>
public sealed record DashboardPage(
    CityFigures Figures, int OpenIncidents, int ReceivedLast24Hours, RatingSummary Ratings, int Days,
    IReadOnlyList<DayCount> PerDay, IReadOnlyList<CategoryCount> Categories, IReadOnlyList<DepartmentLoad> Load,
    IReadOnlyList<AreaCount> Hotspots, IReadOnlyList<AttentionRow> Attention, IReadOnlyList<EscalationRow> Escalations);

public sealed record HeatArea(int Id, string Name, decimal Lat, decimal Lng);
public sealed record HeatCategory(int Id, string Name);
public sealed record HeatCrew(string Name, string Kind, decimal Lat, decimal Lng);

/// <summary>What the heatmap draws: areas, categories, every report of the last 90 days as a point, and where the crews are now.</summary>
public sealed record HeatmapData(IReadOnlyList<HeatArea> Areas, IReadOnlyList<HeatCategory> Categories, IReadOnlyList<ReportPoint> Points, IReadOnlyList<HeatCrew> Crews, DateTime Now, IReadOnlyList<OlderReport> OpenOlder);

/// <summary>What the operations map draws: report pins and the newest position of each vehicle.</summary>
public sealed record OpsMapData(MapPins Pins, List<LiveVehicle> Vehicles);

/// <summary>One line of a report's history: when, who and what happened.</summary>
public sealed record HistoryLine(DateTime At, string Who, string What);

/// <summary>Read-only pages for the staff screens that show lists and figures: dashboard, SLA orders, archive.</summary>
public interface IOverviewService
{
    /// <summary>The dashboard. <paramref name="days"/> is the period of the chart and the category list (7, 14 or 30).</summary>
    Task<DashboardPage> GetDashboardAsync(int staffId, int days);
    Task<List<OrderRow>> ListOpenOrdersAsync();
    Task<Paged<OrderRow>> PageOpenOrdersAsync(string? words, string? level, int page, int? supervisorId = null);
    Task<OrderCounts> CountOpenOrdersAsync(string? words);
    /// <summary>The accepted reports that wait for a crew, the longest waiting first.</summary>
    Task<Paged<WaitingRow>> PageWaitingAsync(string? words, int page);
    /// <summary>All of them, whatever was searched: this number must not hide any.</summary>
    Task<WaitingCounts> CountWaitingAsync();
    /// <summary>The newest finished reports, for a short "lately fixed" list.</summary>
    Task<List<ArchiveRow>> ListArchiveAsync(int take, int? cityId);
    Task<Paged<ArchiveRow>> PageArchiveAsync(ArchiveFilter filter, int page);
    /// <summary>The archive as an Excel file: everything the filters find, newest first, up to <see cref="ArchiveWorkbook.MaxRows"/>.</summary>
    Task<byte[]> ExportArchiveAsync(ArchiveFilter filter);
    Task<List<string>> ListArchiveDepartmentsAsync();
    /// <summary>What happened to the reports sent in a month (<see cref="SentMonth.Of"/>), for the whole working city.</summary>
    Task<SentMonth> GetSentAsync(DateOnly? month);
    /// <summary>Open reports and the ones fixed in the last 30 days, as pins for the operations map, with the live position of every vehicle.</summary>
    Task<OpsMapData> GetOpsMapAsync(int? kind = null);
    Task<HeatmapData> GetHeatmapAsync();
    /// <summary>The history of one report of the signed-in person's city, oldest first; null when there is no such report.</summary>
    Task<List<HistoryLine>?> GetHistoryAsync(int reportId);
}

public sealed class OverviewService(
    IOverviewRepository overview, IDashboardService dashboard, IFleetService fleet, ILiveMapService map,
    IRepository<Area> areas, IRepository<Category> categories, IRepository<Report> reports,
    IRepository<ReportEvent> events, IRepository<AppUser> users, IVisitorReportRepository visitors, TimeProvider clock) : IOverviewService
{
    private static readonly int[] AllowedDays = [7, 14, 30];

    public async Task<DashboardPage> GetDashboardAsync(int staffId, int days)
    {
        if (!AllowedDays.Contains(days)) days = 14;
        var now = clock.GetUtcNow().UtcDateTime;
        var since = AmmanTime.DayStart(now, daysBack: days - 1);

        return new DashboardPage(
            Figures: await dashboard.GetFiguresAsync(),
            OpenIncidents: await overview.CountOpenReportsAsync(),
            ReceivedLast24Hours: await overview.CountReceivedSinceAsync(now.AddHours(-24)),
            Ratings: await overview.GetRatingSummaryAsync(now.AddDays(-30)),
            Days: days,
            PerDay: await overview.CountPerDayAsync(since, now),
            Categories: await dashboard.GetCategoryMixAsync(days),
            Load: await overview.ListDepartmentLoadAsync(),
            Hotspots: (await dashboard.GetHeatmapAsync(days)).Where(a => a.AreaId is not null).Take(3).ToList(),
            // Overdue or due within the next 6 hours.
            Attention: await overview.ListDueBeforeAsync(now.AddHours(6), 8),
            Escalations: await overview.ListEscalationsAsync(staffId));
    }

    public Task<List<OrderRow>> ListOpenOrdersAsync() => overview.ListOpenOrdersAsync();
    public Task<Paged<OrderRow>> PageOpenOrdersAsync(string? words, string? level, int page, int? supervisorId = null) =>
        overview.PageOpenOrdersAsync(words, level, clock.GetUtcNow().UtcDateTime, page, Paging.Rows, supervisorId);
    public Task<OrderCounts> CountOpenOrdersAsync(string? words) => overview.CountOpenOrdersAsync(words, clock.GetUtcNow().UtcDateTime);

    public Task<Paged<WaitingRow>> PageWaitingAsync(string? words, int page) => overview.PageWaitingAsync(words, page, Paging.Rows);
    public Task<WaitingCounts> CountWaitingAsync() => overview.CountWaitingAsync(clock.GetUtcNow().UtcDateTime);

    public async Task<List<ArchiveRow>> ListArchiveAsync(int take, int? cityId) => [.. (await overview.PageArchiveAsync(new ArchiveFilter(CityId: cityId), 1, take)).Items];
    public Task<Paged<ArchiveRow>> PageArchiveAsync(ArchiveFilter filter, int page) => overview.PageArchiveAsync(filter, page, Paging.Cards);
    public async Task<byte[]> ExportArchiveAsync(ArchiveFilter filter) =>
        ArchiveWorkbook.Build(await overview.PageArchiveAsync(filter, 1, ArchiveWorkbook.MaxRows), filter, clock.GetUtcNow().UtcDateTime);
    public Task<List<string>> ListArchiveDepartmentsAsync() => overview.ListArchiveDepartmentsAsync();

    public async Task<SentMonth> GetSentAsync(DateOnly? month)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var shown = SentMonth.Of(month, now);
        var (from, until) = SentMonth.Range(shown);
        return SentMonth.From(shown, now, await overview.CountSentByStageAsync(from, until));
    }

    public async Task<OpsMapData> GetOpsMapAsync(int? kind = null) =>
        new(await map.ListPinsAsync(0, kind), await fleet.GetLiveAsync());

    public async Task<HeatmapData> GetHeatmapAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new HeatmapData(
            (await areas.ListAsync()).OrderBy(a => a.Name).Select(a => new HeatArea(a.Id, a.Name, a.CenterLat, a.CenterLng)).ToList(),
            (await categories.ListAsync()).OrderBy(c => c.Name).Select(c => new HeatCategory(c.Id, c.Name)).ToList(),
            await overview.ListReportPointsAsync(now.AddDays(-90)),
            (await fleet.GetLiveAsync()).Select(v => new HeatCrew(v.TeamName ?? v.Plate, v.Kind, v.Lat, v.Lng)).ToList(),
            now,
            await overview.ListOpenBeforeAsync(now.AddDays(-7)));
    }

    public async Task<List<HistoryLine>?> GetHistoryAsync(int reportId)
    {
        if (await reports.FindAsync(reportId) is null) return null; // the report carries the city filter
        var list = (await events.ListAsync(e => e.ReportId == reportId)).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToList();
        var ids = list.Where(e => e.ActorId != null).Select(e => e.ActorId!.Value).Distinct().ToList();
        var names = (await users.ListAsync(u => ids.Contains(u.Id))).ToDictionary(u => u.Id, u => u.FullName);
        foreach (var (id, name) in await visitors.ListReporterNamesAsync([reportId])) names.TryAdd(id, name);   // may live in another city
        return list.Select(e => new HistoryLine(e.CreatedAt, e.ActorId is int a && names.TryGetValue(a, out var n) ? n : "RoadNa",
            Humanize(e.EventType) + (string.IsNullOrWhiteSpace(e.Note) ? "" : $": {e.Note}"))).ToList();
    }

    private static string Humanize(string type) => type.Length == 0 ? "" : char.ToUpperInvariant(type[0]) + type[1..].Replace('_', ' ');
}
