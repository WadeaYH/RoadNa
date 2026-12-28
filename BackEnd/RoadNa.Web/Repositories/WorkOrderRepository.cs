using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>Whose jobs a list has: one crew's, those of a department's crews, or (both empty) every crew's.</summary>
public readonly record struct JobScope(int? TeamId = null, int? DepartmentId = null);

public sealed record ClosedCrewCheck(string Code, string Title, string Crew);

public interface IWorkOrderRepository : IRepository<WorkOrder>
{
    /// <summary>The order a team is working on for this report, or null. A report has at most one (the database enforces it).</summary>
    Task<WorkOrder?> FindOpenForReportAsync(int reportId);
    /// <summary>A team's open orders in route order (the queue position is the order of stops).</summary>
    Task<List<WorkOrder>> ListOpenForTeamAsync(int teamId);
    Task<List<WorkOrder>> ListByStatusAsync(string status);
    /// <summary>The deadline each of these jobs has now: its newest extension, or its own.</summary>
    Task<Dictionary<int, DateTime>> ListDeadlinesAsync(IReadOnlyCollection<int> orderIds);
    /// <summary>Open jobs that passed their deadline and whose supervisor was not told since, each with its report and crew.</summary>
    Task<List<WorkOrder>> ListNewlyLateAsync(DateTime now);
    /// <summary>One page of the city's jobs in these statuses, optionally of one crew. Sent-back jobs come first, then the crews' own order, or newest first.</summary>
    Task<Paged<WorkOrder>> PageByStatusAsync(IReadOnlyCollection<string> statuses, JobScope only, bool newestFirst, int page, int size);
    /// <summary>How many of those jobs are past their deadline, and how many crews have one.</summary>
    Task<(int Late, int Crews)> CountLateAndCrewsAsync(IReadOnlyCollection<string> statuses, JobScope only, DateTime now);
    /// <summary>Jobs of a department's crews that are on the way or just arrived (work has not started) and are not critical: an emergency may take their crew, unless it already has an emergency ahead.</summary>
    Task<List<WorkOrder>> ListPullableAsync(int departmentId);
    /// <summary>The orders in one status that belong to a supervisor's crews (the supervisor's "to check" list), oldest first.</summary>
    Task<List<WorkOrder>> ListByStatusForSupervisorAsync(int supervisorId, string status);
    /// <summary>The jobs of closed crews that wait for this supervisor's check, oldest first. Nobody else can check them: a closed crew gets no new supervisor.</summary>
    Task<List<ClosedCrewCheck>> ListChecksOfClosedCrewsAsync(int supervisorId);
    /// <summary>
    /// One page of the check screen's jobs in one status, of a supervisor's crews or (no supervisor) of every crew. Approved jobs come
    /// newest approval first, the others oldest first. The words look in the report's number and title.
    /// </summary>
    Task<Paged<WorkOrder>> PageForCheckAsync(int? supervisorId, string status, string? words, int page, int size);
    Task<int> CountForCheckAsync(int? supervisorId, string status, string? words);
    /// <summary>The next free code for a year, for example WO-2026-0119. Looks at every city.</summary>
    Task<string> NextCodeAsync(int year);
}

public sealed class WorkOrderRepository(ApplicationDbContext db) : Repository<WorkOrder>(db), IWorkOrderRepository
{
    public Task<WorkOrder?> FindOpenForReportAsync(int reportId) =>
        Set.FirstOrDefaultAsync(w => w.ReportId == reportId && Statuses.OpenWorkOrderStatuses.Contains(w.Status));

    public Task<List<WorkOrder>> ListOpenForTeamAsync(int teamId) =>
        Set.Where(w => w.TeamId == teamId && Statuses.OpenWorkOrderStatuses.Contains(w.Status))
            .OrderBy(w => w.QueuePosition).ThenBy(w => w.CreatedAt).ToListAsync();

    public Task<List<WorkOrder>> ListByStatusAsync(string status) =>
        Set.Where(w => w.Status == status).OrderBy(w => w.DueAt).ToListAsync();

    public Task<Dictionary<int, DateTime>> ListDeadlinesAsync(IReadOnlyCollection<int> orderIds) =>
        Db.WorkOrderDue.Where(d => orderIds.Contains(d.WorkOrderId)).ToDictionaryAsync(d => d.WorkOrderId, d => d.DueAt);

    public Task<List<WorkOrder>> ListNewlyLateAsync(DateTime now) =>
        Set.Include(w => w.Report).Include(w => w.Team)
            .Where(w => Statuses.OpenWorkOrderStatuses.Contains(w.Status)
                && Db.WorkOrderDue.Any(d => d.WorkOrderId == w.Id && d.DueAt < now && (w.LateToldAt == null || w.LateToldAt < d.DueAt)))
            .OrderBy(w => w.Id).ToListAsync();

    public Task<Paged<WorkOrder>> PageByStatusAsync(IReadOnlyCollection<string> statuses, JobScope only, bool newestFirst, int page, int size)
    {
        var jobs = InStatuses(statuses, only);
        var ordered = newestFirst
            ? jobs.OrderByDescending(w => w.CreatedAt).ThenByDescending(w => w.Id)
            : jobs.OrderBy(w => w.Status == Statuses.WorkOrderStatus.SentBack ? 0 : 1).ThenBy(w => w.QueuePosition).ThenBy(w => w.CreatedAt).ThenBy(w => w.Id);
        return ordered.ToPagedAsync(page, size);
    }

    public async Task<(int Late, int Crews)> CountLateAndCrewsAsync(IReadOnlyCollection<string> statuses, JobScope only, DateTime now)
    {
        var jobs = InStatuses(statuses, only);
        return (await jobs.CountAsync(w => Db.WorkOrderDue.Any(d => d.WorkOrderId == w.Id && d.DueAt < now)), await jobs.Select(w => w.TeamId).Distinct().CountAsync());
    }

    private IQueryable<WorkOrder> InStatuses(IReadOnlyCollection<string> statuses, JobScope only)
    {
        var jobs = Set.Where(w => statuses.Contains(w.Status));
        if (only.TeamId is int team) jobs = jobs.Where(w => w.TeamId == team);
        if (only.DepartmentId is int department) jobs = jobs.Where(w => Db.Teams.Any(t => t.Id == w.TeamId && t.DepartmentId == department));
        return jobs;
    }

    public Task<List<WorkOrder>> ListPullableAsync(int departmentId)
    {
        var emergencies = Set.Where(CrewRules.IsEmergencyAhead);
        return Set.Include(w => w.Report).Where(w => (w.Status == Statuses.WorkOrderStatus.OnWay || w.Status == Statuses.WorkOrderStatus.Arrived)
                       && w.Report.Priority != Statuses.ReportPriority.Critical
                       && !emergencies.Any(e => e.TeamId == w.TeamId)
                       && Db.Teams.Any(t => t.Id == w.TeamId && t.DepartmentId == departmentId)).ToListAsync();
    }

    public Task<List<WorkOrder>> ListByStatusForSupervisorAsync(int supervisorId, string status) =>
        Set.Where(w => w.Status == status && Db.Teams.Any(t => t.Id == w.TeamId && t.SupervisorId == supervisorId))
            .OrderBy(w => w.CreatedAt).ToListAsync();

    public async Task<List<ClosedCrewCheck>> ListChecksOfClosedCrewsAsync(int supervisorId) =>
        (await (from w in Set
                join t in Db.Teams on w.TeamId equals t.Id
                join r in Db.Reports on w.ReportId equals r.Id
                where w.Status == Statuses.WorkOrderStatus.Checking && t.SupervisorId == supervisorId && t.ClosedAt != null
                orderby w.CreatedAt, w.Id
                select new { w.Code, r.Title, t.Name }).ToListAsync())
        .Select(x => new ClosedCrewCheck(x.Code, x.Title, x.Name)).ToList();

    public Task<Paged<WorkOrder>> PageForCheckAsync(int? supervisorId, string status, string? words, int page, int size)
    {
        var jobs = ToCheck(supervisorId, status, words);
        var ordered = status == Statuses.WorkOrderStatus.Approved
            ? jobs.OrderByDescending(w => Db.WorkChecks.Where(c => c.WorkOrderId == w.Id && c.Decision == Statuses.WorkCheckDecision.Approved).Max(c => (DateTime?)c.CheckedAt))
                .ThenByDescending(w => w.Id)
            : jobs.OrderBy(w => w.CreatedAt).ThenBy(w => w.Id);
        return ordered.ToPagedAsync(page, size);
    }

    public Task<int> CountForCheckAsync(int? supervisorId, string status, string? words) => ToCheck(supervisorId, status, words).CountAsync();

    private IQueryable<WorkOrder> ToCheck(int? supervisorId, string status, string? words)
    {
        var jobs = Set.Where(w => w.Status == status);
        if (supervisorId is int id) jobs = jobs.Where(w => Db.Teams.Any(t => t.Id == w.TeamId && t.SupervisorId == id));
        if (words is not null)
            jobs = jobs.WhereFound(words, w => Db.Reports.Any(r => r.Id == w.ReportId && r.Reference.Contains(words)),
                part => w => Db.Reports.Any(r => r.Id == w.ReportId && NameSearch.Folded(r.Title).Contains(part)));
        return jobs;
    }

    public async Task<string> NextCodeAsync(int year)
    {
        var prefix = $"WO-{year}-";
        var last = await Set.IgnoreQueryFilters().Where(w => w.Code.StartsWith(prefix))
            .OrderByDescending(w => w.Code).Select(w => w.Code).FirstOrDefaultAsync();
        var next = last is not null && int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{next:0000}";
    }
}
