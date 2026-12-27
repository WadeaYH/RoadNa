using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>This week against last week: the last 7 days (today included) and the same part of the 7 days before.</summary>
public sealed record WeekChange(int ThisWeek, int LastWeek)
{
    /// <summary>Under this, one report more or less moves the percentage by 10 points or more, so it says nothing.</summary>
    public const int FewestForPercent = 10;

    public int Difference => ThisWeek - LastWeek;
    public int? Percent => LastWeek < FewestForPercent ? null : (int)Math.Round(100.0 * Difference / LastWeek);
}

/// <summary>A repair that came back this week: how often the supervisor sent it back, and whether the resident reopened it.</summary>
public sealed record ReturnedJob(int ReportId, string Title, string? Area, int SentBack, bool Reopened, DateTime LastAt);

/// <summary>Work that came back. A repair counts once per week, however often it came back. <see cref="Checks"/> is how many checks the two weeks had.</summary>
public sealed record WorkCameBack(WeekChange Week, IReadOnlyList<ReturnedJob> Jobs, int Checks)
{
    public const int FewestToCompare = 5;
    public bool Enough => Checks >= FewestToCompare;
}

/// <summary>The ratings of the last 30 days, one count per number of stars.</summary>
public sealed record RatingSpread(IReadOnlyDictionary<int, int> PerStar)
{
    public const int FewestToJudge = 5;

    public int Count => PerStar.Values.Sum();
    public double? Average => Count == 0 ? null : (double)PerStar.Sum(s => s.Key * s.Value) / Count;
    public bool Enough => Count >= FewestToJudge;
}

/// <summary>One box of the week: a day and two hours of it, Jordan time.</summary>
public sealed record TimeSlot(DayOfWeek Day, int FromHour, int Reports)
{
    /// <summary>"8 to 10 am", "10 am to 12 pm".</summary>
    public string Hours => HoursFrom(FromHour);

    public static string HoursFrom(int from)
    {
        static string Clock(int h) => (h % 12 == 0 ? 12 : h % 12).ToString();
        static string Half(int h) => h % 24 < 12 ? "am" : "pm";
        var to = from + ReportTimes.SlotHours;
        return Half(from) == Half(to) ? $"{Clock(from)} to {Clock(to)} {Half(to)}" : $"{Clock(from)} {Half(from)} to {Clock(to)} {Half(to)}";
    }
}

/// <summary>When reports arrive, over the last 30 days: 7 days (Sunday first) with 12 boxes of two hours.</summary>
public sealed record ReportTimes(IReadOnlyList<TimeSlot> Slots)
{
    public const int SlotHours = 2;
    public const int FewestForPattern = 20;

    public int Total => Slots.Sum(s => s.Reports);
    public bool Enough => Total >= FewestForPattern;

    /// <summary>The one busiest box, or null when there are too few reports or several boxes share the top.</summary>
    public TimeSlot? Busiest
    {
        get
        {
            var top = Slots.OrderByDescending(s => s.Reports).Take(2).ToList();
            return Enough && top[0].Reports > top[1].Reports ? top[0] : null;
        }
    }
}

/// <summary>
/// A crew today. <see cref="Status"/> is the job it is out on (on_way, arrived, in_progress), or null when it is not out.
/// <see cref="Title"/> is that job, or the next one in its queue. <see cref="Done"/> counts the jobs it handed in today.
/// </summary>
public sealed record CrewToday(
    int TeamId, string Name, string Leader, string Department, string? Status,
    string? Title, string? Area, DateTime? DueAt, int Done, int Left, int Checking, bool Emergency = false, int? LeaderId = null);

/// <summary>The five numbers of the dashboard's trends, for the city of the signed-in person.</summary>
public sealed record CityTrends(
    WeekChange Received, WeekChange Fixed, WorkCameBack CameBack, RatingSpread Ratings, ReportTimes Times, IReadOnlyList<CrewToday> Crews);

/// <summary>How many jobs a crew handed in on one day.</summary>
public sealed record CrewDone(string Name, int Done);

public interface ITrendService
{
    Task<CityTrends> GetAsync();
    /// <summary>What every crew handed in yesterday (Jordan time), the most first. The daily analysis is written before today's work starts.</summary>
    Task<IReadOnlyList<CrewDone>> ListCrewsYesterdayAsync();
}

/// <summary>Works out the trends from rows we already have. It changes nothing.</summary>
public sealed class TrendService(ITrendRepository trends, TimeProvider clock) : ITrendService
{
    public async Task<CityTrends> GetAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var weekStart = AmmanTime.DayStart(now, daysBack: 6);
        var weekBefore = weekStart.AddDays(-7);
        var month = now.AddDays(-30);

        var received = await trends.ListReceivedTimesAsync(month);
        var closed = await trends.ListClosedTimesAsync(weekBefore);
        var returns = await trends.ListReturnsAsync(weekBefore);
        var stars = await trends.ListStarsAsync(month);

        // Last week stops at the same hour as now, so a morning is compared with a morning.
        bool InThisWeek(DateTime t) => t >= weekStart;
        bool InLastWeek(DateTime t) => t >= weekBefore && t <= now.AddDays(-7);
        WeekChange Change(IEnumerable<DateTime> times) { var all = times.ToList(); return new(all.Count(InThisWeek), all.Count(InLastWeek)); }

        var jobs = returns.Where(r => InThisWeek(r.At)).GroupBy(r => r.ReportId)
            .Select(g => new ReturnedJob(g.Key, g.First().Title, g.First().Area, g.Count(r => !r.ByResident), g.Any(r => r.ByResident), g.Max(r => r.At)))
            .OrderByDescending(j => j.LastAt).ToList();
        var jobsLastWeek = returns.Where(r => InLastWeek(r.At)).Select(r => r.ReportId).Distinct().Count();

        return new CityTrends(
            Received: Change(received),
            Fixed: Change(closed),
            CameBack: new(new(jobs.Count, jobsLastWeek), jobs, await trends.CountChecksAsync(weekBefore)),
            Ratings: new(Enumerable.Range(1, 5).ToDictionary(s => s, s => stars.Count(x => x == s))),
            Times: TimesOf(await trends.ListProblemTimesAsync(month)),
            Crews: await CrewsAsync(now));
    }

    public async Task<IReadOnlyList<CrewDone>> ListCrewsYesterdayAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var done = (await trends.ListCrewDoneAsync(AmmanTime.DayStart(now, daysBack: 1), AmmanTime.DayStart(now))).ToDictionary(d => d.TeamId, d => d.Done);
        return (await trends.ListCrewsAsync()).Select(c => new CrewDone(c.Name, done.GetValueOrDefault(c.TeamId))).OrderByDescending(c => c.Done).ToList();
    }

    private static ReportTimes TimesOf(IEnumerable<DateTime> received)
    {
        var counts = received.Select(AmmanTime.ToLocal).GroupBy(t => (t.DayOfWeek, From: t.Hour / ReportTimes.SlotHours * ReportTimes.SlotHours))
            .ToDictionary(g => g.Key, g => g.Count());
        return new([.. from day in Enum.GetValues<DayOfWeek>()
                       from slot in Enumerable.Range(0, 24 / ReportTimes.SlotHours)
                       let hour = slot * ReportTimes.SlotHours
                       select new TimeSlot(day, hour, counts.GetValueOrDefault((day, hour)))]);
    }

    private static bool IsEmergency(CrewJobRow job) => job is { Status: Statuses.WorkOrderStatus.Assigned, Priority: Statuses.ReportPriority.Critical };

    // Crews that are out come first (the most urgent job on top), then the free ones by name.
    private async Task<List<CrewToday>> CrewsAsync(DateTime now)
    {
        var jobs = (await trends.ListCrewJobsAsync()).ToLookup(j => j.TeamId);
        var done = (await trends.ListCrewDoneAsync(AmmanTime.DayStart(now))).ToDictionary(d => d.TeamId);
        return (await trends.ListCrewsAsync()).Select(c =>
        {
            // The job it is out on, else the emergency it must go to, else the next one in its queue.
            var job = jobs[c.TeamId].FirstOrDefault();
            if (job is not null && !Statuses.BusyWorkOrderStatuses.Contains(job.Status)) job = jobs[c.TeamId].FirstOrDefault(IsEmergency) ?? job;
            var handed = done.GetValueOrDefault(c.TeamId);
            var status = job is not null && Statuses.BusyWorkOrderStatuses.Contains(job.Status) ? job.Status : null;
            return new CrewToday(c.TeamId, c.Name, c.Leader, c.Department, status, job?.Title, job?.Area, job?.DueAt,
                handed?.Done ?? 0, jobs[c.TeamId].Count(), handed?.Checking ?? 0,
                Emergency: job is not null && IsEmergency(job), LeaderId: c.LeaderId);
        }).OrderBy(c => c.Status is null).ThenBy(c => c.Status is null ? DateTime.MaxValue : c.DueAt).ThenBy(c => c.Name).ToList();
    }
}
