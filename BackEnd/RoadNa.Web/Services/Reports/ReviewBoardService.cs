using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Reports;

/// <summary>The tab of the review screen a report sits on.</summary>
public static class ReviewTab
{
    public const string Review = "review";
    public const string Waiting = "waiting";
    /// <summary>Waiting, and the last crew gave the job back: it shows its reason.</summary>
    public const string Returned = "returned";
}

/// <summary>One report in the review list, with the facts the detail panel shows. <see cref="ReturnedTeamId"/>: the crew that had it, so another one is offered first.</summary>
public sealed record ReviewItem(
    Report Report, string Tab, string CategoryName, string ReporterName, string AreaName, string? PhotoUrl,
    IReadOnlyList<string> Flags, int DepartmentId, string DepartmentName, Report? EarlierDuplicate, string? ReturnedNote, int? ReturnedTeamId = null,
    IReadOnlyList<ReviewPhoto>? Photos = null, PhotoAskNote? PhotoAsk = null)
{
    /// <summary>What the page showed, sent back with the decision.</summary>
    public string SeenPhotos => ReportPhotos.Seen((Photos ?? []).Select(p => p.Id));
}

/// <summary>A photo of the resident. <see cref="AddedAt"/> is set when it came after the report was sent.</summary>
public sealed record ReviewPhoto(int Id, string Url, DateTime? AddedAt);

/// <summary>A kind of problem and the department that fixes it (the reviewer changes the category, the department follows).</summary>
public sealed record BoardCategory(int Id, string Name, int DepartmentId, string DepartmentName);

/// <summary>A crew on the teams board. <see cref="BusyWith"/> is the reference of the report it is on. A crew without a
/// working vehicle can still be given a job; the page only says so.</summary>
public sealed record BoardTeam(int Id, string Name, int DepartmentId, string DepartmentName, string? BusyWith, string? BusyLabel, bool CanBePulled, bool HasWorkingVehicle)
{
    public bool IsFree => BusyWith is null;
}

/// <summary>What the reviewer asked for. No tab: "review", or with search words the first tab that has a match.</summary>
public sealed record ReviewQuery(string? Tab = null, string? Words = null, int Page = 1);

/// <summary>How many reports of each tab match the search.</summary>
public sealed record ReviewCounts(int Review, int Waiting, int Returned);

/// <summary>A free crew that has a waiting report of its department.</summary>
public sealed record FreeCrew(BoardTeam Team, int ReportId, string Reference);

/// <summary>
/// The review screen: one page of the open tab, the counts of all tabs and the crews. The two banners
/// (<see cref="Emergency"/>, <see cref="FreeCrew"/>) look at the whole queue, whatever tab, page or search is open.
/// </summary>
public sealed record ReviewBoard(
    string Tab, Paged<ReviewItem> Queue, ReviewCounts Counts, IReadOnlyList<BoardCategory> Categories, IReadOnlyList<BoardTeam> Teams,
    int AssignedToday, Report? Emergency, FreeCrew? FreeCrew)
{
    public IReadOnlyList<ReviewItem> Items => Queue.Items;
}

/// <summary>Everything the "Review and assign" screen shows, gathered once (a page of the queue or the waiting list, the teams board).</summary>
public interface IReviewBoardService
{
    Task<ReviewBoard> GetAsync(ReviewQuery? query = null);
}

public sealed class ReviewBoardService(
    IReportRepository reports,
    IWorkOrderRepository workOrders,
    IRepository<Category> categories,
    IRepository<DepartmentCategory> departmentCategories,
    IRepository<Vehicle> vehicles,
    IRepository<Department> departments,
    IRepository<Team> teams,
    IVisitorReportRepository visitors,
    IRepository<Area> areas,
    IRepository<ReportPhoto> photos,
    IRepository<ReportFlag> flags,
    IRepository<WorkOrderEvent> workEvents,
    IRepository<WorkCheck> checks,
    IRepository<ReopenRequest> reopened,
    INotificationRepository notes,
    ICrewOrderService crewOrder,
    TimeProvider clock) : IReviewBoardService
{
    private const int DuplicateMeters = 100;

    public async Task<ReviewBoard> GetAsync(ReviewQuery? query = null)
    {
        query ??= new ReviewQuery();
        var words = PagedQuery.Words(query.Words);
        var counts = new ReviewCounts(
            await CountAsync(ReviewTab.Review, words), await CountAsync(ReviewTab.Waiting, words), await CountAsync(ReviewTab.Returned, words));
        var tab = query.Tab is ReviewTab.Review or ReviewTab.Waiting or ReviewTab.Returned ? query.Tab
            : words is null || counts.Review > 0 ? ReviewTab.Review
            : counts.Waiting > 0 ? ReviewTab.Waiting : counts.Returned > 0 ? ReviewTab.Returned : ReviewTab.Review;

        var (stage, returnedJobs) = Where(tab);
        var found = await reports.PageQueueAsync(stage, returnedJobs, words, query.Page, Paging.Rows);
        var queue = found.Items;
        var ids = queue.Select(r => r.Id).ToList();

        var categoryNames = (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name);
        var departmentNames = (await departments.ListAsync()).ToDictionary(d => d.Id, d => d.Name);
        var departmentOf = (await departmentCategories.ListAsync()).ToDictionary(x => (x.MunicipalityId, x.CategoryId), x => x.DepartmentId);
        var reporters = await visitors.ListReporterNamesAsync(ids);
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        var photosOf = (await photos.ListAsync(p => ids.Contains(p.ReportId))).OrderBy(p => p.Id).ToLookup(p => p.ReportId);
        var flagsOf = (await flags.ListAsync(f => ids.Contains(f.ReportId))).GroupBy(f => f.ReportId).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(f => f.Flag).ToList());
        var returned = tab == ReviewTab.Returned ? await ReturnedNotesAsync(queue) : [];

        var asks = tab == ReviewTab.Review ? await notes.ListPhotoAsksAsync(ids) : [];   // only while a report is to review
        var now = clock.GetUtcNow().UtcDateTime;

        var items = new List<ReviewItem>();
        foreach (var report in queue)
        {
            departmentOf.TryGetValue((report.MunicipalityId, report.CategoryId), out var departmentId);
            var back = returned.TryGetValue(report.Id, out var had) ? had : default;
            items.Add(new ReviewItem(
                report,
                Tab: tab,
                CategoryName: categoryNames.GetValueOrDefault(report.CategoryId, ""),
                ReporterName: FirstNameAndInitial(reporters.GetValueOrDefault(report.ReporterId, "")),
                AreaName: report.AreaId is int areaId ? areaNames.GetValueOrDefault(areaId, "") : "",
                PhotoUrl: photosOf[report.Id].FirstOrDefault()?.Url,
                Flags: flagsOf.GetValueOrDefault(report.Id) ?? [],
                DepartmentId: departmentId,
                DepartmentName: departmentNames.GetValueOrDefault(departmentId, "No department yet"),
                EarlierDuplicate: await EarlierDuplicateAsync(report),
                ReturnedNote: back.Note, ReturnedTeamId: back.TeamId,
                Photos: photosOf[report.Id].Select(p => new ReviewPhoto(p.Id, p.Url, ReportPhotos.AddedLater(p, report) ? p.CreatedAt : null)).ToList(),
                PhotoAsk: PhotoAskNote.From(asks.GetValueOrDefault(report.Id), now)));
        }

        var crews = await TeamsAsync(departmentNames);
        var assignedToday = await workOrders.CountAsync(w => w.CreatedAt >= clock.GetUtcNow().UtcDateTime.Date);
        return new ReviewBoard(tab, found.With(items), counts, BoardCategories(categoryNames, departmentOf, departmentNames), crews,
            assignedToday, await reports.FirstEmergencyAsync(), await FreeCrewAsync(crews, departmentOf));
    }

    private static (string Stage, bool? Returned) Where(string tab) => tab switch
    {
        ReviewTab.Waiting => (Statuses.ReportStage.Waiting, false),
        ReviewTab.Returned => (Statuses.ReportStage.Waiting, true),
        _ => (Statuses.ReportStage.Review, null),
    };

    private Task<int> CountAsync(string tab, string? words)
    {
        var (stage, returned) = Where(tab);
        return reports.CountQueueAsync(stage, returned, words);
    }

    // The banner offers the first free crew that has something waiting.
    private async Task<FreeCrew?> FreeCrewAsync(IReadOnlyList<BoardTeam> crews, Dictionary<(int MunicipalityId, int CategoryId), int> departmentOf)
    {
        foreach (var team in crews.Where(t => t.IsFree).DistinctBy(t => t.DepartmentId))
        {
            var kinds = departmentOf.Where(d => d.Value == team.DepartmentId).Select(d => d.Key).ToList();
            if (kinds.Count == 0) continue;
            var waiting = await reports.FirstWaitingAsync(kinds[0].MunicipalityId, kinds.Select(k => k.CategoryId).ToList());
            if (waiting is not null) return new FreeCrew(team, waiting.Id, waiting.Reference);
        }
        return null;
    }

    // Each kind of problem with the department that fixes it in this city.
    private static List<BoardCategory> BoardCategories(
        Dictionary<int, string> categoryNames, Dictionary<(int MunicipalityId, int CategoryId), int> departmentOf, Dictionary<int, string> departmentNames) =>
        categoryNames.Select(c =>
        {
            // The rows are of every city; the names are only of this one, so they say which department is meant.
            var departmentId = departmentOf.Where(d => d.Key.CategoryId == c.Key && departmentNames.ContainsKey(d.Value)).Select(d => d.Value).FirstOrDefault();
            return new BoardCategory(c.Key, c.Value, departmentId, departmentNames.GetValueOrDefault(departmentId, "No department yet"));
        }).OrderBy(c => c.Name).ToList();

    // The oldest other open report of the same kind within 100 m that was filed before this one.
    private async Task<Report?> EarlierDuplicateAsync(Report report)
    {
        var near = await reports.FindNearbyOpenAsync(report.CategoryId, report.Lat, report.Lng, DuplicateMeters);
        return near.FirstOrDefault(r => r.Id != report.Id && r.CreatedAt < report.CreatedAt);
    }

    // For each waiting report whose newest job was given back by its crew: who gave it back and why.
    private async Task<Dictionary<int, (string? Note, int? TeamId)>> ReturnedNotesAsync(IReadOnlyList<Report> waiting)
    {
        var notes = new Dictionary<int, (string? Note, int? TeamId)>();
        if (waiting.Count == 0) return notes;
        var ids = waiting.Select(r => r.Id).ToList();
        var orders = (await workOrders.ListAsync(w => ids.Contains(w.ReportId))).GroupBy(w => w.ReportId).Select(g => g.MaxBy(w => w.Id)!)
            .Where(w => w.Status == Statuses.WorkOrderStatus.Returned).ToList();
        if (orders.Count == 0) return notes;

        var orderIds = orders.Select(o => o.Id).ToList();
        var crews = (await teams.ListAsync()).ToDictionary(t => t.Id);
        var events = (await workEvents.ListAsync(e => orderIds.Contains(e.WorkOrderId) && e.Step == Statuses.WorkOrderEventStep.Returned))
            .GroupBy(e => e.WorkOrderId).ToDictionary(g => g.Key, g => g.MaxBy(e => e.Id)!);
        // A closed crew: its supervisor (a check) or the resident (a request) says why, and all of the reason stands there.
        var lastCheck = (await checks.ListAsync(c => orderIds.Contains(c.WorkOrderId) && c.Reason != null)).GroupBy(c => c.WorkOrderId).ToDictionary(g => g.Key, g => g.MaxBy(c => c.Id)!.Reason!);
        var again = (await reopened.ListAsync(r => r.WorkOrderId != null && orderIds.Contains(r.WorkOrderId.Value))).GroupBy(r => r.WorkOrderId!.Value).ToDictionary(g => g.Key, g => g.MaxBy(r => r.Id)!.Reason);
        foreach (var order in orders)
        {
            var given = events.GetValueOrDefault(order.Id);
            var crew = crews.GetValueOrDefault(order.TeamId);
            if (given is null && again.TryGetValue(order.Id, out var still))
            {
                notes[order.ReportId] = ($"The resident reopened it and {crew?.Name ?? "the crew"} is closed: {still}", order.TeamId);
                continue;
            }
            var reason = given?.Note ?? "no reason given";
            if (reason.IndexOf(WorkCheckService.ClosedCrew, StringComparison.Ordinal) is >= 0 and var at && lastCheck.TryGetValue(order.Id, out var why))
                reason = reason[..(at + WorkCheckService.ClosedCrew.Length)] + why;
            var takenBack = crew is { ClosedAt: null } && given?.ActorId == crew.SupervisorId;
            notes[order.ReportId] = (takenBack ? $"The supervisor took it back from {crew!.Name}: {reason}" : $"{crew?.Name ?? "A crew"} returned it: {reason}", order.TeamId);
        }
        return notes;
    }

    private async Task<IReadOnlyList<BoardTeam>> TeamsAsync(Dictionary<int, string> departmentNames)
    {
        var turns = await crewOrder.GetAsync();
        var busyOrders = (await workOrders.ListAsync(CrewRules.KeepsCrew)).GroupBy(w => w.TeamId)
            .ToDictionary(g => g.Key, g => turns.InOrder(g, w => w.Id)[0]);   // the job it is out on comes before an emergency ahead
        var busyReportIds = busyOrders.Values.Select(w => w.ReportId).ToList();
        var references = (await reports.ListAsync(r => busyReportIds.Contains(r.Id))).ToDictionary(r => r.Id, r => r.Reference);
        var allTeams = await teams.ListAsync(CrewRules.IsOpen);
        var working = (await vehicles.ListAsync(v => v.OutOfWorkAt == null)).Select(v => v.Id).ToHashSet();

        // A crew that is only on the way (or just arrived) can be pulled for an emergency.
        var pullable = new HashSet<int>();
        foreach (var departmentId in allTeams.Select(t => t.DepartmentId).Distinct())
            foreach (var job in await workOrders.ListPullableAsync(departmentId)) pullable.Add(job.TeamId);

        return allTeams.OrderBy(t => t.Name).Select(team =>
        {
            busyOrders.TryGetValue(team.Id, out var job);
            return new BoardTeam(team.Id, team.Name, team.DepartmentId, departmentNames.GetValueOrDefault(team.DepartmentId, ""),
                BusyWith: job is null ? null : references.GetValueOrDefault(job.ReportId, job.Code),
                BusyLabel: job?.Status switch
                {
                    Statuses.WorkOrderStatus.OnWay => "On the way",
                    Statuses.WorkOrderStatus.Arrived => "On site",
                    Statuses.WorkOrderStatus.InProgress => "Working",
                    Statuses.WorkOrderStatus.Assigned => CrewRules.EmergencyLabel,
                    _ => null,
                },
                CanBePulled: pullable.Contains(team.Id),
                HasWorkingVehicle: team.VehicleId is int vehicle && working.Contains(vehicle));
        }).ToList();
    }

    // Reviewers see "Amira K.", not a full name.
    private static string FirstNameAndInitial(string full)
    {
        var parts = full.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "A resident" : parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
    }
}
