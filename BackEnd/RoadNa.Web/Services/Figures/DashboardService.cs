using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>The numbers at the top of the manager's dashboard. Percent and averages are null when there is nothing to measure yet.</summary>
public sealed record CityFigures(
    int ToReview, int Waiting, int InProgress, int ToCheck, int ClosedLast30Days,
    int OverdueJobs, double? OnTimePercent, double? AverageFixHours, int TeamsFree, int TeamsBusy);

/// <summary>Everything on the dashboard and heatmap, for the signed-in person's city (the super admin sees all cities).</summary>
public interface IDashboardService
{
    Task<CityFigures> GetFiguresAsync();
    Task<List<OverdueItem>> ListOverdueAsync();
    Task<List<TeamStatusItem>> ListTeamsAsync();
    Task<List<AreaCount>> GetHeatmapAsync(int days = 30);
    Task<List<CategoryCount>> GetCategoryMixAsync(int days = 30);
}

public sealed class DashboardService(IReportRepository reports, IFigureRepository figures, TimeProvider clock) : IDashboardService
{
    public async Task<CityFigures> GetFiguresAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-30);
        var stages = await reports.CountByStageAsync();
        var teams = await figures.ListTeamStatusAsync();
        var (total, onTime) = await figures.CountApprovedOnTimeAsync(since);

        return new CityFigures(
            ToReview: stages.GetValueOrDefault(Statuses.ReportStage.Review),
            Waiting: stages.GetValueOrDefault(Statuses.ReportStage.Waiting),
            InProgress: stages.GetValueOrDefault(Statuses.ReportStage.Assigned) + stages.GetValueOrDefault(Statuses.ReportStage.InProgress),
            ToCheck: stages.GetValueOrDefault(Statuses.ReportStage.Checking),
            ClosedLast30Days: (await figures.CountClosedSinceAsync(since)),
            OverdueJobs: (await figures.ListOverdueAsync(now)).Count,
            OnTimePercent: total == 0 ? null : Math.Round(100.0 * onTime / total, 1),
            AverageFixHours: await figures.AverageFixHoursAsync(since),
            TeamsFree: teams.Count(t => t.Status == "free"),
            TeamsBusy: teams.Count(t => t.Status == "busy"));
    }

    public Task<List<OverdueItem>> ListOverdueAsync() => figures.ListOverdueAsync(clock.GetUtcNow().UtcDateTime);

    public Task<List<TeamStatusItem>> ListTeamsAsync() => figures.ListTeamStatusAsync();

    public Task<List<AreaCount>> GetHeatmapAsync(int days = 30) => figures.CountReportsByAreaAsync(clock.GetUtcNow().UtcDateTime.AddDays(-days));

    public Task<List<CategoryCount>> GetCategoryMixAsync(int days = 30) => figures.CountReportsByCategoryAsync(clock.GetUtcNow().UtcDateTime.AddDays(-days));
}
