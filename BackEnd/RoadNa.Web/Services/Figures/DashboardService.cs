using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>The numbers at the top of the manager's dashboard. Percent and averages are null when there is nothing to measure yet.</summary>
public sealed record CityFigures(
    int ToReview, int Waiting, int InProgress, int ToCheck, int ClosedLast30Days,
    int OverdueJobs, double? OnTimePercent, double? AverageFixHours, int TeamsFree, int TeamsBusy);

/// <summary>How many reports are at each step: the five columns of the Work board. The first four are also the numbers of the dashboard.</summary>
public sealed record WorkCounts(int ToReview, int Waiting, int BeingFixed, int ToCheck, int DoneToday)
{
    public int Of(string column) => column switch
    {
        WorkColumn.Review => ToReview, WorkColumn.Waiting => Waiting, WorkColumn.Fixing => BeingFixed, WorkColumn.Check => ToCheck, _ => DoneToday,
    };
}

/// <summary>One month of finished jobs and how many of them were on time. <paramref name="Start"/> is the first moment of the month in Jordan, as UTC.</summary>
public sealed record MonthOnTime(DateTime Start, int Total, int OnTime)
{
    /// <summary>Null when no job was finished.</summary>
    public int? Percent => Total == 0 ? null : (int)Math.Round(100.0 * OnTime / Total, MidpointRounding.AwayFromZero);
}

/// <summary>The finished jobs of one priority in the same months, and how many of them were on time.</summary>
public sealed record PriorityOnTime(string Priority, JobShare Jobs);

/// <summary>The finished jobs of the last months, counted two ways: month by month, and by priority (the most urgent first). Both add up to the same jobs.</summary>
public sealed record OnTimeFigures(IReadOnlyList<MonthOnTime> Months, IReadOnlyList<PriorityOnTime> Priorities);

/// <summary>Everything on the dashboard and heatmap, for the signed-in person's city (the super admin sees all cities).</summary>
public interface IDashboardService
{
    Task<CityFigures> GetFiguresAsync();
    /// <summary>The reports at each step. With a supervisor, the steps that have a crew count only the reports of that supervisor's crews.</summary>
    Task<WorkCounts> CountWorkAsync(int? supervisorId = null);
    /// <summary>The last months, this one included, oldest first, and the same jobs by priority: jobs approved in them, counted like <see cref="CityFigures.OnTimePercent"/>.</summary>
    Task<OnTimeFigures> GetOnTimeAsync(int months = 6);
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
        var work = await CountWorkAsync();
        var teams = await figures.ListTeamStatusAsync();
        var (total, onTime) = await figures.CountApprovedOnTimeAsync(since);

        return new CityFigures(
            ToReview: work.ToReview,
            Waiting: work.Waiting,
            InProgress: work.BeingFixed,
            ToCheck: work.ToCheck,
            ClosedLast30Days: (await figures.CountClosedSinceAsync(since)),
            OverdueJobs: (await figures.ListOverdueAsync(now)).Count,
            OnTimePercent: total == 0 ? null : Math.Round(100.0 * onTime / total, 1),
            AverageFixHours: await figures.AverageFixHoursAsync(since),
            TeamsFree: teams.Count(t => t.Status == "free"),
            TeamsBusy: teams.Count(t => t.Status == "busy"));
    }

    public async Task<WorkCounts> CountWorkAsync(int? supervisorId = null)
    {
        var stages = await reports.CountByStageAsync();
        var theirs = supervisorId is null ? stages : await reports.CountByStageAsync(supervisorId);
        return new WorkCounts(
            ToReview: stages.GetValueOrDefault(Statuses.ReportStage.Review),
            Waiting: stages.GetValueOrDefault(Statuses.ReportStage.Waiting),
            BeingFixed: theirs.GetValueOrDefault(Statuses.ReportStage.Assigned) + theirs.GetValueOrDefault(Statuses.ReportStage.InProgress),
            ToCheck: theirs.GetValueOrDefault(Statuses.ReportStage.Checking),
            DoneToday: await figures.CountClosedSinceAsync(AmmanTime.DayStart(clock.GetUtcNow().UtcDateTime), supervisorId));
    }

    public async Task<OnTimeFigures> GetOnTimeAsync(int months = 6)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var starts = Enumerable.Range(0, months).Select(i => AmmanTime.MonthStart(now, months - 1 - i)).ToList();
        var jobs = await figures.ListApprovedAsync(starts[0]);
        var perMonth = starts.Select((start, i) =>
        {
            var mine = jobs.Where(j => j.At >= start && (i == months - 1 || j.At < starts[i + 1])).ToList();
            return new MonthOnTime(start, mine.Count, mine.Count(j => j.OnTime));
        }).ToList();
        var perPriority = Statuses.ReportPriority.All.Reverse().Select(priority =>
        {
            var mine = jobs.Where(j => j.Priority == priority).ToList();
            return new PriorityOnTime(priority, new JobShare(mine.Count(j => j.OnTime), mine.Count));
        }).ToList();
        return new OnTimeFigures(perMonth, perPriority);
    }

    public Task<List<OverdueItem>> ListOverdueAsync() => figures.ListOverdueAsync(clock.GetUtcNow().UtcDateTime);

    public Task<List<TeamStatusItem>> ListTeamsAsync() => figures.ListTeamStatusAsync();

    public Task<List<AreaCount>> GetHeatmapAsync(int days = 30) => figures.CountReportsByAreaAsync(clock.GetUtcNow().UtcDateTime.AddDays(-days));

    public Task<List<CategoryCount>> GetCategoryMixAsync(int days = 30) => figures.CountReportsByCategoryAsync(clock.GetUtcNow().UtcDateTime.AddDays(-days));
}
