using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

public interface IWorkOrderRepository : IRepository<WorkOrder>
{
    /// <summary>The order a team is working on for this report, or null. A report has at most one (the database enforces it).</summary>
    Task<WorkOrder?> FindOpenForReportAsync(int reportId);
    /// <summary>A team's open orders in route order (the queue position is the order of stops).</summary>
    Task<List<WorkOrder>> ListOpenForTeamAsync(int teamId);
    Task<List<WorkOrder>> ListByStatusAsync(string status);
    /// <summary>Jobs of a department's crews that are on the way or just arrived (work has not started) and are not critical: an emergency may take their crew, unless it already has an emergency ahead.</summary>
    Task<List<WorkOrder>> ListPullableAsync(int departmentId);
    /// <summary>The orders in one status that belong to a supervisor's crews (the supervisor's "to check" list), oldest first.</summary>
    Task<List<WorkOrder>> ListByStatusForSupervisorAsync(int supervisorId, string status);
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

    public async Task<string> NextCodeAsync(int year)
    {
        var prefix = $"WO-{year}-";
        var last = await Set.IgnoreQueryFilters().Where(w => w.Code.StartsWith(prefix))
            .OrderByDescending(w => w.Code).Select(w => w.Code).FirstOrDefaultAsync();
        var next = last is not null && int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{next:0000}";
    }
}
