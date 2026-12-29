using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>One job on the crew's list. <see cref="Photo"/> is the resident's first photo, <see cref="StepAt"/> when the job got to the step it is on.</summary>
public sealed record TaskCard(
    WorkOrder Order, Report Report, string AreaName, string? SentBackReason, DateTime? SubmittedAt, DateTime? ApprovedAt, string TeamName,
    string? Photo = null, DateTime? StepAt = null, bool HasBefore = false, bool HasNewAfter = false, bool Reworked = false, string Category = "")
{
    /// <summary>The deadline now, with any extra time that was given (<c>Order.DueAt</c> is the first one).</summary>
    public required DateTime DueAt { get; init; }
    /// <summary>Its number in the crew's order and why. Null for a job that is handed in or closed.</summary>
    public CrewTurn? Turn { get; init; }
    /// <summary>What is there, and the care words. Null for a job that is handed in or closed.</summary>
    public JobAbout? About { get; init; }
}

/// <summary>The crew's task list. <see cref="Todo"/> has the jobs to do, in the order of <see cref="CrewOrder"/>.</summary>
public sealed record TaskList(
    string PersonName, string TeamName, string DepartmentName, string CityName, string? Vehicle, string? SupervisorName,
    IReadOnlyList<TaskCard> Todo, IReadOnlyList<TaskCard> Checking, IReadOnlyList<TaskCard> Done, int DoneToday = 0)
{
    /// <summary>The one job to do now: number 1.</summary>
    public TaskCard? Focus => Todo.FirstOrDefault();
    /// <summary>The jobs after <see cref="Focus"/>, from number 2.</summary>
    public IReadOnlyList<TaskCard> After => Todo.Skip(1).ToList();

    public int Count(params string[] statuses) => Todo.Concat(Checking).Concat(Done).Count(c => statuses.Contains(c.Order.Status));
}

/// <summary>
/// Every crew's jobs for the staff who only look: one page of the jobs to do and one of those waiting for a check.
/// <see cref="Late"/> and <see cref="Crews"/> count all the jobs to do; <see cref="Only"/> is the name of the one crew or department that is shown.
/// </summary>
public sealed record StaffTaskList(string? Only, Paged<TaskCard> Todo, Paged<TaskCard> Checking, IReadOnlyList<TaskCard> Done, int Late, int Crews);

/// <param name="Stays">Why this photo can never be removed, or null.</param>
public sealed record TaskPhoto(string Url, string By, DateTime At, bool IsNew, int Id = 0, int TakenById = 0, string? Stays = null, bool OnHomePage = false);
public sealed record TaskNote(string Text, string By, DateTime At);
public sealed record TaskHistoryLine(DateTime At, string By, string Text);

/// <summary>Everything the task page shows.</summary>
public sealed record TaskDetail(
    WorkOrder Order, Report Report, string TeamName, string? SupervisorName, string AreaName, string? ReturnedReason,
    IReadOnlyList<string> ReportPhotos, IReadOnlyList<TaskPhoto> Before, IReadOnlyList<TaskPhoto> After,
    IReadOnlyList<TaskNote> Notes, IReadOnlyList<TaskHistoryLine> History, SendBackInfo? LastSendBack,
    DateTime? SubmittedAt, DateTime? ApprovedAt, string? LeaderName = null, string? SupervisorPhone = null, string Category = "", int? SupervisorId = null)
{
    /// <summary>The deadline now, with any extra time that was given (<c>Order.DueAt</c> is the first one).</summary>
    public required DateTime DueAt { get; init; }
    /// <summary>When the job got to each step (see Statuses.WorkOrderEventStep), the newest time of each.</summary>
    public required IReadOnlyDictionary<string, DateTime> StepAt { get; init; }
    /// <summary>What is there, and the care words. Null when the crew has nothing more to do here.</summary>
    public JobAbout? About { get; init; }
    /// <summary>Its number in the crew's order and why. Null as above.</summary>
    public CrewTurn? Turn { get; init; }

    /// <summary>The leader's first name, for "Tell Omar it's ready" on a member's screen.</summary>
    public string LeaderFirstName => LeaderName?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(w => !w.EndsWith('.')) ?? "the team leader";
}

/// <summary>The read side of the crew screens (the actions are in <see cref="IWorkOrderService"/>).</summary>
public interface ITaskBoardService
{
    /// <summary>A crew member's own list. With <paramref name="allCrews"/> (supervisor, manager, super admin) every crew's jobs.</summary>
    Task<TaskList> GetTasksAsync(int userId, bool allCrews);
    /// <summary>The staff table. <paramref name="onlyTeam"/> narrows it to one crew (the top-bar search), <paramref name="onlyDepartment"/> to the crews of one department (the dashboard).</summary>
    Task<StaffTaskList> GetStaffTasksAsync(int? onlyTeam, int page, int checkingPage, int? onlyDepartment = null);
    /// <summary>One job, or null when it does not exist or belongs to another crew (unless <paramref name="allCrews"/>).</summary>
    Task<TaskDetail?> GetTaskAsync(int orderId, int userId, bool allCrews);
}

public sealed class TaskBoardService(
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IReportRepository reports,
    IRepository<Department> departments,
    IRepository<Municipality> municipalities,
    IRepository<Vehicle> vehicles,
    IRepository<Area> areas,
    IRepository<Category> categories,
    IRepository<AppUser> users,
    IVisitorReportRepository visitors,
    IRepository<ReportPhoto> reportPhotos,
    IRepository<WorkPhoto> photos,
    IRepository<WorkNote> notes,
    IRepository<WorkCheck> checks,
    IRepository<WorkOrderEvent> workEvents,
    IRepository<DeadlineExtension> extensions,
    ITrendRepository trends,
    ICrewOrderService crewOrder,
    AiCards.IJobLineService lines,
    TimeProvider clock) : ITaskBoardService
{
    private const int RecentApproved = 5;

    public async Task<StaffTaskList> GetStaffTasksAsync(int? onlyTeam, int page, int checkingPage, int? onlyDepartment = null)
    {
        // Read through the city filter, so another city's crew or department is never found and nothing is narrowed
        var crew = onlyTeam is int wanted ? await teams.FindAsync(wanted) : null;
        var department = crew is null && onlyDepartment is int asked ? await departments.FindAsync(asked) : null;
        var only = new JobScope(crew?.Id, department?.Id);
        var turns = await crewOrder.GetAsync(crew is not null ? [crew.Id]
            : department is not null ? (await teams.ListAsync(t => t.DepartmentId == department.Id)).Select(t => t.Id).ToList() : null);
        // The order is a rule in code, so the page is cut from the numbers of the open jobs, and only that page is read.
        var todo = Paging.Of(turns.Ids, page, Paging.Rows);
        var shown = todo.Items.ToList();
        var todoCards = turns.InOrder(await CardsAsync(await workOrders.ListAsync(w => shown.Contains(w.Id)), turns), c => c.Order.Id);
        var checking = await workOrders.PageNewestAsync(Statuses.WorkOrderStatus.Checking, only, checkingPage, Paging.Cards);
        var approved = await workOrders.PageNewestAsync(Statuses.WorkOrderStatus.Approved, only, 1, RecentApproved);
        var (late, crews) = await workOrders.CountLateAndCrewsAsync(Statuses.TodoWorkOrderStatuses, only, clock.GetUtcNow().UtcDateTime);
        return new StaffTaskList(crew?.Name ?? department?.Name, todo.With(todoCards), checking.With(await CardsAsync(checking.Items.ToList())),
            await CardsAsync(approved.Items.ToList()), late, crews);
    }

    public async Task<TaskList> GetTasksAsync(int userId, bool allCrews)
    {
        var person = await users.FindAsync(userId);
        var team = allCrews ? null : await teams.FindForMemberAsync(userId);

        List<WorkOrder> open, approved;
        if (allCrews)
        {
            open = await workOrders.ListAsync(w => Statuses.OpenWorkOrderStatuses.Contains(w.Status));
            approved = await workOrders.ListByStatusAsync(Statuses.WorkOrderStatus.Approved);
        }
        else
        {
            open = team is null ? [] : await workOrders.ListOpenForTeamAsync(team.Id);
            approved = team is null ? [] : await workOrders.ListAsync(w => w.TeamId == team.Id && w.Status == Statuses.WorkOrderStatus.Approved);
        }
        approved = approved.OrderByDescending(w => w.Id).Take(RecentApproved).ToList();

        var turns = await crewOrder.GetAsync(allCrews ? null : team is null ? [] : [team.Id]);
        var cards = await CardsAsync(open.Concat(approved).ToList(), turns);
        var todo = turns.InOrder(cards.Where(c => Statuses.TodoWorkOrderStatuses.Contains(c.Order.Status)), c => c.Order.Id);

        var department = team is null ? null : await departments.FindAsync(team.DepartmentId);
        var city = department is null ? null : await municipalities.FindAsync(department.MunicipalityId);
        var vehicle = team?.VehicleId is int vehicleId ? await vehicles.FindAsync(vehicleId) : null;
        var supervisor = team is null ? null : await users.FindAsync(team.SupervisorId);
        // The same count as "Crews today" on the dashboard: jobs handed in since midnight in Jordan.
        var today = (await trends.ListCrewDoneAsync(AmmanTime.DayStart(clock.GetUtcNow().UtcDateTime))).Where(d => allCrews || d.TeamId == team?.Id).Sum(d => d.Done);
        return new TaskList(
            person?.FullName ?? "", allCrews ? "All crews" : team?.Name ?? "No crew yet", department?.Name ?? "", city?.Name ?? "",
            vehicle is null ? null : $"{vehicle.Kind} · {vehicle.Plate}", supervisor?.FullName,
            todo, cards.Where(c => c.Order.Status == Statuses.WorkOrderStatus.Checking).ToList(), cards.Where(c => c.Order.Status == Statuses.WorkOrderStatus.Approved).ToList(), today);
    }

    public async Task<TaskDetail?> GetTaskAsync(int orderId, int userId, bool allCrews)
    {
        var order = await workOrders.FindAsync(orderId);
        if (order is null) return null;
        var team = await teams.FindAsync(order.TeamId);
        if (team is null) return null;
        if (!allCrews)
        {
            var mine = await teams.FindForMemberAsync(userId);
            if (mine is null || mine.Id != team.Id) return null;
        }
        var report = await reports.GetWithDetailsAsync(order.ReportId);
        if (report is null) return null;

        var allChecks = (await checks.ListAsync(c => c.WorkOrderId == orderId)).OrderBy(c => c.CheckedAt).ToList();
        var lastCheck = allChecks.LastOrDefault();
        var events = (await workEvents.ListAsync(e => e.WorkOrderId == orderId)).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToList();
        var moved = (await extensions.ListAsync(e => e.WorkOrderId == orderId)).OrderBy(e => e.CreatedAt).ToList();
        var crewNotes = (await notes.ListAsync(n => n.WorkOrderId == orderId)).OrderBy(n => n.CreatedAt).ToList();
        var crewPhotos = (await photos.ListAsync(p => p.WorkOrderId == orderId)).OrderBy(p => p.TakenAt).ToList();

        var peopleIds = crewPhotos.Select(p => p.TakenById).Concat(crewNotes.Select(n => n.AuthorId)).Concat(allChecks.Select(c => c.SupervisorId))
            .Concat(events.Where(e => e.ActorId is not null).Select(e => e.ActorId!.Value)).Concat(moved.Select(e => e.ExtendedById)).Append(team.SupervisorId).Append(team.LeaderId).Distinct().ToList();
        var accounts = await users.ListAsync(u => peopleIds.Contains(u.Id));
        var people = accounts.ToDictionary(u => u.Id, u => u.FullName);
        foreach (var (id, name) in await visitors.ListReporterNamesAsync([report.Id])) people.TryAdd(id, name);   // reopened by a resident of another city
        string Name(int? id) => id is int key ? people.GetValueOrDefault(key, "A team member") : "System";

        var lastBack = allChecks.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.SentBack);
        var area = report.AreaId is int areaId ? (await areas.FindAsync(areaId))?.Name ?? "" : "";
        // After a send-back the "after" photo must be a new one: only photos taken after the last check count.
        var started = CrewPhotoRules.StartedAt(events);
        TaskPhoto Photo(WorkPhoto p) => new(p.Url, Name(p.TakenById), p.TakenAt, lastCheck is null || p.TakenAt > lastCheck.CheckedAt,
            p.Id, p.TakenById, CrewPhotoRules.WhyItStays(p, crewPhotos, started, lastCheck?.CheckedAt), p.PublicAt is not null);

        return new TaskDetail(
            order, report, team.Name, people.GetValueOrDefault(team.SupervisorId), area,
            ReturnedReason: events.LastOrDefault(e => e.Step == Statuses.WorkOrderEventStep.Returned)?.Note,
            ReportPhotos: (await reportPhotos.ListAsync(p => p.ReportId == report.Id)).OrderBy(p => p.Id).Select(p => p.Url).ToList(),
            Before: crewPhotos.Where(p => p.Kind == Statuses.WorkPhotoKind.Before).Select(Photo).ToList(),
            After: crewPhotos.Where(p => p.Kind == Statuses.WorkPhotoKind.After).Select(Photo).ToList(),
            Notes: crewNotes.Select(n => new TaskNote(n.Body, Name(n.AuthorId), n.CreatedAt)).ToList(),
            History: JobHistory.Steps(report, events, moved, allChecks, Name, clock.GetUtcNow().UtcDateTime),
            LastSendBack: lastBack is null ? null : new SendBackInfo(Name(lastBack.SupervisorId), lastBack.CheckedAt, lastBack.Reason ?? "", lastBack.AiReassessment),
            SubmittedAt: events.LastOrDefault(e => e.Step == Statuses.WorkOrderEventStep.Submitted)?.CreatedAt,
            ApprovedAt: allChecks.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.Approved)?.CheckedAt,
            LeaderName: people.GetValueOrDefault(team.LeaderId),
            SupervisorPhone: accounts.FirstOrDefault(u => u.Id == team.SupervisorId)?.PhoneNumber,
            Category: (await categories.FindAsync(report.CategoryId))?.Name ?? "", SupervisorId: team.SupervisorId)
        {
            DueAt = moved.LastOrDefault()?.NewDueAt ?? order.DueAt,
            StepAt = events.GroupBy(e => e.Step).ToDictionary(g => g.Key, g => g.Max(e => e.CreatedAt)),
            About = Statuses.TodoWorkOrderStatuses.Contains(order.Status) ? (await lines.ListAsync([report])).GetValueOrDefault(report.Id) : null,
            Turn = (await crewOrder.GetAsync([team.Id])).Of(order.Id),
        };
    }

    // Cards for a set of jobs, with their reports, areas and the newest send-back reason.
    private async Task<List<TaskCard>> CardsAsync(List<WorkOrder> orders, CrewTurns? turns = null)
    {
        if (orders.Count == 0) return [];
        var orderIds = orders.Select(o => o.Id).ToList();
        var reportIds = orders.Select(o => o.ReportId).ToList();
        var reportMap = (await reports.ListAsync(r => reportIds.Contains(r.Id))).ToDictionary(r => r.Id);
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        var kinds = (await categories.ListAsync()).ToDictionary(k => k.Id, k => k.Name);
        var teamNames = (await teams.ListAsync()).ToDictionary(t => t.Id, t => t.Name);
        var allChecks = await checks.ListAsync(c => orderIds.Contains(c.WorkOrderId));
        var events = (await workEvents.ListAsync(e => orderIds.Contains(e.WorkOrderId))).ToLookup(e => e.WorkOrderId);
        var taken = (await photos.ListAsync(p => orderIds.Contains(p.WorkOrderId))).ToLookup(p => p.WorkOrderId);
        var sent = (await reportPhotos.ListAsync(p => reportIds.Contains(p.ReportId))).OrderBy(p => p.Id).ToLookup(p => p.ReportId);

        var due = await workOrders.ListDeadlinesAsync(orderIds);
        var about = await lines.ListAsync(orders.Where(o => Statuses.TodoWorkOrderStatuses.Contains(o.Status) && reportMap.ContainsKey(o.ReportId)).Select(o => reportMap[o.ReportId]).DistinctBy(r => r.Id).ToList());

        var cards = new List<TaskCard>();
        foreach (var order in orders)
        {
            if (!reportMap.TryGetValue(order.ReportId, out var report)) continue;
            var mine = allChecks.Where(c => c.WorkOrderId == order.Id).OrderBy(c => c.CheckedAt).ToList();
            var lastBack = mine.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.SentBack);
            cards.Add(new TaskCard(order, report, report.AreaId is int a ? areaNames.GetValueOrDefault(a, "") : "",
                order.Status == Statuses.WorkOrderStatus.SentBack ? lastBack?.Reason : null,
                events[order.Id].Where(e => e.Step == Statuses.WorkOrderEventStep.Submitted).Select(e => (DateTime?)e.CreatedAt).Max(),
                mine.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.Approved)?.CheckedAt,
                teamNames.GetValueOrDefault(order.TeamId, "A crew"),
                Photo: sent[order.ReportId].FirstOrDefault()?.Url,
                StepAt: events[order.Id].Where(e => e.Step == order.Status).Select(e => (DateTime?)e.CreatedAt).Max(),
                HasBefore: taken[order.Id].Any(p => p.Kind == Statuses.WorkPhotoKind.Before),
                HasNewAfter: taken[order.Id].Any(p => p.Kind == Statuses.WorkPhotoKind.After && (mine.Count == 0 || p.TakenAt > mine[^1].CheckedAt)),
                Reworked: lastBack is not null,
                Category: kinds.GetValueOrDefault(report.CategoryId, "")) { DueAt = due.GetValueOrDefault(order.Id, order.DueAt), Turn = turns?.Of(order.Id), About = Statuses.TodoWorkOrderStatuses.Contains(order.Status) ? about.GetValueOrDefault(order.ReportId) : null });
        }
        return cards;
    }
}
