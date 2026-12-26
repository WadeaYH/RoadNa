using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Figures;

/// <summary>
/// The Work board: how many reports are at each step and the first cards of each. <paramref name="OnlyTheirCrews"/>: this is a supervisor, so the steps
/// that have a crew hold only their crews. <paramref name="GivenBack"/>: how many waiting reports a crew gave back (the reviewer's list keeps them on a tab of their own).
/// </summary>
public sealed record WorkBoard(WorkCounts Counts, IReadOnlyDictionary<string, List<BoardRow>> Cards, bool OnlyTheirCrews, int GivenBack);

public interface IWorkBoardService
{
    /// <summary>The board of the signed-in person, in the city they work in. What they may see is decided here, not on the page.</summary>
    Task<WorkBoard> GetAsync();
}

public sealed class WorkBoardService(IDashboardService dashboard, IOverviewRepository overview, IReportRepository reports, ICurrentUser user, TimeProvider clock) : IWorkBoardService
{
    /// <summary>Cards in one column. The rest is behind "25 more".</summary>
    public const int Cards = 4;

    public async Task<WorkBoard> GetAsync()
    {
        int? supervisor = user.Role == Statuses.AppUserRole.Supervisor ? user.UserId ?? 0 : null;
        return new WorkBoard(await dashboard.CountWorkAsync(supervisor), await overview.ListBoardAsync(supervisor, clock.GetUtcNow().UtcDateTime, Cards),
            supervisor is not null, await reports.CountQueueAsync(Statuses.ReportStage.Waiting, returned: true, words: null));
    }
}
