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
/// Crews and vehicles have no pages of their own yet, so they open the best existing page, already filtered.
/// </summary>
public interface ISearchService
{
    Task<SearchResults> FindAsync(string? words);
}

public sealed class SearchService(ISearchRepository search, ITeamRepository teams, ICurrentUser user) : ISearchService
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

        var reports = (await search.ReportsAsync(words, PerKind)).Select(r => Report(r, ReportPage(r, role))).ToList();
        var crews = (await search.CrewsAsync(words, PerKind))
            .Select(c => new SearchHit(c.Name, c.Department, CrewPage(c.TeamId, role))).ToList();

        var plate = words.Replace("-", "").Replace(" ", "");
        var vehicles = plate.Length < MinLength ? [] : (await search.VehiclesAsync(plate, PerKind))
            .Select(v => new SearchHit(v.Plate, $"{CrewText.Vehicle(v.Kind).Name}, {v.TeamName ?? "no crew has it now"}",
                v.TeamId is int id ? CrewPage(id, role) : null)).ToList();

        return new SearchResults(reports, crews, vehicles);
    }

    private static SearchHit Report(FoundReport r, string? url) =>
        new(r.Title, string.Join(", ", new[] { r.Reference, r.Area, Stage(r.Stage) }.Where(p => !string.IsNullOrEmpty(p))), url);

    // A reviewer has no Check work or Deadlines page, so a job that is under way opens on the map for them.
    private string ReportPage(FoundReport r, string role)
    {
        var number = Uri.EscapeDataString(r.Reference);
        var reviewer = role == Statuses.AppUserRole.Reviewer;
        return r.Stage switch
        {
            Statuses.ReportStage.Review or Statuses.ReportStage.Waiting => $"/admin/review-assign?q={number}",
            Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking when reviewer => $"/admin/ops-map?q={number}",
            // Check work lists a supervisor's own crews only; any other job is found on Deadlines
            Statuses.ReportStage.Checking when role != Statuses.AppUserRole.Supervisor || r.SupervisorId == user.UserId => $"/admin/check-work?q={number}",
            Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking => $"/admin/sla-orders?q={number}",
            _ => $"/admin/archive?q={number}",
        };
    }

    // The crew's jobs; a reviewer cannot open Team tasks and sees the crew on the live map.
    private static string CrewPage(int teamId, string role) =>
        role == Statuses.AppUserRole.Reviewer ? $"/admin/live-map?crew={teamId}" : $"/team/tasks?crew={teamId}";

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
