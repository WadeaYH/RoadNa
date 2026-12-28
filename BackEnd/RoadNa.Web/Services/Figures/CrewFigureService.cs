using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>"15 of 17 jobs". The percent stands only on enough jobs.</summary>
public sealed record JobShare(int Part, int Total)
{
    public bool Enough => Total >= CrewFigures.FewestJobs;
    public int? Percent => Enough ? (int)Math.Round(100.0 * Part / Total, MidpointRounding.AwayFromZero) : null;
}

/// <summary>The stars residents gave, one rating for each job. The average stands only on enough of them.</summary>
public sealed record StarShare(int Total, double? Average)
{
    public static StarShare Of(IReadOnlyCollection<int> stars) => new(stars.Count, stars.Count >= CrewFigures.FewestJobs ? stars.Average() : null);
}

/// <summary>The usual (middle) time of each step, from the jobs that have all of them saved.</summary>
public sealed record StepTimes(int Jobs, TimeSpan OnTheWay, TimeSpan OnSite, TimeSpan Working)
{
    public bool Enough => Jobs >= CrewFigures.FewestJobs;
}

/// <summary>The jobs approved on one day in Jordan. <paramref name="Start"/> is its first moment, as UTC.</summary>
public sealed record DayJobs(DateTime Start, int Jobs);

/// <summary>What a crew did lately, beside all crews of its city (this one included).</summary>
public sealed record CrewFigures(
    IReadOnlyList<DayJobs> Days, JobShare FirstTime, JobShare CityFirstTime, JobShare OnTime, JobShare CityOnTime,
    StarShare Rating, StarShare CityRating, StepTimes Times)
{
    /// <summary>Under this, one job more or less says nothing, so no percent and no average is shown.</summary>
    public const int FewestJobs = 5;
    public const int DaysCounted = 30, DaysOnChart = 14;
    public int Finished => Days.Sum(d => d.Jobs);
}

public interface ICrewFigureService
{
    /// <summary>Ask <see cref="Work.ICrewBoardService.GetCrewAsync"/> first whether this person may see the crew.</summary>
    Task<CrewFigures> GetAsync(int teamId);
}

public sealed class CrewFigureService(IFigureRepository figures, TimeProvider clock) : ICrewFigureService
{
    public async Task<CrewFigures> GetAsync(int teamId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-CrewFigures.DaysCounted);              // the same 30 days as "Fixed on time" on the dashboard
        var city = await figures.ListApprovedAsync(since);
        var mine = city.Where(j => j.TeamId == teamId).ToList();
        var stars = await figures.ListCrewRatingsAsync(since);

        var starts = Enumerable.Range(0, CrewFigures.DaysOnChart).Select(i => AmmanTime.DayStart(now, CrewFigures.DaysOnChart - 1 - i));
        return new CrewFigures(
            Days: starts.Select(start => new DayJobs(start, mine.Count(j => j.At >= start && j.At < start.AddDays(1)))).ToList(),
            FirstTime: new(mine.Count(j => j.FirstTime), mine.Count), CityFirstTime: new(city.Count(j => j.FirstTime), city.Count),
            OnTime: new(mine.Count(j => j.OnTime), mine.Count), CityOnTime: new(city.Count(j => j.OnTime), city.Count),
            Rating: StarShare.Of(stars.Where(s => s.TeamId == teamId).Select(s => s.Stars).ToList()), CityRating: StarShare.Of(stars.Select(s => s.Stars).ToList()),
            Times: Usual((await figures.ListStepsAsync(mine.Select(j => j.OrderId).ToList())).GroupBy(s => s.OrderId).Select(TimesOf).OfType<StepTimes>().ToList()));
    }

    /// <summary>
    /// One job: from "On my way" to "Arrived", to "Start work", to sending it for the check. Work done again after a send-back counts too.
    /// Time that no button ended (a job paused for an emergency) is not counted. Null when one of the three was never saved.
    /// </summary>
    public static StepTimes? TimesOf(IEnumerable<SavedStep> steps)
    {
        TimeSpan? way = null, site = null, work = null;
        SavedStep? before = null;
        foreach (var step in steps)
        {
            var took = before is null ? TimeSpan.Zero : step.At - before.At;
            switch (before?.Step, step.Step)
            {
                case (Statuses.WorkOrderEventStep.OnWay, Statuses.WorkOrderEventStep.Arrived): way = (way ?? TimeSpan.Zero) + took; break;
                case (Statuses.WorkOrderEventStep.Arrived, Statuses.WorkOrderEventStep.InProgress): site = (site ?? TimeSpan.Zero) + took; break;
                case (Statuses.WorkOrderEventStep.InProgress, Statuses.WorkOrderEventStep.Submitted): work = (work ?? TimeSpan.Zero) + took; break;
            }
            before = step;
        }
        return way is { } w && site is { } s && work is { } d ? new StepTimes(1, w, s, d) : null;
    }

    // The middle one and not the average: one crew that forgot a button until the next morning would move an average by hours.
    private static StepTimes Usual(IReadOnlyList<StepTimes> jobs) =>
        new(jobs.Count, Middle(jobs.Select(j => j.OnTheWay)), Middle(jobs.Select(j => j.OnSite)), Middle(jobs.Select(j => j.Working)));

    private static TimeSpan Middle(IEnumerable<TimeSpan> times)
    {
        var sorted = times.Order().ToList();
        return sorted.Count == 0 ? TimeSpan.Zero : (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }
}
