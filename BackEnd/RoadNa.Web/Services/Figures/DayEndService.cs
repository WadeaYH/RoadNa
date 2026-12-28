using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>One day in Jordan and the jobs that were finished on it. <see cref="Tomorrow"/> and <see cref="StillOpen"/> are only there for today.</summary>
public sealed record DayEnd(
    DateOnly Day, bool IsToday, bool OwnCrews, IReadOnlyList<FinishedJob> Jobs, int Total, int Late, int CameBack,
    FinishedJob? Save, ResidentWords? Words, int? StillOpen, IReadOnlyList<OrderRow> Tomorrow)
{
    /// <summary>The road has room for this many; the others are in the Archive.</summary>
    public const int MostOnRoad = 20;
    public const int FirstJobs = 3;
    /// <summary>No day before this one can be opened.</summary>
    public static readonly DateOnly Earliest = new(2020, 1, 1);
    public int More => Total - Jobs.Count;
}

public interface IDayEndService
{
    /// <summary>A day of the working city. A supervisor gets only their own crews. No day, a coming day or a very old one: today.</summary>
    Task<DayEnd> GetAsync(int userId, string? role, DateOnly? day);
}

public sealed class DayEndService(IFigureRepository figures, IOverviewRepository overview, TimeProvider clock) : IDayEndService
{
    public async Task<DayEnd> GetAsync(int userId, string? role, DateOnly? day)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = AmmanTime.Today(now);
        var shown = day is { } asked && asked >= DayEnd.Earliest && asked <= today ? asked : today;
        int? supervisorId = role == Statuses.AppUserRole.Supervisor ? userId : null;
        var from = AmmanTime.ToUtc(shown.ToDateTime(TimeOnly.MinValue));
        var until = from.AddDays(1);

        var jobs = await figures.ListFinishedAsync(from, until, supervisorId);
        // The first jobs of tomorrow: the nearest deadlines, late ones on top.
        var open = shown == today ? await overview.PageOpenOrdersAsync(null, null, now, 1, DayEnd.FirstJobs, supervisorId) : null;
        return new DayEnd(shown, shown == today, supervisorId is not null, jobs.Take(DayEnd.MostOnRoad).ToList(), jobs.Count, jobs.Count(j => !j.OnTime),
            CameBack: await figures.CountCameBackAsync(from, until, supervisorId),
            Save: jobs.Where(j => j.OnTime).MinBy(j => j.DueAt - j.At),   // still on time, with the least time left
            Words: await figures.FindWordsAsync(from, until, supervisorId),
            StillOpen: open?.Total, Tomorrow: open?.Items ?? []);
    }
}
