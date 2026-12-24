using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Figures;

/// <summary>One small number in the staff top bar. <see cref="Key"/> lets a page change it, or hide its own copy of it.</summary>
public sealed record BarFigure(string Key, string Label, string Value);

/// <summary>
/// The small numbers at the start of the top bar, by role, for the signed-in person's city (the super admin: the working
/// city). The crew's three come from their shell (see <see cref="TopBarFigures.ForCrew"/>).
/// </summary>
public interface ITopBarService
{
    Task<IReadOnlyList<BarFigure>> GetAsync();
}

public static class TopBarFigures
{
    public static IReadOnlyList<BarFigure> ForCrew(int todo, int sentBack, int checking) =>
    [
        new("to-do", "To do", Number(todo)),
        new("sent-back", "Sent back", Number(sentBack)),
        new("in-check", "Waiting for check", Number(checking)),
    ];

    internal static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);
}

public sealed class TopBarService(
    IStaffBadgeService badges, IReportRepository reports, IFigureRepository figures, IOverviewRepository overview,
    IWorkOrderRepository workOrders, ICurrentUser user, TimeProvider clock) : ITopBarService
{
    public async Task<IReadOnlyList<BarFigure>> GetAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (user.Role == Statuses.AppUserRole.Reviewer)
        {
            var stages = await reports.CountByStageAsync();
            var today = now.Date;   // the same day as the Review and assign page
            return
            [
                new("to-review", "To review", Number(stages.GetValueOrDefault(Statuses.ReportStage.Review))),
                new("waiting", "Waiting for a crew", Number(stages.GetValueOrDefault(Statuses.ReportStage.Waiting))),
                new("sent-today", "Sent out today", Number(await workOrders.CountAsync(w => w.CreatedAt >= today))),
            ];
        }

        // Anyone else (a resident, a guest, a crew, whose numbers come from their shell) gets none
        if (user.Role is not (Statuses.AppUserRole.Supervisor or Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin)) return [];

        var bar = new List<BarFigure>();
        var teams = await figures.ListTeamStatusAsync();
        var out_ = teams.Count(t => t.Status == "busy");
        var crewsOut = new BarFigure("crews-out", "Crews out", $"{Number(out_)} of {Number(teams.Count)}");
        var (approved, onTime) = await figures.CountApprovedOnTimeAsync(now.AddDays(-30));
        // Nothing approved in 30 days: there is no percentage to show, so the number is left out.
        BarFigure? fixedOnTime = approved == 0 ? null
            : new("on-time", "Fixed on time", Math.Round(100.0 * onTime / approved, 1).ToString("0.#", CultureInfo.InvariantCulture) + "%");

        if (user.Role == Statuses.AppUserRole.Supervisor)
        {
            var counts = await badges.GetAsync();   // the same two numbers as in the menu
            bar.Add(new("to-check", "To check", Number(counts.ToCheck)));
            bar.Add(new("late", "Late", Number(counts.Late)));
            bar.Add(crewsOut);
        }
        else
        {
            bar.Add(new("open", "Open reports", Number(await overview.CountOpenReportsAsync())));
            bar.Add(crewsOut);
            bar.Add(new("free", "Free", Number(teams.Count(t => t.Status == "free"))));
        }
        if (fixedOnTime is not null) bar.Add(fixedOnTime);
        return bar;
    }

    private static string Number(int n) => TopBarFigures.Number(n);
}
