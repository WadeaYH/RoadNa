using System.Globalization;
using System.Text.RegularExpressions;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Briefings.Sections;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>Who asks, from the saved question: the account and the city, never something the model or the browser says.</summary>
public sealed record LiveAsker(int UserId, string Role, int CityId);

/// <param name="Text">The records as plain sentences: the model writes from them, the person can open them, and they are the answer when the model fails.</param>
/// <param name="Count">How many things the list has, or null when it counts several kinds.</param>
/// <param name="Mixed">The rows are of several kinds (a crew's jobs, late or not; escalated jobs and votes), so an answer about some of them does not need the count of all.</param>
public sealed record LiveRecords(string Name, DateTime At, string Text, int? Count = null, bool Mixed = false);

/// <summary>
/// The live lists of RoadNa AI. They only read, with the same services and repositories as the pages, so the chat and the pages count the same way.
/// The model chooses a list by its name; which lists there are for a role, and what stands in them, is decided here.
/// </summary>
public interface ILiveRecordService
{
    /// <summary>Null when this person may not have this list (any more), or when there is no such list.</summary>
    /// <param name="report">Only for "one report": the number as the model understood it.</param>
    Task<LiveRecords?> ReadAsync(string list, string? report, LiveAsker asker);
}

public sealed partial class LiveRecordService(
    IRepository<AppUser> users, ICurrentUser current, IReportRepository reports, IOverviewRepository overview, IOverviewService history, IDashboardService dashboard,
    ITrendService trends, ITeamRepository teams, IShiftRepository shifts, ITaskBoardService tasks, IProposalBoardService votes, IEnumerable<IBriefingSource> facts,
    TimeProvider clock) : ILiveRecordService
{
    /// <summary>Rows in one list. The first sentence always counts all of them.</summary>
    public const int Rows = 10;
    /// <summary>What fits in one saved source.</summary>
    public const int MaxLength = 1900;
    /// <summary>With more crews than this the plan shows today and tomorrow only.</summary>
    private const int CrewsForAWeek = 3;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<LiveRecords?> ReadAsync(string list, string? report, LiveAsker asker)
    {
        if (LiveLists.For(asker.Role).FirstOrDefault(l => l.Key == list) is not { } kind) return null;
        // The city filter on the tables must be on, and for this city: without it a list would hold every city.
        if (current.MunicipalityId != asker.CityId) return null;
        // Asked again now: the account may have a new role or city since the question, or be closed.
        var person = await users.FirstOrDefaultAsync(u => u.Id == asker.UserId);
        if (person is null ? asker.Role != Statuses.AppUserRole.Admin : !person.IsActive || person.Role != asker.Role || (person.MunicipalityId ?? asker.CityId) != asker.CityId) return null;

        // A supervisor asks about the crews they check; the others about the whole city.
        int? supervisor = asker.Role == Statuses.AppUserRole.Supervisor ? asker.UserId : null;
        var (text, count) = list switch
        {
            LiveLists.Today => await TodayAsync(asker.Role, supervisor),
            LiveLists.ToReview => await ToReviewAsync(),
            LiveLists.Waiting => await WaitingAsync(),
            LiveLists.Crews => await CrewsAsync(supervisor),
            LiveLists.Late => await JobsAsync("breach", supervisor),
            LiveLists.Close => await JobsAsync("risk", supervisor),
            LiveLists.ToCheck => await ToCheckAsync(supervisor),
            LiveLists.Shifts => await ShiftsAsync(await teams.ListOpenAsync(t => supervisor == null || t.SupervisorId == supervisor), asker.CityId),
            LiveLists.Decisions => await DecisionsAsync(),
            LiveLists.Budget => (await FactsAsync(asker.CityId, BriefingSections.Money), null),
            LiveLists.Votes => (await FactsAsync(asker.CityId, BriefingSections.Community), null),
            LiveLists.Volunteers => (await VolunteersAsync(asker.CityId), null),
            LiveLists.Trends => (await TrendsAsync(asker.CityId), null),
            LiveLists.Report => (await ReportAsync(report, asker.CityId), null),
            LiveLists.MyTasks => await MyTasksAsync(asker.UserId),
            LiveLists.MyShift => await MyShiftAsync(asker),
            _ => ("", (int?)null),
        };
        return text.Length == 0 ? null : new LiveRecords(kind.Name, Now, text, count, Mixed: list is LiveLists.MyTasks or LiveLists.Decisions);
    }

    private async Task<(string, int?)> TodayAsync(string role, int? supervisor)
    {
        var work = await dashboard.CountWorkAsync(supervisor);
        var open = work.ToReview + work.Waiting + work.BeingFixed + work.ToCheck;
        var whose = supervisor is null ? "" : " by your crews";
        List<string> lines =
        [
            supervisor is null ? $"{Say.Count(open, "report is", "reports are")} open in the city now." : "Reports without a crew are counted for the whole city, the others only for your crews.",
            $"- To review: {work.ToReview}", $"- Waiting for a crew: {work.Waiting}", $"- Being fixed{whose}: {work.BeingFixed}",
            $"- Finished{whose} and waiting for a check: {work.ToCheck}", $"- Checked and closed today{whose}: {work.DoneToday}",
        ];
        if (role != Statuses.AppUserRole.Reviewer)
        {
            lines.Add($"- Jobs past their deadline{whose}: {(await OrdersAsync("breach", supervisor)).Total}");
            lines.Add($"- Jobs close to their deadline{whose}: {(await OrdersAsync("risk", supervisor)).Total}");
        }
        return (string.Join('\n', lines), null);
    }

    private async Task<(string, int?)> ToReviewAsync()
    {
        var page = await reports.PageQueueAsync(Statuses.ReportStage.Review, null, null, 1, Rows);
        // The rows stand in the order of the page, by priority: the oldest is said in words, or the model takes the first row for it.
        var oldest = await reports.OldestAsync(Statuses.ReportStage.Review);
        return (List(page.Total, page.Total == 0 || oldest is null ? "No report waits for a review."
                : $"{Say.Count(page.Total, "report waits", "reports wait")} for a review. The oldest, waiting longest, is {oldest.Reference} {Say.Title(oldest.Title)}: {DurationText.Of(Now - oldest.CreatedAt)}. The list is sorted by priority, not by age.",
            page.Items.Select(r => $"{r.Reference} {Say.Title(r.Title)}, {r.Priority}, waiting {DurationText.Of(Now - r.CreatedAt)}")), page.Total);
    }

    private async Task<(string, int?)> WaitingAsync()
    {
        var page = await overview.PageWaitingAsync(null, 1, Rows);
        var counts = await overview.CountWaitingAsync(Now);
        return (List(page.Total, page.Total == 0 ? "No report waits for a crew."
                : $"{Say.Count(page.Total, "report waits", "reports wait")} for a crew, {counts.TooLong} of them longer than the time to answer. The longest waiting comes first.",
            page.Items.Select(r => $"{r.Reference} {Say.Title(r.Title)}{In(r.Area)}, {r.Priority}, sent {DurationText.Of(Now - r.CreatedAt)} ago")), page.Total);
    }

    private async Task<(string, int?)> CrewsAsync(int? supervisor)
    {
        var mine = supervisor is null ? null : (await teams.ListOpenAsync(t => t.SupervisorId == supervisor)).Select(t => t.Id).ToHashSet();
        var status = (await dashboard.ListTeamsAsync()).ToDictionary(t => t.TeamId, t => t.Status);
        var crews = (await trends.GetAsync()).Crews.Where(c => mine is null || mine.Contains(c.TeamId)).ToList();
        bool Free(CrewToday c) => status.GetValueOrDefault(c.TeamId) == "free";
        var free = crews.Count(Free);
        return (List(crews.Count, crews.Count == 0 ? (supervisor is null ? "The city has no crew yet." : "You check no crew yet.")
                : $"{free} of {Say.Count(crews.Count, "crew is", "crews are")} free now, {crews.Count - free} busy.{(supervisor is null ? "" : " These are the crews you check.")}",
            crews.OrderBy(c => !Free(c)).Select(c => $"{c.Name} ({c.Department}, leader {c.Leader}): "
                + (Free(c) ? "free" : c.Status is null ? "has an emergency to go to" : $"busy, {WorkStatusText.Label(c.Status).ToLowerInvariant()}")
                + (c.Title is null || Free(c) ? "" : $", {Say.Title(c.Title)}{In(c.Area)}") + $", {Say.Count(c.Left, "job", "jobs")} left, {c.Done} handed in today")), null);
    }

    private Task<Paged<OrderRow>> OrdersAsync(string level, int? supervisor) => overview.PageOpenOrdersAsync(null, level, Now, 1, Rows, supervisor);

    private async Task<(string, int?)> JobsAsync(string level, int? supervisor)
    {
        var page = await OrdersAsync(level, supervisor);
        var (one, many) = level == "breach" ? ("job is late", "jobs are late") : ("job is close to its deadline", "jobs are close to their deadline");
        var whose = supervisor is null ? "in the city" : "with your crews";
        var first = page.Total == 0 ? $"No {one} {whose}." : $"{Say.Count(page.Total, one, many)} {whose}. {(level == "breach" ? "The one that is late the longest" : "The nearest deadline")} comes first.";
        if (supervisor is not null) first += $" In the whole city: {(await OrdersAsync(level, null)).Total}.";
        // Only ten rows are shown, so "which crews?" is answered from this line and not from the rows.
        if (level == "breach" && page.Total > 1)
        {
            var late = (await overview.ListOpenOrdersAsync()).Where(o => o.DueAt < Now && (supervisor is null || o.SupervisorId == supervisor)).ToList();
            if (late.Count == page.Total) first += $" By crew: {string.Join(", ", late.GroupBy(o => o.Team).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(12).Select(g => $"{g.Key} has {g.Count()}"))}.";
        }
        return (List(page.Total, first, page.Items.Select(Job)), page.Total);
    }

    private async Task<(string, int?)> ToCheckAsync(int? supervisor)
    {
        var jobs = (await overview.ListOpenOrdersAsync()).Where(o => o.Status == Statuses.WorkOrderStatus.Checking && (supervisor is null || o.SupervisorId == supervisor)).ToList();
        return (List(jobs.Count, jobs.Count == 0 ? "No finished work waits for a check." : $"{Say.Count(jobs.Count, "finished job waits", "finished jobs wait")} for {(supervisor is null ? "a check by a supervisor" : "your check")}.",
            jobs.Take(Rows).Select(Job)), jobs.Count);
    }

    private string Job(OrderRow o) =>
        $"{o.Reference} {Say.Title(o.Title)}{In(o.Area)}, {o.Priority}, {o.Team}, {Due(o.DueAt)}, {WorkStatusText.Label(o.Status).ToLowerInvariant()}{(o.Escalated ? ", escalated to the manager" : "")}";

    private string Due(DateTime at) => at < Now ? $"{DurationText.Of(Now - at)} late" : $"due {AmmanTime.Label(at, Now)}";
    private static string In(string? area) => string.IsNullOrEmpty(area) ? "" : $" in {area}";

    private async Task<(string, int?)> ShiftsAsync(IReadOnlyList<Team> crews, int cityId)
    {
        var today = AmmanTime.Today(Now);
        var days = crews.Count > CrewsForAWeek ? 2 : 7;
        var plan = (await shifts.ListAsync(cityId, today, today.AddDays(days - 1))).ToDictionary(p => (p.TeamId, p.Day));
        string Of(int team, int day)
        {
            var p = plan.GetValueOrDefault((team, today.AddDays(day)));
            var hours = ShiftTimes.Words(p?.StartsAt, p?.EndsAt);
            return $"{day switch { 0 => "today", 1 => "tomorrow", _ => today.AddDays(day).ToString("dddd", CultureInfo.InvariantCulture) }} {ShiftTimes.Name(p?.Kind).ToLowerInvariant()}{(hours is null ? "" : $" ({hours})")}";
        }
        var many = Say.Count(crews.Count, "crew", "crews");
        var span = days == 7 ? "the next 7 days, today included" : "today and tomorrow";
        if (crews.Count > 0 && !plan.Values.Any(p => crews.Any(c => c.Id == p.TeamId)))
            return ($"No shift is planned yet for {many} for {span}. So the plan cannot say who works and who is off.", null);
        return (List(crews.Count, crews.Count == 0 ? "There is no crew to show." : $"The shift plan of {many} for {span}. It is a plan, not who is out now.",
            crews.OrderBy(c => c.Name).Select(c => $"{c.Name}: {string.Join(", ", Enumerable.Range(0, days).Select(d => Of(c.Id, d)))}")), null);
    }

    private async Task<(string, int?)> DecisionsAsync()
    {
        var escalated = (await overview.ListOpenOrdersAsync()).Where(o => o.Escalated).ToList();
        var closed = (await votes.GetBoardAsync(null)).Where(v => v.State == ProposalState.Closed).OrderBy(v => v.ClosesAt).ToList();
        var total = escalated.Count + closed.Count;
        return (List(total, total == 0 ? "Nothing waits for a decision." : $"{Say.Count(total, "thing waits", "things wait")} for a decision: {Say.Count(escalated.Count, "escalated job", "escalated jobs")} and {Say.Count(closed.Count, "closed vote", "closed votes")}.",
            escalated.Select(o => "Job " + Job(o)).Concat(closed.Select(v => $"Vote {Say.Title(v.Question)}, closed {DurationText.Of(Now - v.ClosesAt)} ago, waits for a decision"))), total);
    }

    // The same sentences and numbers as the daily card of this subject, read again now.
    private async Task<string> FactsAsync(int cityId, string subject, Func<BriefingFact, bool>? only = null)
    {
        var read = await facts.First(f => f.Key == subject).ReadAsync(cityId, Now);
        if (read.Facts.Count == 0) return only is null ? "There are no records about this yet." : "";
        var lines = read.Facts.Where(f => only?.Invoke(f) ?? true).Select(f => f.Text);
        return Fit((only is null ? read.Metrics.Select(m => $"{m.Label}: {m.Value}").Concat(lines) : lines).ToList());
    }

    // Applications and offers each on their own line. The card has one number for both, and the model called all of them offers.
    private async Task<string> VolunteersAsync(int cityId)
    {
        var read = await facts.First(f => f.Key == BriefingSections.Volunteers).ReadAsync(cityId, Now);
        if (read.Facts.Count == 0) return "There are no records about this yet.";
        string Of(string id, string none) => read.Facts.FirstOrDefault(f => f.Id == id)?.Text ?? none;
        return Fit(
        [
            Of("V1", "No volunteer application waits for an answer."), Of("V2", "No offer of free help waits for an answer."), Of("V3", "No volunteer ad is open."),
            Of("V5", "No volunteer is free this weekend."), Of("V4", "Volunteers gave no hours to the city yet this year."),
        ]);
    }

    private async Task<string> TrendsAsync(int cityId)
    {
        string[] parts =
        [
            await FactsAsync(cityId, BriefingSections.Operations, f => f.Id is "O3" or "O4" or "O5"),
            await FactsAsync(cityId, BriefingSections.Deadlines, f => f.Id is "D5" or "D7"),
            await FactsAsync(cityId, BriefingSections.Places, _ => true),
        ];
        var known = parts.Where(p => p.Length > 0).ToList();
        return known.Count == 0 ? "There are not enough records for trends yet." : Fit(known.SelectMany(p => p.Split('\n')).ToList(), bullets: false);
    }

    private async Task<string> ReportAsync(string? number, int cityId)
    {
        if (ReportNumber().Match(number ?? "") is not { Success: true } found) return "Write the number of the report, like RN-2026-0123, and ask again.";
        var end = $"{(found.Groups["year"].Success ? found.Groups["year"].Value : "")}-{found.Groups["n"].Value.PadLeft(4, '0')}";
        var matches = await reports.ListAsync(r => r.MunicipalityId == cityId && r.Reference.EndsWith(end));
        // The same words for "no such report" and "another city's report": nobody learns that it exists.
        if (matches.MaxBy(r => r.CreatedAt) is not { } hit || await reports.GetWithDetailsAsync(hit.Id) is not { } r) return "There is no report with this number in your city.";

        List<string> lines =
        [
            $"Report {r.Reference} {Say.Title(r.Title)}{In(r.Area?.Name)}: {Stage(r.Stage)}.",
            $"- Kind: {r.Category.Name}. Priority: {r.Priority}.", $"- Sent {AmmanTime.Label(r.CreatedAt, Now)}, {DurationText.Of(Now - r.CreatedAt)} ago.",
        ];
        if ((await overview.ListOpenOrdersAsync()).FirstOrDefault(o => o.ReportId == r.Id) is { } job)
        {
            lines.Add($"- Crew: {job.Team} ({job.Department}, leader {job.Leader}), {WorkStatusText.Label(job.Status).ToLowerInvariant()}. Deadline: {Due(job.DueAt)}.");
            if (job.ReworkCount > 0) lines.Add($"- Sent back to the crew {Say.Count(job.ReworkCount, "time", "times")}.");
            if (job.Escalated) lines.Add("- Escalated: it waits for the manager's decision.");
        }
        lines.AddRange((await history.GetHistoryAsync(r.Id) ?? []).TakeLast(5).Select(h => $"- {AmmanTime.Label(h.At, Now)}: {OneLine(h.What)}"));
        return Fit(lines, bullets: false);
    }

    private static string Stage(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "waiting for a review",
        Statuses.ReportStage.Waiting => "reviewed, waiting for a crew",
        Statuses.ReportStage.Assigned => "given to a crew, not started",
        Statuses.ReportStage.InProgress => "being fixed",
        Statuses.ReportStage.Checking => "finished by the crew, waiting for the supervisor's check",
        Statuses.ReportStage.Closed => "fixed and closed",
        Statuses.ReportStage.Rejected => "rejected",
        Statuses.ReportStage.Merged => "joined with another report of the same problem",
        Statuses.ReportStage.Withdrawn => "taken back by the resident",
        _ => stage,
    };

    private async Task<(string, int?)> MyTasksAsync(int userId)
    {
        if (await teams.FindForMemberAsync(userId) is null) return ("You are in no crew yet, so there are no jobs to show.", null);
        var list = await tasks.GetTasksAsync(userId, allCrews: false);
        // The same order as on the page: the job to do now, then the others.
        var todo = (list.Focus is null ? [] : new[] { list.Focus }).Concat(list.After).ToList();
        var late = todo.Count(t => t.DueAt < Now);
        return (List(todo.Count, $"{list.TeamName}: {Say.Count(todo.Count, "job", "jobs")} to do, {late} late. {Say.Count(list.Checking.Count, "job waits", "jobs wait")} for a check. Handed in today: {list.DoneToday}."
                + (todo.Count == 0 ? "" : " The one to do now comes first."),
            todo.Take(Rows).Select(t => $"{t.Report.Reference} {Say.Title(t.Report.Title)}{In(t.AreaName)}, {t.Report.Priority}, {(t.DueAt < Now ? "" : "not late, ")}{Due(t.DueAt)}, {WorkStatusText.Label(t.Order.Status).ToLowerInvariant()}")), todo.Count);
    }

    private async Task<(string, int?)> MyShiftAsync(LiveAsker asker) =>
        await teams.FindForMemberAsync(asker.UserId) is { } mine ? await ShiftsAsync([mine], asker.CityId) : ("You are in no crew yet, so there is no shift to show.", null);

    private static string OneLine(string text)
    {
        var line = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length > 140 ? line[..137].TrimEnd() + "..." : line;
    }

    /// <summary>The first sentence counts everything; under it as many rows as fit, and how many more there are.</summary>
    private static string List(int total, string first, IEnumerable<string> rows)
    {
        var text = first;
        var shown = 0;
        foreach (var row in rows.Take(Rows))
        {
            if (text.Length + row.Length > MaxLength - 60) break;
            text += "\n- " + row;
            shown++;
        }
        return shown < total && shown > 0 ? $"{text}\nNot shown here: {total - shown} more." : text;
    }

    private static string Fit(List<string> lines, bool bullets = true)
    {
        var text = "";
        foreach (var line in lines.Select(l => bullets ? "- " + l : l).TakeWhile(l => text.Length + l.Length < MaxLength)) text += (text.Length == 0 ? "" : "\n") + line;
        return text;
    }

    [GeneratedRegex(@"(?:(?<year>20\d\d)\s*[-/ ]\s*)?(?<n>\d{1,5})\s*$")]
    private static partial Regex ReportNumber();
}
