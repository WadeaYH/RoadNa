using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Work;

/// <summary>One line in the search list. <see cref="Url"/> is null when there is no page to open for it.</summary>
public sealed record SearchHit(string Title, string Detail, string? Url);
public sealed record SearchResults(IReadOnlyList<SearchHit> Reports, IReadOnlyList<SearchHit> Crews, IReadOnlyList<SearchHit> Vehicles)
{
    public static SearchResults None { get; } = new([], [], []);
}

/// <summary>
/// The search in the staff and crew top bar. What it finds depends on the signed-in role, and every link goes to a page
/// that role may open: staff find the city's reports, crews and plates; a crew finds its own jobs only; residents find nothing.
/// A crew and a vehicle open their own page. Someone who may not see the vehicle's page gets the page of the crew that has it.
/// </summary>
public interface ISearchService
{
    Task<SearchResults> FindAsync(string? words);
}

public sealed class SearchService(ISearchRepository search, ITeamRepository teams, IVehicleRepository vehicles, ICurrentUser user) : ISearchService
{
    public const int MinLength = 2, MaxLength = 80, PerKind = 5;

    public async Task<SearchResults> FindAsync(string? words)
    {
        words = (words ?? "").Trim();
        if (words.Length is < MinLength or > MaxLength) return SearchResults.None;
        var role = user.Role;

        if (CrewService.IsCrew(role))
        {
            var team = user.UserId is int me ? await teams.FindForMemberAsync(me) : null;
            if (team is null) return SearchResults.None;
            var jobs = await search.CrewJobsAsync(team.Id, words, PerKind);
            return SearchResults.None with
            {
                Reports = jobs.Select(j => Report(j, j.WorkOrderId is int order ? $"/team/task/{order}" : null)).ToList(),
            };
        }

        if (role is not (Statuses.AppUserRole.Reviewer or Statuses.AppUserRole.Supervisor or Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin))
            return SearchResults.None;

        var reports = (await search.ReportsAsync(words, PerKind)).Select(r => Report(r, StaffPages.ForReport(r.Reference, r.Stage, r.SupervisorId, role, user.UserId))).ToList();
        var crews = (await search.CrewsAsync(words, PerKind))
            .Select(c => new SearchHit(c.Name, c.Department, CrewPage(c.TeamId, c.SupervisorId, role))).ToList();

        var plate = words.Replace("-", "").Replace(" ", "");
        // The same people as on the vehicle pages (IVehicleBoardService): a supervisor opens only their department's.
        var mine = role == Statuses.AppUserRole.Supervisor && user.UserId is int boss ? await vehicles.DepartmentsOfSupervisorAsync(boss) : [];
        var found = plate.Length < MinLength ? [] : (await search.VehiclesAsync(plate, PerKind))
            .Select(v => new SearchHit(v.Plate, $"{CrewText.Vehicle(v.Kind).Name}, {v.TeamName ?? "no crew has it now"}{(v.Works ? "" : ", out of work")}",
                role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin || mine.Contains(v.DepartmentId) ? $"/admin/vehicles/details/{v.Id}"
                : v.TeamId is int id ? CrewPage(id, v.SupervisorId, role) : null)).ToList();

        return new SearchResults(reports, crews, found);
    }

    private static SearchHit Report(FoundReport r, string? url) =>
        new(r.Title, string.Join(", ", new[] { r.Reference, r.Area, Stage(r.Stage) }.Where(p => !string.IsNullOrEmpty(p))), url);

    // The crew's page. A reviewer sees the crew on the live map, and a supervisor opens only the crews they check.
    private string CrewPage(int teamId, int? supervisorId, string role) =>
        role == Statuses.AppUserRole.Reviewer ? $"/admin/live-map?crew={teamId}"
        : role == Statuses.AppUserRole.Supervisor && supervisorId != user.UserId ? $"/team/tasks?crew={teamId}"
        : $"/admin/crews/details/{teamId}";

    private static string Stage(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "to review",
        Statuses.ReportStage.Waiting => "waiting for a crew",
        Statuses.ReportStage.Assigned => "given to a crew",
        Statuses.ReportStage.InProgress => "being fixed",
        Statuses.ReportStage.Checking => "to check",
        Statuses.ReportStage.Closed => "fixed",
        Statuses.ReportStage.Rejected => "rejected",
        Statuses.ReportStage.Merged => "merged",
        Statuses.ReportStage.Withdrawn => "withdrawn",
        _ => stage,
    };
}
