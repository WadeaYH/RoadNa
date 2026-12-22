using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Reports;

/// <summary>The tab of the review screen a report sits on.</summary>
public static class ReviewTab
{
    public const string Review = "review";
    public const string Waiting = "waiting";
    /// <summary>Waiting, and the last crew gave the job back: it shows its reason.</summary>
    public const string Returned = "returned";
}

/// <summary>One report in the review list, with the facts the detail panel shows.</summary>
public sealed record ReviewItem(
    Report Report, string Tab, string CategoryName, string ReporterName, string AreaName, string? PhotoUrl,
    IReadOnlyList<string> Flags, int DepartmentId, string DepartmentName, Report? EarlierDuplicate, string? ReturnedNote);

/// <summary>A kind of problem and the department that fixes it (the reviewer changes the category, the department follows).</summary>
public sealed record BoardCategory(int Id, string Name, int DepartmentId, string DepartmentName);

/// <summary>A crew on the teams board. <see cref="BusyWith"/> is the reference of the report it is on.</summary>
public sealed record BoardTeam(int Id, string Name, int DepartmentId, string DepartmentName, string? BusyWith, string? BusyLabel, bool CanBePulled)
{
    public bool IsFree => BusyWith is null;
}

public sealed record ReviewBoard(
    IReadOnlyList<ReviewItem> Items, IReadOnlyList<BoardCategory> Categories, IReadOnlyList<BoardTeam> Teams, int AssignedToday)
{
    public int Count(string tab) => Items.Count(i => i.Tab == tab);

    /// <summary>The first critical report still to review: the emergency banner is about it.</summary>
    public ReviewItem? Emergency => Items.FirstOrDefault(i => i.Tab == ReviewTab.Review && i.Report.Priority == Statuses.ReportPriority.Critical);

    /// <summary>A free crew that has a waiting report of its department: the banner offers to assign it.</summary>
    public (BoardTeam Team, ReviewItem Report)? FreeTeamWithWaitingReport()
    {
        foreach (var team in Teams.Where(t => t.IsFree))
        {
            var waiting = Items.FirstOrDefault(i => i.Tab != ReviewTab.Review && i.DepartmentId == team.DepartmentId);
            if (waiting is not null) return (team, waiting);
        }
        return null;
    }
}

/// <summary>Everything the "Review and assign" screen shows, gathered once (the queue, the waiting list, the teams board).</summary>
public interface IReviewBoardService
{
    Task<ReviewBoard> GetAsync();
}

public sealed class ReviewBoardService(
    IReviewService review,
    IReportRepository reports,
    IWorkOrderRepository workOrders,
    IRepository<Category> categories,
    IRepository<DepartmentCategory> departmentCategories,
    IRepository<Department> departments,
    IRepository<Team> teams,
    IRepository<AppUser> users,
    IRepository<Area> areas,
    IRepository<ReportPhoto> photos,
    IRepository<ReportFlag> flags,
    IRepository<WorkOrderEvent> workEvents,
    TimeProvider clock) : IReviewBoardService
{
    private const int DuplicateMeters = 100;

    public async Task<ReviewBoard> GetAsync()
    {
        var toReview = await review.GetToReviewAsync();
        var waiting = await review.GetWaitingAsync();
        var queue = toReview.Concat(waiting).ToList();
        var ids = queue.Select(r => r.Id).ToList();

        var categoryNames = (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name);
        var departmentNames = (await departments.ListAsync()).ToDictionary(d => d.Id, d => d.Name);
        var departmentOf = (await departmentCategories.ListAsync()).ToDictionary(x => (x.MunicipalityId, x.CategoryId), x => x.DepartmentId);
        var reporterIds = queue.Select(r => r.ReporterId).Distinct().ToList();
        var reporters = (await users.ListAsync(u => reporterIds.Contains(u.Id))).ToDictionary(u => u.Id, u => u.FullName);
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        var firstPhoto = (await photos.ListAsync(p => ids.Contains(p.ReportId))).GroupBy(p => p.ReportId).ToDictionary(g => g.Key, g => g.OrderBy(p => p.Id).First().Url);
        var flagsOf = (await flags.ListAsync(f => ids.Contains(f.ReportId))).GroupBy(f => f.ReportId).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(f => f.Flag).ToList());
        var returned = await ReturnedNotesAsync(waiting);

        var items = new List<ReviewItem>();
        foreach (var report in queue)
        {
            departmentOf.TryGetValue((report.MunicipalityId, report.CategoryId), out var departmentId);
            returned.TryGetValue(report.Id, out var note);
            items.Add(new ReviewItem(
                report,
                Tab: report.Stage == Statuses.ReportStage.Review ? ReviewTab.Review : note is null ? ReviewTab.Waiting : ReviewTab.Returned,
                CategoryName: categoryNames.GetValueOrDefault(report.CategoryId, ""),
                ReporterName: FirstNameAndInitial(reporters.GetValueOrDefault(report.ReporterId, "")),
                AreaName: report.AreaId is int areaId ? areaNames.GetValueOrDefault(areaId, "") : "",
                PhotoUrl: firstPhoto.GetValueOrDefault(report.Id),
                Flags: flagsOf.GetValueOrDefault(report.Id) ?? [],
                DepartmentId: departmentId,
                DepartmentName: departmentNames.GetValueOrDefault(departmentId, "No department yet"),
                EarlierDuplicate: await EarlierDuplicateAsync(report),
                ReturnedNote: note));
        }

        // Critical first, then the oldest: the order a reviewer should work in.
        var ordered = items.OrderByDescending(i => Array.IndexOf(Statuses.ReportPriority.All, i.Report.Priority)).ThenBy(i => i.Report.CreatedAt).ToList();
        var assignedToday = await workOrders.CountAsync(w => w.CreatedAt >= clock.GetUtcNow().UtcDateTime.Date);
        return new ReviewBoard(ordered, BoardCategories(categoryNames, departmentOf, departmentNames), await TeamsAsync(departmentNames), assignedToday);
    }

    // Each kind of problem with the department that fixes it (the first one found when cities differ; a reviewer sees one city).
    private static List<BoardCategory> BoardCategories(
        Dictionary<int, string> categoryNames, Dictionary<(int MunicipalityId, int CategoryId), int> departmentOf, Dictionary<int, string> departmentNames) =>
        categoryNames.Select(c =>
        {
            var departmentId = departmentOf.Where(d => d.Key.CategoryId == c.Key).Select(d => d.Value).FirstOrDefault();
            return new BoardCategory(c.Key, c.Value, departmentId, departmentNames.GetValueOrDefault(departmentId, "No department yet"));
        }).OrderBy(c => c.Name).ToList();

    // The oldest other open report of the same kind within 100 m that was filed before this one.
    private async Task<Report?> EarlierDuplicateAsync(Report report)
    {
        var near = await reports.FindNearbyOpenAsync(report.CategoryId, report.Lat, report.Lng, DuplicateMeters);
        return near.FirstOrDefault(r => r.Id != report.Id && r.CreatedAt < report.CreatedAt);
    }

    // For each waiting report whose newest job was given back by its crew: who gave it back and why.
    private async Task<Dictionary<int, string>> ReturnedNotesAsync(List<Report> waiting)
    {
        var notes = new Dictionary<int, string>();
        if (waiting.Count == 0) return notes;
        var ids = waiting.Select(r => r.Id).ToList();
        var orders = (await workOrders.ListAsync(w => ids.Contains(w.ReportId))).GroupBy(w => w.ReportId).Select(g => g.MaxBy(w => w.Id)!)
            .Where(w => w.Status == Statuses.WorkOrderStatus.Returned).ToList();
        if (orders.Count == 0) return notes;

        var orderIds = orders.Select(o => o.Id).ToList();
        var teamNames = (await teams.ListAsync()).ToDictionary(t => t.Id, t => t.Name);
        var events = (await workEvents.ListAsync(e => orderIds.Contains(e.WorkOrderId) && e.Step == Statuses.WorkOrderEventStep.Returned))
            .GroupBy(e => e.WorkOrderId).ToDictionary(g => g.Key, g => g.MaxBy(e => e.Id)!);
        foreach (var order in orders)
        {
            var reason = events.GetValueOrDefault(order.Id)?.Note ?? "no reason given";
            notes[order.ReportId] = $"{teamNames.GetValueOrDefault(order.TeamId, "A crew")} returned it: {reason}";
        }
        return notes;
    }

    private async Task<IReadOnlyList<BoardTeam>> TeamsAsync(Dictionary<int, string> departmentNames)
    {
        var busyOrders = (await workOrders.ListAsync(CrewRules.KeepsCrew)).GroupBy(w => w.TeamId)
            .ToDictionary(g => g.Key, g => g.OrderBy(w => w.Status == Statuses.WorkOrderStatus.Assigned).ThenBy(w => w.QueuePosition).First()); // the job it is out on comes before an emergency ahead
        var busyReportIds = busyOrders.Values.Select(w => w.ReportId).ToList();
        var references = (await reports.ListAsync(r => busyReportIds.Contains(r.Id))).ToDictionary(r => r.Id, r => r.Reference);
        var allTeams = await teams.ListAsync();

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
                CanBePulled: pullable.Contains(team.Id));
        }).ToList();
    }

    // Reviewers see "Amira K.", not a full name.
    private static string FirstNameAndInitial(string full)
    {
        var parts = full.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "A resident" : parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
    }
}
