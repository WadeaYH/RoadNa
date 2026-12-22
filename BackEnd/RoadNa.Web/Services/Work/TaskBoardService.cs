using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>One job on the crew's list.</summary>
public sealed record TaskCard(WorkOrder Order, Report Report, string AreaName, string? SentBackReason, DateTime? SubmittedAt, DateTime? ApprovedAt, string TeamName);

/// <summary>The crew's task list. <see cref="Todo"/> has the jobs to do, with a sent-back job first.</summary>
public sealed record TaskList(
    string PersonName, string TeamName, string DepartmentName, string CityName, string? Vehicle, string? SupervisorName,
    IReadOnlyList<TaskCard> Todo, IReadOnlyList<TaskCard> Checking, IReadOnlyList<TaskCard> Done)
{
    public int Count(params string[] statuses) => Todo.Concat(Checking).Concat(Done).Count(c => statuses.Contains(c.Order.Status));
}

public sealed record TaskPhoto(string Url, string By, DateTime At, bool IsNew);
public sealed record TaskNote(string Text, string By, DateTime At);
public sealed record TaskHistoryLine(DateTime At, string By, string Text);

/// <summary>Everything the task page shows.</summary>
public sealed record TaskDetail(
    WorkOrder Order, Report Report, string TeamName, string? SupervisorName, string AreaName, string? ReturnedReason,
    IReadOnlyList<string> ReportPhotos, IReadOnlyList<TaskPhoto> Before, IReadOnlyList<TaskPhoto> After,
    IReadOnlyList<TaskNote> Notes, IReadOnlyList<TaskHistoryLine> History, SendBackInfo? LastSendBack,
    DateTime? SubmittedAt, DateTime? ApprovedAt, string? LeaderName = null)
{
    /// <summary>The leader's first name, for "Tell Omar it's ready" on a member's screen.</summary>
    public string LeaderFirstName => LeaderName?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(w => !w.EndsWith('.')) ?? "the team leader";
}

/// <summary>The read side of the crew screens (the actions are in <see cref="IWorkOrderService"/>).</summary>
public interface ITaskBoardService
{
    /// <summary>A crew member's own list. With <paramref name="allCrews"/> (supervisor, manager, super admin) every crew's jobs, to look at.</summary>
    Task<TaskList> GetTasksAsync(int userId, bool allCrews);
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
    IRepository<AppUser> users,
    IRepository<ReportPhoto> reportPhotos,
    IRepository<WorkPhoto> photos,
    IRepository<WorkNote> notes,
    IRepository<WorkCheck> checks,
    IRepository<WorkOrderEvent> workEvents) : ITaskBoardService
{
    private const int RecentApproved = 5;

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

        var cards = await CardsAsync(open.Concat(approved).ToList());
        var todoStatuses = new[] { Statuses.WorkOrderStatus.SentBack, Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.InProgress };
        var todo = cards.Where(c => todoStatuses.Contains(c.Order.Status))
            .OrderBy(c => c.Order.Status == Statuses.WorkOrderStatus.SentBack ? 0 : 1).ThenBy(c => c.Order.QueuePosition).ThenBy(c => c.Order.CreatedAt).ToList();

        var department = team is null ? null : await departments.FindAsync(team.DepartmentId);
        var city = department is null ? null : await municipalities.FindAsync(department.MunicipalityId);
        var vehicle = team?.VehicleId is int vehicleId ? await vehicles.FindAsync(vehicleId) : null;
        var supervisor = team is null ? null : await users.FindAsync(team.SupervisorId);
        return new TaskList(
            person?.FullName ?? "", allCrews ? "All crews" : team?.Name ?? "No crew yet", department?.Name ?? "", city?.Name ?? "",
            vehicle is null ? null : $"{vehicle.Kind} · {vehicle.Plate}", supervisor?.FullName,
            todo, cards.Where(c => c.Order.Status == Statuses.WorkOrderStatus.Checking).ToList(), cards.Where(c => c.Order.Status == Statuses.WorkOrderStatus.Approved).ToList());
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
        var crewNotes = (await notes.ListAsync(n => n.WorkOrderId == orderId)).OrderBy(n => n.CreatedAt).ToList();
        var crewPhotos = (await photos.ListAsync(p => p.WorkOrderId == orderId)).OrderBy(p => p.TakenAt).ToList();

        var peopleIds = crewPhotos.Select(p => p.TakenById).Concat(crewNotes.Select(n => n.AuthorId)).Concat(allChecks.Select(c => c.SupervisorId))
            .Concat(events.Where(e => e.ActorId is not null).Select(e => e.ActorId!.Value)).Append(team.SupervisorId).Append(team.LeaderId).Distinct().ToList();
        var people = (await users.ListAsync(u => peopleIds.Contains(u.Id))).ToDictionary(u => u.Id, u => u.FullName);
        string Name(int? id) => id is int key ? people.GetValueOrDefault(key, "A team member") : "System";

        var lastBack = allChecks.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.SentBack);
        var area = report.AreaId is int areaId ? (await areas.FindAsync(areaId))?.Name ?? "" : "";
        // After a send-back the "after" photo must be a new one: only photos taken after the last check count.
        TaskPhoto Photo(WorkPhoto p) => new(p.Url, Name(p.TakenById), p.TakenAt, lastCheck is null || p.TakenAt > lastCheck.CheckedAt);

        var history = new List<TaskHistoryLine> { new(report.CreatedAt, "System", $"Report {report.Reference} received.") };
        history.AddRange(events.Select(e => new TaskHistoryLine(e.CreatedAt, Name(e.ActorId), StepText(e))));
        history.AddRange(allChecks.Select(c => new TaskHistoryLine(c.CheckedAt, Name(c.SupervisorId),
            c.Decision == Statuses.WorkCheckDecision.Approved ? "Approved. Report closed and archived." : $"Sent back for rework: {c.Reason}")));

        return new TaskDetail(
            order, report, team.Name, people.GetValueOrDefault(team.SupervisorId), area,
            ReturnedReason: events.LastOrDefault(e => e.Step == Statuses.WorkOrderEventStep.Returned)?.Note,
            ReportPhotos: (await reportPhotos.ListAsync(p => p.ReportId == report.Id)).OrderBy(p => p.Id).Select(p => p.Url).ToList(),
            Before: crewPhotos.Where(p => p.Kind == Statuses.WorkPhotoKind.Before).Select(Photo).ToList(),
            After: crewPhotos.Where(p => p.Kind == Statuses.WorkPhotoKind.After).Select(Photo).ToList(),
            Notes: crewNotes.Select(n => new TaskNote(n.Body, Name(n.AuthorId), n.CreatedAt)).ToList(),
            History: history.OrderBy(h => h.At).ToList(),
            LastSendBack: lastBack is null ? null : new SendBackInfo(Name(lastBack.SupervisorId), lastBack.CheckedAt, lastBack.Reason ?? "", lastBack.AiReassessment),
            SubmittedAt: events.LastOrDefault(e => e.Step == Statuses.WorkOrderEventStep.Submitted)?.CreatedAt,
            ApprovedAt: allChecks.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.Approved)?.CheckedAt,
            LeaderName: people.GetValueOrDefault(team.LeaderId));
    }

    // Cards for a set of jobs, with their reports, areas and the newest send-back reason.
    private async Task<List<TaskCard>> CardsAsync(List<WorkOrder> orders)
    {
        if (orders.Count == 0) return [];
        var orderIds = orders.Select(o => o.Id).ToList();
        var reportIds = orders.Select(o => o.ReportId).ToList();
        var reportMap = (await reports.ListAsync(r => reportIds.Contains(r.Id))).ToDictionary(r => r.Id);
        var areaNames = (await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name);
        var teamNames = (await teams.ListAsync()).ToDictionary(t => t.Id, t => t.Name);
        var allChecks = await checks.ListAsync(c => orderIds.Contains(c.WorkOrderId));
        var submitted = (await workEvents.ListAsync(e => orderIds.Contains(e.WorkOrderId) && e.Step == Statuses.WorkOrderEventStep.Submitted)).ToLookup(e => e.WorkOrderId);

        var cards = new List<TaskCard>();
        foreach (var order in orders)
        {
            if (!reportMap.TryGetValue(order.ReportId, out var report)) continue;
            var mine = allChecks.Where(c => c.WorkOrderId == order.Id).OrderBy(c => c.CheckedAt).ToList();
            var lastBack = mine.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.SentBack);
            cards.Add(new TaskCard(order, report, report.AreaId is int a ? areaNames.GetValueOrDefault(a, "") : "",
                order.Status == Statuses.WorkOrderStatus.SentBack ? lastBack?.Reason : null,
                submitted[order.Id].Select(e => (DateTime?)e.CreatedAt).Max(),
                mine.LastOrDefault(c => c.Decision == Statuses.WorkCheckDecision.Approved)?.CheckedAt,
                teamNames.GetValueOrDefault(order.TeamId, "A crew")));
        }
        return cards;
    }

    private static string StepText(WorkOrderEvent e) => e.Step switch
    {
        Statuses.WorkOrderEventStep.Assigned => "Assigned to the crew.",
        Statuses.WorkOrderEventStep.Reassigned => string.IsNullOrWhiteSpace(e.Note) ? "Assigned again." : e.Note,
        Statuses.WorkOrderEventStep.OnWay => "On the way.",
        Statuses.WorkOrderEventStep.Arrived => "Arrived on site.",
        Statuses.WorkOrderEventStep.InProgress => "Started work.",
        Statuses.WorkOrderEventStep.Submitted => string.IsNullOrWhiteSpace(e.Note) ? "Submitted the work for checking." : e.Note,
        Statuses.WorkOrderEventStep.Returned => $"Returned to the reviewer: {e.Note}",
        _ => e.Step,
    };
}
