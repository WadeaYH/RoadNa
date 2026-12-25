using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>The crew of a finished repair, as far as reopening the report needs it. <see cref="SupervisorWorks"/>: that person can still check.</summary>
public sealed record RepairCrew(string Name, int SupervisorId, bool Closed, bool SupervisorWorks);

/// <summary>
/// The few things a report needs from the other side when a resident reports in a city that is not their own.
/// The city filter hides them, so it is switched off here on purpose, one small read at a time. Each read gives back
/// only what is named, never an account. Works the same for a report in the resident's own city.
/// </summary>
public interface IVisitorReportRepository
{
    /// <summary>The areas of the city that gets the report, to find the nearest one.</summary>
    Task<List<Area>> ListAreasAsync(int municipalityId);
    /// <summary>Who must hear about a new report in that city.</summary>
    Task<List<int>> ListReviewerIdsAsync(int municipalityId);
    /// <summary>The crew that did the repair, or null when it does not exist.</summary>
    Task<RepairCrew?> GetCrewAsync(int teamId);
    /// <summary>The hours that city has to answer, or null when it set none.</summary>
    Task<int?> GetRespondHoursAsync(int municipalityId, string priority);
    /// <summary>The names of the people who sent these reports, by person. Only for reports the viewer can see: that part keeps the city filter.</summary>
    Task<Dictionary<int, string>> ListReporterNamesAsync(IReadOnlyCollection<int> reportIds);
    /// <summary>Which of these people work for a city. No name is given.</summary>
    Task<HashSet<int>> ListStaffAsync(IReadOnlyCollection<int> userIds);
}

public sealed class VisitorReportRepository(ApplicationDbContext db) : IVisitorReportRepository
{
    public Task<List<Area>> ListAreasAsync(int municipalityId) =>
        db.Areas.IgnoreQueryFilters().AsNoTracking().Where(a => a.MunicipalityId == municipalityId).ToListAsync();

    public Task<List<int>> ListReviewerIdsAsync(int municipalityId) =>
        db.AppUsers.IgnoreQueryFilters().Where(u => u.MunicipalityId == municipalityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive)
            .OrderBy(u => u.Id).Select(u => u.Id).ToListAsync();

    public Task<RepairCrew?> GetCrewAsync(int teamId) =>
        db.Teams.IgnoreQueryFilters().Where(t => t.Id == teamId)
            .Select(t => new RepairCrew(t.Name, t.SupervisorId, t.ClosedAt != null, t.Supervisor.IsActive && t.Supervisor.Role == Statuses.AppUserRole.Supervisor))
            .FirstOrDefaultAsync();

    public Task<int?> GetRespondHoursAsync(int municipalityId, string priority) =>
        db.SlaTargets.IgnoreQueryFilters().Where(t => t.MunicipalityId == municipalityId && t.Priority == priority)
            .Select(t => (int?)t.RespondHours).FirstOrDefaultAsync();

    public async Task<Dictionary<int, string>> ListReporterNamesAsync(IReadOnlyCollection<int> reportIds)
    {
        if (reportIds.Count == 0) return [];
        // Two reads, because switching the filter off counts for a whole query: the reports stay filtered.
        var reporters = await db.Reports.Where(r => reportIds.Contains(r.Id)).Select(r => r.ReporterId).Distinct().ToListAsync();
        return await db.AppUsers.IgnoreQueryFilters().Where(u => reporters.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName }).ToDictionaryAsync(u => u.Id, u => u.FullName);   // the two values only, so no account is loaded
    }

    public async Task<HashSet<int>> ListStaffAsync(IReadOnlyCollection<int> userIds) =>
        userIds.Count == 0 ? []
            : await db.AppUsers.IgnoreQueryFilters().Where(u => userIds.Contains(u.Id) && u.Role != Statuses.AppUserRole.Resident).Select(u => u.Id).ToHashSetAsync();
}
