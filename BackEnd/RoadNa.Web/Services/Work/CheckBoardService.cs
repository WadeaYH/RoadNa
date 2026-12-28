using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

public sealed record CheckPhoto(string Url, string By, DateTime At, int Id = 0);
public sealed record CheckNote(string Text, string By, DateTime At);
public sealed record SendBackInfo(string By, DateTime At, string Reason, string? Reassessment);

/// <summary>One moment of a job on the check screen. <see cref="Kind"/> is given, sent, back or approved.</summary>
public sealed record CheckStep(string Kind, string Text, DateTime At);

/// <summary>One job on the supervisor's check screen with its evidence. <see cref="Steps"/> is how the job went, oldest first.</summary>
public sealed record CheckItem(
    WorkOrder Order, Report Report, string TeamName, string AreaName,
    IReadOnlyList<CheckPhoto> Before, IReadOnlyList<CheckPhoto> After, IReadOnlyList<CheckNote> Notes,
    SendBackInfo? LastSendBack, int SendBacks, string? ReopenedNote, DateTime? SubmittedAt, DateTime? ApprovedAt,
    IReadOnlyList<CheckStep> Steps)
{
    /// <summary>Everything that happened, newest first: the same lines as on the job page.</summary>
    public required IReadOnlyList<TaskHistoryLine> Past { get; init; }
    /// <summary>The crew wrote "Temporary fix" in the round that is being checked, so not in one that was sent back before.</summary>
    public bool TemporaryFix { get; init; }
    public required string LeaderName { get; init; }
    /// <summary>Empty when the crew leader has no phone number.</summary>
    public required string LeaderPhone { get; init; }
}

/// <summary>What the supervisor asked for. No tab: "To check", or with search words the first tab that has a match.</summary>
public sealed record CheckQuery(string? Tab = null, string? Words = null, int Page = 1);

/// <summary>One page of the open tab (its job status), and how many jobs each tab has.</summary>
public sealed record CheckBoard(string Tab, Paged<CheckItem> Jobs, IReadOnlyDictionary<string, int> Counts)
{
    public IReadOnlyList<CheckItem> Items => Jobs.Items;
    public int Count(string status) => Counts.GetValueOrDefault(status);
}

/// <summary>Everything the "Check completed work" screen shows: jobs waiting for a check, sent back, or approved, a page at a time.</summary>
public interface ICheckBoardService
{
    /// <summary>The jobs of one supervisor's crews; with no supervisor, the jobs of every crew in the city (for people who only look).</summary>
    Task<CheckBoard> GetAsync(int? supervisorId, CheckQuery? query = null);
}

public sealed class CheckBoardService(
    IWorkOrderRepository workOrders,
    IReportRepository reports,
    IRepository<Team> teams,
    IRepository<Area> areas,
    IRepository<AppUser> users,
    IRepository<WorkPhoto> photos,
    IRepository<WorkNote> notes,
    IRepository<WorkCheck> checks,
    IRepository<WorkOrderEvent> workEvents,
    IRepository<DeadlineExtension> extensions,
    IRepository<ReopenRequest> reopened,
    IVisitorReportRepository visitors,
    TimeProvider clock) : ICheckBoardService
{
    private static readonly string[] Tabs = [Statuses.WorkOrderStatus.Checking, Statuses.WorkOrderStatus.SentBack, Statuses.WorkOrderStatus.Approved];

    public async Task<CheckBoard> GetAsync(int? supervisorId, CheckQuery? query = null)
    {
        query ??= new CheckQuery();
        var words = PagedQuery.Words(query.Words);
        var counts = new Dictionary<string, int>();
        foreach (var status in Tabs) counts[status] = await workOrders.CountForCheckAsync(supervisorId, status, words);
        var tab = Tabs.Contains(query.Tab) ? query.Tab!
            : words is null ? Tabs[0] : Tabs.FirstOrDefault(status => counts[status] > 0) ?? Tabs[0];

        var found = await workOrders.PageForCheckAsync(supervisorId, tab, words, query.Page, Paging.Rows);
        var orders = found.Items;
        if (orders.Count == 0) return new CheckBoard(tab, found.With<CheckItem>([]), counts);

        var orderIds = orders.Select(o => o.Id).ToList();
        var reportIds = orders.Select(o => o.ReportId).ToList();
        var reportMap = (await reports.ListAsync(r => reportIds.Contains(r.Id))).ToDictionary(r => r.Id);
        var crews = (await teams.ListAsync()).ToDictionary(t => t.Id);
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        var allPhotos = await photos.ListAsync(p => orderIds.Contains(p.WorkOrderId));
        var allNotes = await notes.ListAsync(n => orderIds.Contains(n.WorkOrderId));
        var allChecks = await checks.ListAsync(c => orderIds.Contains(c.WorkOrderId));
        var events = (await workEvents.ListAsync(e => orderIds.Contains(e.WorkOrderId))).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToLookup(e => e.WorkOrderId);
        var submitted = events.SelectMany(g => g).Where(e => e.Step == Statuses.WorkOrderEventStep.Submitted).ToLookup(e => e.WorkOrderId);
        var moved = (await extensions.ListAsync(e => orderIds.Contains(e.WorkOrderId))).OrderBy(e => e.CreatedAt).ToLookup(e => e.WorkOrderId);

        // The history line stops at 300 characters; the resident's own request holds all of the reason.
        var again = (await reopened.ListAsync(r => r.WorkOrderId != null && orderIds.Contains(r.WorkOrderId.Value))).ToLookup(r => r.WorkOrderId!.Value);

        var peopleIds = allPhotos.Select(p => p.TakenById).Concat(allNotes.Select(n => n.AuthorId)).Concat(allChecks.Select(c => c.SupervisorId))
            .Concat(events.SelectMany(g => g).Where(e => e.ActorId is not null).Select(e => e.ActorId!.Value)).Concat(moved.SelectMany(g => g).Select(e => e.ExtendedById))
            .Concat(orders.Where(o => crews.ContainsKey(o.TeamId)).Select(o => crews[o.TeamId].LeaderId)).Distinct().ToList();
        var accounts = (await users.ListAsync(u => peopleIds.Contains(u.Id))).ToDictionary(u => u.Id);
        var people = accounts.ToDictionary(u => u.Key, u => u.Value.FullName);
        foreach (var (id, name) in await visitors.ListReporterNamesAsync(reportIds)) people.TryAdd(id, name);   // reopened by a resident of another city
        string Name(int? userId) => userId is int id ? people.GetValueOrDefault(id, "A team member") : "System";
        var now = clock.GetUtcNow().UtcDateTime;

        var items = new List<CheckItem>();
        foreach (var order in orders)
        {
            if (!reportMap.TryGetValue(order.ReportId, out var report)) continue;
            var mine = allChecks.Where(c => c.WorkOrderId == order.Id).OrderBy(c => c.CheckedAt).ToList();
            var sentBacks = mine.Where(c => c.Decision == Statuses.WorkCheckDecision.SentBack).ToList();
            var lastBack = sentBacks.LastOrDefault();
            var crew = crews.GetValueOrDefault(order.TeamId);
            var leader = crew is null ? null : accounts.GetValueOrDefault(crew.LeaderId);
            var crewNotes = allNotes.Where(n => n.WorkOrderId == order.Id).OrderBy(n => n.CreatedAt).Select(n => new CheckNote(n.Body, Name(n.AuthorId), n.CreatedAt)).ToList();
            // The rounds end with a check. For an approved job the round is the one before that approval.
            var roundStart = (order.Status == Statuses.WorkOrderStatus.Approved ? mine.SkipLast(1) : mine).LastOrDefault()?.CheckedAt;
            items.Add(new CheckItem(
                order, report, crew?.Name ?? "A crew", report.AreaId is int a ? areaNames.GetValueOrDefault(a, "") : "",
                Before: Photos(Statuses.WorkPhotoKind.Before), After: Photos(Statuses.WorkPhotoKind.After),
                Notes: crewNotes,
                LastSendBack: lastBack is null ? null : new SendBackInfo(Name(lastBack.SupervisorId), lastBack.CheckedAt, lastBack.Reason ?? "", lastBack.AiReassessment),
                SendBacks: sentBacks.Count,
                ReopenedNote: again[order.Id].Select(r => $"Reopened by the resident: {r.Reason}").FirstOrDefault(),
                SubmittedAt: submitted[order.Id].Select(e => (DateTime?)e.CreatedAt).Max(),
                ApprovedAt: mine.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.Approved)?.CheckedAt,
                Steps: Steps())
            {
                Past = JobHistory.Past(JobHistory.Steps(report, events[order.Id], moved[order.Id], mine, Name, now), crewNotes.Select(n => (n.At, n.By, n.Text))),
                TemporaryFix = crewNotes.Any(n => (roundStart is null || n.At > roundStart) && CrewAnswers.SaysTemporary(n.Text)),
                LeaderName = leader?.FullName ?? "", LeaderPhone = leader?.PhoneNumber ?? "",
            });

            List<CheckStep> Steps() =>
                submitted[order.Id].OrderBy(e => e.CreatedAt).Select((e, i) => new CheckStep("sent", i == 0 ? "Sent for a check" : "Fixed again and sent", e.CreatedAt))
                    .Concat(mine.Select(c => c.Decision == Statuses.WorkCheckDecision.Approved
                        ? new CheckStep("approved", $"Approved by {Name(c.SupervisorId)}", c.CheckedAt)
                        : new CheckStep("back", $"Sent back: {c.Reason}", c.CheckedAt)))
                    .Prepend(new CheckStep("given", "Given to the crew", order.CreatedAt))
                    .OrderBy(s => s.At).ToList();

            List<CheckPhoto> Photos(string kind) => allPhotos.Where(p => p.WorkOrderId == order.Id && p.Kind == kind).OrderBy(p => p.TakenAt)
                .Select(p => new CheckPhoto(p.Url, Name(p.TakenById), p.TakenAt, p.Id)).ToList();
        }
        return new CheckBoard(tab, found.With<CheckItem>(items), counts);
    }
}
