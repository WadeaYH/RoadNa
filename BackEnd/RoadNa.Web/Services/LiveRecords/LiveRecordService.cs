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
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>Who asks, from the saved question: the account and the city, never something the model or the browser says.</summary>
public sealed record LiveAsker(int UserId, string Role, int CityId);

/// <param name="Text">The records as plain sentences: the model writes from them, the person can open them, and they are the answer when the model fails.</param>
/// <param name="Count">How many things the list has, or null when it counts several kinds.</param>
/// <param name="Mixed">The rows are of several kinds (a crew's jobs, late or not; escalated jobs and votes), so an answer about some of them does not need the count of all.</param>
/// <param name="Lead">The first sentence in the language of the question: it stands above the card when the model fails.</param>
/// <param name="Card">What stands under the sentences, from the same records.</param>
/// <param name="Told">What the model reads, when that is less than <paramref name="Text"/>: a number it does not get cannot stand beside the wrong word.</param>
/// <param name="Sure">False when nobody can say which rows the question is about: then the text and the card are the whole list, and the card is shown only when the model fails.</param>
public sealed record LiveRecords(string Name, DateTime At, string Text, int? Count, bool Mixed, string Lead, LiveCard Card, bool Sure, string Told);

/// <summary>
/// The live lists of RoadNa AI. They only read, with the same services and repositories as the pages, so the chat and the pages count the same way.
/// The model chooses a list by its name; which lists there are for a role, and what stands in them, is decided here.
/// </summary>
public interface ILiveRecordService
{
    /// <summary>Null when this person may not have this list (any more), or when there is no such list.</summary>
    /// <param name="report">Only for "one report": the number as the model understood it.</param>
    /// <param name="asked">The words of the person: they decide which rows of the list are read out and which language the card has. Null: the whole list, in English.</param>
    Task<LiveRecords?> ReadAsync(string list, string? report, LiveAsker asker, LiveAsked? asked = null);
}

public sealed partial class LiveRecordService(
    IRepository<AppUser> users, IRepository<Area> areas, IRepository<Category> categories, IRepository<Department> departments, ICurrentUser current, IReportRepository reports, IOverviewRepository overview, IOverviewService history, IDashboardService dashboard,
    ITrendService trends, ITeamRepository teams, IShiftRepository shifts, ITaskBoardService tasks, IProposalBoardService votes, IBudgetPlanService budgets, IEnumerable<IBriefingSource> facts,
    TimeProvider clock) : ILiveRecordService
{
    /// <summary>Rows in one list. The first sentence always counts all of them.</summary>
    public const int Rows = 10;
    /// <summary>What fits in one saved source.</summary>
    public const int MaxLength = 1900;
    /// <summary>With more crews than this the plan shows today and tomorrow only.</summary>
    private const int CrewsForAWeek = 3;
    /// <summary>So many are read to find the rows a question asks for. In a longer list nobody can be sure of them.</summary>
    private const int Looked = 200;

    /// <summary>One row, twice: as a line of the text and as a row of the card. <paramref name="Weight"/>: which one is "the oldest" or "the most late", the highest first.</summary>
    private sealed record Item(string Line, LiveRow Row, IReadOnlyList<LiveMark> Marks, double Weight = 0);

    private sealed record Found(string Text, int? Count, LiveCard Card, bool Sure = true, string? LeadArabic = null, string? Told = null);

    /// <summary>What every list needs to build its card.</summary>
    private sealed record Ask(string List, LiveAsker Asker, LiveAsked? Asked, LiveWords Words, LivePages.Link? Page)
    {
        public LiveCard Card(string shape, DateTime now) => new(shape, Words.Foot(now), Words.Arabic, Page: Page?.Page, PageName: Page is null ? null : Words.Say(Page.Open, Page.OpenArabic));
        public LivePick Pick(IEnumerable<LiveMark> marks, string own, string first = "") => LivePick.Read(Asked, marks, own, first);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<LiveRecords?> ReadAsync(string list, string? report, LiveAsker asker, LiveAsked? asked = null)
    {
        if (LiveLists.For(asker.Role).FirstOrDefault(l => l.Key == list) is not { } kind) return null;
        // The city filter on the tables must be on, and for this city: without it a list would hold every city.
        if (current.MunicipalityId != asker.CityId) return null;
        // Asked again now: the account may have a new role or city since the question, or be closed.
        var person = await users.FirstOrDefaultAsync(u => u.Id == asker.UserId);
        if (person is null ? asker.Role != Statuses.AppUserRole.Admin : !person.IsActive || person.Role != asker.Role || (person.MunicipalityId ?? asker.CityId) != asker.CityId) return null;

        // A supervisor asks about the crews they check; the others about the whole city.
        int? supervisor = asker.Role == Statuses.AppUserRole.Supervisor ? asker.UserId : null;
        var ask = new Ask(list, asker, asked, new LiveWords(asked?.Arabic ?? false, Now), LivePages.For(list, asker.Role));
        var found = list switch
        {
            LiveLists.Today => await TodayAsync(ask, supervisor),
            LiveLists.ToReview => await ToReviewAsync(ask),
            LiveLists.Waiting => await WaitingAsync(ask),
            LiveLists.Crews => await CrewsAsync(ask, supervisor),
            LiveLists.Late => await JobsAsync(ask, "breach", supervisor),
            LiveLists.Close => await JobsAsync(ask, "risk", supervisor),
            LiveLists.ToCheck => await ToCheckAsync(ask, supervisor),
            LiveLists.Shifts => await ShiftsAsync(ask, await teams.ListOpenAsync(t => supervisor == null || t.SupervisorId == supervisor)),
            LiveLists.Decisions => await DecisionsAsync(ask),
            LiveLists.Budget => await BudgetAsync(ask),
            LiveLists.Votes => await VotesAsync(ask),
            LiveLists.Volunteers => Plain(ask, await VolunteersAsync(asker.CityId)),
            LiveLists.Trends => Plain(ask, await TrendsAsync(asker.CityId)),
            LiveLists.Report => await ReportAsync(ask, report),
            LiveLists.MyTasks => await MyTasksAsync(ask),
            LiveLists.MyShift => await teams.FindForMemberAsync(asker.UserId) is { } mine ? await ShiftsAsync(ask, [mine]) : Plain(ask, "You are in no crew yet, so there is no shift to show."),
            _ => Plain(ask, ""),
        };
        if (found.Text.Length == 0) return null;
        var lead = !ask.Words.Arabic ? FirstSentence(found.Text) : found.LeadArabic ?? (found.Count is { } n ? $"العدد الكلي: {n}." : NothingToSay);
        return new LiveRecords(kind.Name, Now, found.Text, found.Count, Mixed: list is LiveLists.MyTasks or LiveLists.Decisions, lead, found.Card, found.Sure, found.Told ?? found.Text);
    }

    /// <summary>The Arabic first sentence of a list that has none of its own.</summary>
    public const string NothingToSay = "هذا ما في السجلات الآن.";

    public static string FirstSentence(string records)
    {
        var line = records.Split('\n')[0];
        return line.IndexOf(". ", StringComparison.Ordinal) is var end and > 0 ? line[..(end + 1)] : line;
    }

    /// <summary>Text only: nothing of it fits a card, or there is nothing to show.</summary>
    private Found Plain(Ask ask, string text, int? count = null) => new(text, count, ask.Card(LiveShape.None, Now));

    /// <summary>
    /// The text and the card of a list from the same rows. When the question is about some of them, both have only those, so the sentence and the card can never say two things.
    /// </summary>
    /// <param name="noun">What the rows are, after a number: "late jobs in the city".</param>
    /// <param name="first">The first sentence about the whole list.</param>
    /// <param name="total">How many the list has; more than <paramref name="items"/> when not all were read.</param>
    /// <param name="firstOne">How the records call the first row by time: "the one that waits the longest".</param>
    /// <param name="count">What the check of the numbers may use as "how many", for the whole list.</param>
    private Found Listed(Ask ask, LivePick pick, string noun, string first, IReadOnlyList<Item> items, int total, int? count, string firstOne = "")
    {
        if (total == 0) return Plain(ask, first, count);
        var sure = pick.Sure && (pick.Everything || total <= items.Count);
        if (!sure || pick.Everything) return new(List(total, first, items.Select(i => i.Line)), count, Card(items, total), sure);

        IReadOnlyList<Item> some = items.Where(i => pick.Takes(i.Marks)).ToList();
        if (pick.First && some.Count > 0) some = [some.MaxBy(i => i.Weight)!];
        var words = string.Join(", ", new[] { pick.Words, pick.First ? firstOne : "" }.Where(w => w.Length > 0));
        if (some.Count == 0) return Plain(ask, $"None of the {total} {noun} is {words}. {first}", 0);
        var head = some.Count == total ? $"{first} {(total == 1 ? "It is" : "All of them are")} {words}." : $"{some.Count} of the {total} {noun} {(some.Count == 1 ? "is" : "are")} {words}.";
        return new(List(some.Count, head, some.Select(i => i.Line)), pick.First ? null : some.Count, Card(some, some.Count));

        LiveCard Card(IReadOnlyList<Item> rows, int all)
        {
            var shown = rows.Take(Rows).Select(i => i.Row).ToList();
            return ask.Card(LiveShape.Rows, Now) with { Rows = shown, More = shown.Count < all ? ask.Words.Say($"{shown.Count} of {all} are shown here", $"يظهر هنا {shown.Count} من {all}") : null };
        }
    }

    /// <summary>What the rows have by name (areas, crews, departments, kinds of problem), so a question may name it.</summary>
    private static IEnumerable<LiveMark> Names(IEnumerable<Item> items) => items.SelectMany(i => i.Marks).Where(m => m.Kind is "area" or "crew" or "department" or "category").DistinctBy(m => (m.Kind, m.Key));

    private static LiveMark OfDepartment(string name) => new("department", name, $"of {name}", name, BudgetRules.Short(name));
    private static LiveMark OfCategory(string name) => new("category", name, $"about {name}", name);

    private const string JobWords = "job, jobs, report, reports, repair, repairs, work, task, tasks, order, orders, problem, problems, my crews, our crews, crews i check, "
        + "عمل, أعمال, عملا, مهمة, مهام, بلاغ, بلاغا, بلاغات, إصلاح, إصلاحات";

    private async Task<Found> TodayAsync(Ask ask, int? supervisor)
    {
        var (work, w) = (await dashboard.CountWorkAsync(supervisor), ask.Words);
        var open = work.ToReview + work.Waiting + work.BeingFixed + work.ToCheck;
        var (mine, whose, city) = (supervisor is not null, supervisor is null ? "" : " by your crews", supervisor is null ? "" : w.Say(", whole city", "، كل المدينة"));
        List<(string Line, LiveTile Tile, LiveMark Mark)> steps =
        [
            ($"- To review: {work.ToReview}", new(work.ToReview, w.Say("To review", "للمراجعة") + city), new("step", "review", "to review", "to review", "wait for a review", "waiting for a review", "to be reviewed", "تنتظر المراجعة")),
            ($"- Waiting for a crew: {work.Waiting}", new(work.Waiting, w.Say("Waiting for a crew", "تنتظر فريقا") + city), new("step", "waiting", "waiting for a crew", "wait for a crew", "waiting for a crew", "تنتظر فريقا")),
            ($"- Being fixed{whose}: {work.BeingFixed}", new(work.BeingFixed, w.Say("Being fixed", "قيد الإصلاح")), new("step", "fixing", "being fixed", "being fixed", "in progress", "being worked on", "قيد الإصلاح")),
            ($"- Finished{whose} and waiting for a check: {work.ToCheck}", new(work.ToCheck, w.Say("Waiting for a check", "تنتظر الفحص")), new("step", "check", "waiting for a check", "wait for a check", "waiting for a check", "to check", "تنتظر الفحص")),
            ($"- Checked and closed today{whose}: {work.DoneToday}", new(work.DoneToday, w.Say("Closed today", "أغلقت اليوم")), new("step", "done", "closed today", "closed today", "were closed today", "closed", "were closed", "done today", "fixed today", "were fixed today", "أغلقت", "أغلقت اليوم")),
        ];
        if (ask.Asker.Role != Statuses.AppUserRole.Reviewer)
        {
            int late = (await OrdersAsync("breach", supervisor)).Total, close = (await OrdersAsync("risk", supervisor)).Total;
            steps.Insert(4, ($"- Jobs past their deadline{whose}: {late}", new(late, w.Say("Late", "متأخرة")), LivePick.IsLate));
            steps.Insert(5, ($"- Jobs close to their deadline{whose}: {close}", new(close, w.Say("Close to the deadline", "قريبة من الموعد")), new("step", "close", "close to the deadline", "close to the deadline", "close to their deadline", "due soon", "قريبة من الموعد")));
        }
        var first = mine
            ? $"Your crews are fixing {Say.Count(work.BeingFixed, "job", "jobs")} now, and {Say.Count(work.ToCheck, "finished job waits", "finished jobs wait")} for your check. Reports without a crew are counted for the whole city, the others only for your crews."
            : $"{Say.Count(open, "report is", "reports are")} open in the city now{(steps.Find(s => s.Mark == LivePick.IsLate).Tile is { } past ? $", and {Say.Count(past.Number, "job is", "jobs are")} late" : "")}.";
        var pick = ask.Pick(steps.Select(s => s.Mark), "open, in numbers, numbers, happening, going on, status, situation, summary, overview, day, things, stand, step, going, waiting, work, " + JobWords
            + ", مفتوح, مفتوحة, يحدث, يجري, الوضع, ملخص, أرقام, يوم");
        var shown = pick.Sure ? steps.Where(s => pick.Takes([s.Mark])).ToList() : steps;
        // The numbers stand on the tiles. Given all of them, the model once wrote "4 jobs are late" when 4 reports waited for a crew and 48 jobs were late.
        var told = pick is { Sure: true, Asked.Count: > 0 } ? string.Join('\n', steps.Where(s => pick.Takes([s.Mark])).Select(s => s.Line)) : pick.Sure ? first : null;
        return new(string.Join('\n', steps.Select(s => s.Line).Prepend(first)), null, ask.Card(LiveShape.Tiles, Now) with { Tiles = shown.Select(s => s.Tile).ToList() }, pick.Sure,
            mine ? $"أعمال فرقك قيد الإصلاح: {work.BeingFixed}، وتنتظر فحصك: {work.ToCheck}." : $"البلاغات المفتوحة في المدينة الآن: {open}.", told);
    }

    private async Task<Found> ToReviewAsync(Ask ask)
    {
        var page = await reports.PageQueueAsync(Statuses.ReportStage.Review, null, null, 1, Looked);
        var (areaOf, kindOf) = ((await areas.ListAsync()).ToDictionary(a => a.Id, a => a.Name), (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name));
        var items = page.Items.Select(r => ReportItem(ask, r.Reference, r.Title, r.Priority, r.AreaId is { } id ? areaOf.GetValueOrDefault(id) : null, kindOf.GetValueOrDefault(r.CategoryId, ""), r.CreatedAt,
            $"{r.Reference} {Say.Title(r.Title)}, {r.Priority}, waiting {DurationText.Of(Now - r.CreatedAt)}")).ToList();
        // The rows stand in the order of the page, by priority: the oldest is said in words, or the model takes the first row for it.
        var oldest = await reports.OldestAsync(Statuses.ReportStage.Review);
        var pick = ask.Pick([.. LivePick.Priorities, .. Names(items)], "review, reviewed, reviewing, be reviewed, not reviewed, not reviewed yet, nobody has reviewed yet, nobody reviewed, new, open, wait, waits, waiting, yet, "
            + "مراجعة, تنتظر, ينتظر, جديد, جديدة, جديدا, " + JobWords, "oldest, longest, waiting longest, waits the longest, أقدم");
        return Listed(ask, pick, "reports to review", page.Total == 0 || oldest is null ? "No report waits for a review."
            : $"{Say.Count(page.Total, "report waits", "reports wait")} for a review. The oldest, waiting longest, is {oldest.Reference} {Say.Title(oldest.Title)}: {DurationText.Of(Now - oldest.CreatedAt)}. The list is sorted by priority, not by age.",
            items, page.Total, page.Total, "the one that waits the longest");
    }

    /// <summary>A report without a job. <paramref name="answerBy"/>: the time the city promised to answer in, when it is known.</summary>
    private Item ReportItem(Ask ask, string reference, string title, string priority, string? area, string category, DateTime sent, string line, DateTime? answerBy = null)
    {
        var (w, tooLong) = (ask.Words, answerBy < Now);
        List<LiveMark> marks = [LivePick.Priority(priority), .. LivePick.Area(area), OfCategory(category)];
        if (tooLong) marks.Add(TooLong);
        return new(line, new(CategoryLook.Icon(category), title, w.Join(area, w.Priority(priority), tooLong ? w.Say("past the time to answer", "تجاوز وقت الرد") : null), w.Waits(sent), tooLong ? LiveTone.Late : null, reference),
            marks, (Now - sent).TotalMinutes);
    }

    private static readonly LiveMark TooLong = new("time", "too_long", "past the time to answer", "too long", "waiting too long", "past the time to answer", "longer than the time to answer", "late", "overdue", "متأخر", "متأخرة");

    private async Task<Found> WaitingAsync(Ask ask)
    {
        var page = await overview.PageWaitingAsync(null, 1, Looked);
        var counts = await overview.CountWaitingAsync(Now);
        var items = page.Items.Select(r => ReportItem(ask, r.Reference, r.Title, r.Priority, r.Area, r.Category, r.CreatedAt,
            $"{r.Reference} {Say.Title(r.Title)}{In(r.Area)}, {r.Priority}, sent {DurationText.Of(Now - r.CreatedAt)} ago", r.AnswerBy)).ToList();
        var pick = ask.Pick([.. LivePick.Priorities, TooLong, .. Names(items)], "wait, waits, waiting, crew, a crew, crews, team, without a crew, have no crew, no crew yet, no crew, nobody, nobody working, nobody is working, working, yet, reviewed, assigned, not assigned, unassigned, "
            + "تنتظر, ينتظر, فريق, فريقا, بلا فريق, بدون فريق, " + JobWords, "oldest, longest, waiting longest, waits the longest, أقدم");
        return Listed(ask, pick, "reports waiting for a crew", page.Total == 0 ? "No report waits for a crew."
            : $"{Say.Count(page.Total, "report waits", "reports wait")} for a crew, {counts.TooLong} of them longer than the time to answer. The longest waiting comes first.", items, page.Total, page.Total, "the one that waits the longest");
    }

    private async Task<Found> CrewsAsync(Ask ask, int? supervisor)
    {
        var mine = supervisor is null ? null : (await teams.ListOpenAsync(t => t.SupervisorId == supervisor)).Select(t => t.Id).ToHashSet();
        var status = (await dashboard.ListTeamsAsync()).ToDictionary(t => t.TeamId, t => t.Status);
        var crews = (await trends.GetAsync()).Crews.Where(c => mine is null || mine.Contains(c.TeamId)).ToList();
        bool Free(CrewToday c) => status.GetValueOrDefault(c.TeamId) == "free";
        var free = crews.Count(Free);
        LiveMark isFree = new("now", "free", "free now", "free", "available", "متفرغ", "متفرغة", "متاح", "متاحة"), isBusy = new("now", "busy", "busy now", "busy", "مشغول", "مشغولة");
        var w = ask.Words;
        Item Row(CrewToday c)
        {
            var line = $"{c.Name} ({c.Department}, leader {c.Leader}): "
                + (Free(c) ? "free" : c.Status is null ? "has an emergency to go to" : $"busy, {WorkStatusText.Label(c.Status).ToLowerInvariant()}")
                + (c.Title is null || Free(c) ? "" : $", {Say.Title(c.Title)}{In(c.Area)}") + $", {Say.Count(c.Left, "job", "jobs")} left, {c.Done} handed in today";
            var small = Free(c) ? w.Join(w.Say($"leader {c.Leader}", $"القائد {c.Leader}"), w.Jobs(c.Left))
                : w.Join(c.Status is null ? w.Say("has an emergency to go to", "لديه حالة طارئة") : CrewStep(w, c.Status), c.Title, c.Area, w.Jobs(c.Left));
            return new(line, new(CategoryLook.Icon(c.Department), c.Name, small, Free(c) ? w.Say("Free", "متفرغ") : w.Say("Busy", "مشغول"), Free(c) ? LiveTone.Good : null),
                [LivePick.Crew(c.Name), OfDepartment(c.Department), Free(c) ? isFree : isBusy]);
        }
        var items = crews.OrderBy(c => !Free(c)).Select(Row).ToList();
        var pick = ask.Pick([isFree, isBusy, .. Names(items)], "crew, crews, team, teams, working on, work on, work, working, doing, leader, leaders, leads, lead, is leading, job, jobs, left, my crews, our crews, crews i check, فريق, فرق, يعمل, تعمل, قائد, يقود, أعمال");
        return Listed(ask, pick, "crews", crews.Count == 0 ? (supervisor is null ? "The city has no crew yet." : "You check no crew yet.")
            : $"{free} of {Say.Count(crews.Count, "crew is", "crews are")} free now, {crews.Count - free} busy.{(supervisor is null ? "" : " These are the crews you check.")}", items, crews.Count, null);
    }

    private static string CrewStep(LiveWords w, string status) => status switch
    {
        Statuses.WorkOrderStatus.OnWay => w.Say("on the way", "في الطريق"),
        Statuses.WorkOrderStatus.Arrived => w.Say("on site", "في الموقع"),
        _ => w.Say("working", "يعمل الآن"),
    };

    private Task<Paged<OrderRow>> OrdersAsync(string level, int? supervisor, int rows = 1) => overview.PageOpenOrdersAsync(null, level, Now, 1, rows, supervisor);

    private async Task<Found> JobsAsync(Ask ask, string level, int? supervisor)
    {
        var page = await OrdersAsync(level, supervisor, Looked);
        var breach = level == "breach";
        var (one, many) = breach ? ("job is late", "jobs are late") : ("job is close to its deadline", "jobs are close to their deadline");
        var whose = supervisor is null ? "in the city" : "with your crews";
        var first = page.Total == 0 ? $"No {one} {whose}." : $"{Say.Count(page.Total, one, many)} {whose}. {(breach ? "The one that is late the longest" : "The nearest deadline")} comes first.";
        if (supervisor is not null) first += $" In the whole city: {(await OrdersAsync(level, null)).Total}.";
        // Only ten rows are shown, so "which crews?" is answered from this line and not from the rows.
        if (breach && page.Total > 1)
        {
            var late = (await overview.ListOpenOrdersAsync()).Where(o => o.DueAt < Now && (supervisor is null || o.SupervisorId == supervisor)).ToList();
            if (late.Count == page.Total) first += $" By crew: {string.Join(", ", late.GroupBy(o => o.Team).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(12).Select(g => $"{g.Key} has {g.Count()}"))}.";
        }
        LiveMark dueToday = new("day", "today", "due today", "today", "due today", "اليوم"), dueTomorrow = new("day", "tomorrow", "due tomorrow", "tomorrow", "due tomorrow", "غدا");
        var items = page.Items.Select(o => JobItem(ask, o, breach ? [] : (AmmanTime.Today(o.DueAt).DayNumber - AmmanTime.Today(Now).DayNumber) switch { 0 => [dueToday], 1 => [dueTomorrow], _ => [] })).ToList();
        var pick = ask.Pick([.. LivePick.Priorities, .. LivePick.Steps, LivePick.IsEscalated, .. breach ? (LiveMark[])[] : [dueToday, dueTomorrow], .. Names(items)],
            breach ? "late, overdue, past, deadline, deadlines, missed, open, how late, متأخر, متأخرة, متأخرا, تأخر, تأخرت, تجاوز, تجاوزت, موعد, موعده, موعدها, مواعيد, " + JobWords
                : "close, near, nearly, almost, due, soon, due soon, late soon, will be late, will be late soon, deadline, deadlines, not late yet, about to be late, open, قريب, قريبة, قريبا, موعد, موعدها, مواعيد, نهائي, تتأخر, ستتأخر, قريبا, " + JobWords,
            breach ? "most late, most overdue, latest, longest, late the longest, late longest, the most late, الأكثر تأخرا, أكثر تأخرا" : "nearest, closest, soonest, next, first, most urgent deadline, أقرب");
        return Listed(ask, pick, breach ? $"late jobs {whose}" : $"jobs close to the deadline {whose}", first, items, page.Total, page.Total, breach ? "the one that is late the longest" : "the one with the nearest deadline");
    }

    private async Task<Found> ToCheckAsync(Ask ask, int? supervisor)
    {
        var jobs = (await overview.ListOpenOrdersAsync()).Where(o => o.Status == Statuses.WorkOrderStatus.Checking && (supervisor is null || o.SupervisorId == supervisor)).ToList();
        var items = jobs.Select(o => JobItem(ask, o)).ToList();
        var pick = ask.Pick([.. LivePick.Priorities, LivePick.IsLate, LivePick.IsEscalated, .. Names(items)], "check, checks, checked, be checked, approve, approved, approval, be approved, wait, waits, waiting, finished, done, ready, supervisor, must i check, "
            + "فحص, فحصي, تنتظر, ينتظر, منجز, منجزة, موافقة, موافقتي, " + JobWords);
        return Listed(ask, pick, "finished jobs", jobs.Count == 0 ? "No finished work waits for a check." : $"{Say.Count(jobs.Count, "finished job waits", "finished jobs wait")} for {(supervisor is null ? "a check by a supervisor" : "your check")}.",
            items, jobs.Count, jobs.Count);
    }

    private Item JobItem(Ask ask, OrderRow o, IReadOnlyList<LiveMark>? more = null)
    {
        var (w, late) = (ask.Words, o.DueAt < Now);
        List<LiveMark> marks = [LivePick.Priority(o.Priority), .. LivePick.Area(o.Area), LivePick.Crew(o.Team), OfDepartment(o.Department), OfCategory(o.Category), LivePick.Step(o.Status), .. more ?? []];
        if (late) marks.Add(LivePick.IsLate);
        if (o.Escalated) marks.Add(LivePick.IsEscalated);
        return new(Job(o), new(CategoryLook.Icon(o.Category), o.Title, w.Join(o.Area, w.Priority(o.Priority), w.Step(o.Status), o.Escalated ? w.Say("escalated", "مصعد إلى المدير") : null), w.Against(o.DueAt), Tone(o.CreatedAt, o.DueAt), o.Reference),
            marks, (Now - o.DueAt).TotalMinutes);
    }

    /// <summary>Late, or close to the deadline by the rule of the Deadlines page: less than a fifth of the time is left.</summary>
    private string? Tone(DateTime from, DateTime due) => due < Now ? LiveTone.Late : (due - Now) * 5 < due - from ? LiveTone.Soon : null;

    private string Job(OrderRow o) =>
        $"{o.Reference} {Say.Title(o.Title)}{In(o.Area)}, {o.Priority}, {o.Team}, {Due(o.DueAt)}, {WorkStatusText.Label(o.Status).ToLowerInvariant()}{(o.Escalated ? ", escalated to the manager" : "")}";

    private string Due(DateTime at) => at < Now ? $"{DurationText.Of(Now - at)} late" : $"due {AmmanTime.Label(at, Now)}";
    private static string In(string? area) => string.IsNullOrEmpty(area) ? "" : $" in {area}";

    private async Task<Found> ShiftsAsync(Ask ask, IReadOnlyList<Team> crews)
    {
        var (today, w) = (AmmanTime.Today(Now), ask.Words);
        var days = crews.Count > CrewsForAWeek ? 2 : 7;
        var plan = (await shifts.ListAsync(ask.Asker.CityId, today, today.AddDays(days - 1))).ToDictionary(p => (p.TeamId, p.Day));
        ShiftData? On(int team, int day) => plan.GetValueOrDefault((team, today.AddDays(day)));
        string Of(int team, int day)
        {
            var p = On(team, day);
            var hours = ShiftTimes.Words(p?.StartsAt, p?.EndsAt);
            return $"{day switch { 0 => "today", 1 => "tomorrow", _ => today.AddDays(day).ToString("dddd", CultureInfo.InvariantCulture) }} {ShiftTimes.Name(p?.Kind).ToLowerInvariant()}{(hours is null ? "" : $" ({hours})")}";
        }
        var many = Say.Count(crews.Count, "crew", "crews");
        var span = days == 7 ? "the next 7 days, today included" : "today and tomorrow";
        if (crews.Count == 0) return Plain(ask, "There is no crew to show.");
        if (!plan.Values.Any(p => crews.Any(c => c.Id == p.TeamId)))
            return Plain(ask, $"No shift is planned yet for {many} for {span}. So the plan cannot say who works and who is off.") with { LeadArabic = "لم يخطط أي دوام بعد لهذه الأيام." };
        string? Tone(ShiftData? p) => p?.Kind is Statuses.ShiftKind.Day or Statuses.ShiftKind.Evening ? LiveTone.Good : null;
        var first = $"The shift plan of {many} for {span}. It is a plan, not who is out now.";
        const string own = "crew, crews, team, teams, shift, shifts, plan, planned, planned for, when, schedule, this week, week, day, days, next days, free time, our crew, my crew, our crews, my crews, مناوبة, مناوبات, دوام, دوامنا, متى, فريق, فريقنا, فرق, جدول, أسبوع, أيام";
        LiveMark DayMark(int d) => new("day", $"{d}", Of(0, d).Split(' ')[0], d switch { 0 => ["today", "اليوم"], 1 => ["tomorrow", "غدا"], _ => [today.AddDays(d).ToString("dddd", CultureInfo.InvariantCulture), today.AddDays(d).ToString("dddd", CultureInfo.GetCultureInfo("ar-JO"))] });

        // One crew: a row for each day. The text stays one line, it has every day anyway.
        if (crews is [var crew] && days == 7)
        {
            var week = Enumerable.Range(0, days).Select(d => (Day: d, Plan: On(crew.Id, d))).ToList();
            var pick = ask.Pick(week.Select(d => DayMark(d.Day)).Append(LivePick.Crew(crew.Name)), "work, works, working, on shift, off, start, starts, begin, end, نعمل, يعمل, تعمل, نبدأ, عطلة, " + own);
            var rows = week.Where(d => pick.Asked.All(a => a.Kind == "crew") || pick.Asks("day", $"{d.Day}")).Select(d => new LiveRow("i-calendar", w.Join(w.Day(today.AddDays(d.Day))),
                w.Join(w.Hours(d.Plan?.StartsAt, d.Plan?.EndsAt), w.Date(AmmanTime.ToUtc(today.AddDays(d.Day).ToDateTime(TimeOnly.MinValue)))), w.Shift(d.Plan?.Kind), Tone(d.Plan))).ToList();
            return new($"{first}\n- {crew.Name}: {string.Join(", ", week.Select(d => Of(crew.Id, d.Day)))}", null, ask.Card(LiveShape.Rows, Now) with { Rows = rows }, pick.Sure);
        }

        // More crews: a row for each crew. The tag is the day that was asked for, or today.
        bool asksToday = Mentions(ask.Asked, DayMark(0)), asksTomorrow = Mentions(ask.Asked, DayMark(1));
        var day = asksTomorrow && !asksToday ? 1 : 0;
        LiveMark[] kinds =
        [
            new("shift", "works", $"planned to work {(day == 1 ? "tomorrow" : "today")}", "work", "works", "working", "on shift", "on duty", "يعمل", "تعمل", "يداوم", "تداوم"),
            new("shift", "day", "on the day shift", "day shift", "morning", "morning shift", "صباحي", "صباحية"), new("shift", "evening", "on the evening shift", "evening", "evening shift", "this evening", "مسائي", "مسائية"),
            new("shift", "on_call", "on call", "on call", "تحت الطلب"), new("shift", "off", "off", "off", "عطلة", "إجازة"), new("shift", "none", "not planned", "not planned"),
        ];
        var departmentOf = (await departments.ListAsync()).ToDictionary(d => d.Id, d => d.Name);
        Item Row(Team c)
        {
            var p = On(c.Id, day);
            var kind = p?.Kind ?? "none";
            List<LiveMark> marks = [LivePick.Crew(c.Name), OfDepartment(departmentOf.GetValueOrDefault(c.DepartmentId, "")), .. kinds.Where(k => k.Key == kind || k.Key == "works" && Tone(p) is not null)];
            var small = w.Join(Enumerable.Range(0, days).Select(d => (string?)$"{w.Day(today.AddDays(d))} {w.Hours(On(c.Id, d)?.StartsAt, On(c.Id, d)?.EndsAt) ?? w.Shift(On(c.Id, d)?.Kind).ToLowerInvariant()}").ToArray());
            return new($"{c.Name}: {string.Join(", ", Enumerable.Range(0, days).Select(d => Of(c.Id, d)))}", new(CategoryLook.Icon(departmentOf.GetValueOrDefault(c.DepartmentId, "")), c.Name, small, w.Shift(p?.Kind), Tone(p)), marks);
        }
        var items = crews.OrderBy(c => c.Name).Select(Row).ToList();
        // Both days and "who works" at once: a crew can work on one of them only, so that is not sure.
        var some = ask.Pick([.. asksToday && asksTomorrow ? [] : kinds, .. Names(items)], (days == 7 ? "" : "tomorrow, غدا, ") + (day == 1 ? "tomorrow, غدا, " : "") + own.Replace("this week, week, ", days == 7 ? "this week, week, " : ""));
        return Listed(ask, some, "crews in the plan", first, items, crews.Count, null);
    }

    private static bool Mentions(LiveAsked? asked, LiveMark mark) => asked is not null && mark.Phrases.Any(p => LivePick.Plain(asked.Question).Contains(LivePick.Plain(p), StringComparison.Ordinal));

    private async Task<Found> DecisionsAsync(Ask ask)
    {
        var escalated = (await overview.ListOpenOrdersAsync()).Where(o => o.Escalated).ToList();
        var closed = (await votes.GetBoardAsync(null)).Where(v => v.State == ProposalState.Closed).OrderBy(v => v.ClosesAt).ToList();
        LiveMark job = new("kind", "job", "escalated jobs", "job", "jobs", "escalated", "escalated job", "escalated jobs", "escalated to me", "أعمال", "مصعدة"), vote = new("kind", "vote", "closed votes", "vote", "votes", "closed vote", "closed votes", "تصويت", "تصويتات");
        var items = escalated.Select(o => JobItem(ask, o, [job])).Select(i => i with { Line = "Job " + i.Line })
            .Concat(closed.Select(v => new Item($"Vote {Say.Title(v.Question)}, closed {DurationText.Of(Now - v.ClosesAt)} ago, waits for a decision", VoteRow(ask, v), [vote], (Now - v.ClosesAt).TotalMinutes))).ToList();
        var pick = ask.Pick([job, vote, .. LivePick.Priorities, .. Names(items)], "wait, waits, waiting, decision, decisions, decide, to decide, must i decide, manager, anything, open, تنتظر, ينتظر, قرار, قراري, قرارات, مدير");
        return Listed(ask, pick, "things to decide", items.Count == 0 ? "Nothing waits for a decision."
            : $"{Say.Count(items.Count, "thing waits", "things wait")} for a decision: {Say.Count(escalated.Count, "escalated job", "escalated jobs")} and {Say.Count(closed.Count, "closed vote", "closed votes")}.", items, items.Count, items.Count);
    }

    // The result of an open vote stays secret, also for the manager: the board gives no numbers before it closes.
    private LiveRow VoteRow(Ask ask, ProposalCard v)
    {
        var w = ask.Words;
        var (small, tag, tone) = v.State switch
        {
            ProposalState.Open => (w.Say($"closes {w.Date(v.ClosesAt)}", $"يغلق في {w.Date(v.ClosesAt)}"), w.Say("Open", "مفتوح"), LiveTone.Good),
            ProposalState.Closed => (w.Say($"closed {w.Ago(v.ClosesAt)}, {Say.Count(v.TotalVotes ?? 0, "vote", "votes")}", $"أغلق {w.Ago(v.ClosesAt)}، الأصوات: {v.TotalVotes ?? 0}"), w.Say("To decide", "ينتظر القرار"), LiveTone.Soon),
            _ => (v.Decision?.Choice, w.Say("Decided", "تم القرار"), (string?)null),
        };
        return new("i-report-vote", v.Question, w.Join(small), tag, tone, Page: "/admin/community");
    }

    private async Task<Found> VotesAsync(Ask ask)
    {
        // A cancelled vote has no result and waits for nothing, so it is in no number.
        var all = (await votes.GetBoardAsync(null)).Where(v => v.State != ProposalState.Cancelled).ToList();
        if (all.Count == 0) return Plain(ask, "There are no records about this yet.");
        LiveMark isOpen = new("state", "open", "open", "open", "still open", "مفتوح", "مفتوحة"), isDecided = new("state", "decided", "decided", "decided", "already decided", "published", "تم قرارها"),
            waits = new("state", "closed", "waiting for a decision", "closed", "wait for a decision", "waits for a decision", "waiting for a decision", "waiting for my decision", "wait for my decision", "to decide", "تنتظر القرار", "تنتظر قرار", "تنتظر قراري", "مغلقة");
        List<ProposalCard> Of(ProposalState state) => all.Where(v => v.State == state).ToList();
        var (closed, open, decided) = (Of(ProposalState.Closed).OrderBy(v => v.ClosesAt).ToList(), Of(ProposalState.Open).OrderBy(v => v.ClosesAt).ToList(), Of(ProposalState.Decided).OrderByDescending(v => v.ClosesAt).ToList());
        string Result(ProposalCard v)
        {
            if (v.TotalVotes is not > 0 || v.Choices.MaxBy(c => c.Votes ?? 0) is not { } top) return "nobody voted";
            var voted = Say.Count(v.TotalVotes.Value, "vote", "votes");
            return v.Choices.Count(c => c.Votes == top.Votes) > 1 ? $"{voted}, no clear winner" : $"{voted}, {Say.Percent(top.Votes ?? 0, v.TotalVotes.Value)}% for {Say.Title(top.Label)}";
        }
        var items = closed.Select(v => new Item($"{Say.Title(v.Question)}, closed {DurationText.Of(Now - v.ClosesAt)} ago ({Result(v)}), waits for a decision", VoteRow(ask, v), [waits], (Now - v.ClosesAt).TotalMinutes))
            .Concat(open.Select(v => new Item($"{Say.Title(v.Question)}, open, closes on {Say.Date(v.ClosesAt)}. Its result is secret until then", VoteRow(ask, v), [isOpen], (Now - v.ClosesAt).TotalMinutes)))
            .Concat(decided.Select(v => new Item($"{Say.Title(v.Question)}, decided: {Say.Title(v.Decision?.Choice ?? "")} ({Result(v)})", VoteRow(ask, v), [isDecided], (Now - v.ClosesAt).TotalMinutes))).ToList();
        var pick = ask.Pick([isOpen, waits, isDecided], "vote, votes, voting, community, community votes, resident, residents, proposal, proposals, تصويت, تصويتات, سكان, مواطنين");
        return Listed(ask, pick, "votes", $"{Say.Count(closed.Count, "closed vote waits", "closed votes wait")} for a decision, {Say.Count(open.Count, "vote is", "votes are")} open and {Say.Count(decided.Count, "is", "are")} decided.", items, items.Count, null);
    }

    // The rows, the states and the bars are those of the Budget page.
    private async Task<Found> BudgetAsync(Ask ask)
    {
        var (plan, w) = (await budgets.GetAsync(budgets.ThisYear), ask.Words);
        if (plan.Rows.Count == 0) return Plain(ask, "This city has no departments yet, so there is no budget.");
        var planned = plan.Rows.Where(r => r.Budget is not null).ToList();
        var nothing = $"No cost is written down for {plan.Year} yet.";
        var gone = $"{plan.YearGone}% of the year is gone.";
        var first = planned.Count == 0 ? $"No department has a budget for {plan.Year} yet. {(plan.Spent == 0 ? nothing : $"{BudgetRules.Jod(plan.Spent)} is spent.")}"
            : plan.Left < 0 ? $"The departments are {BudgetRules.Jod(-plan.Left)} over their budgets together."
            : plan.Spent == 0 ? $"Everything is left: {BudgetRules.Jod(plan.Left)}. {nothing}" : $"{BudgetRules.Jod(plan.Left)} is left of the {plan.Year} budgets.";
        List<string> lines = [first, $"- All budgets together: {BudgetRules.Jod(plan.Budget)}. Spent by all departments: {BudgetRules.Jod(plan.Spent)}. {gone}"];
        string Line(BudgetRow r) => $"- {r.Short}: " + (r.Budget is not { } b ? $"no budget for {plan.Year} yet, {BudgetRules.Jod(r.Spent)} spent"
            : $"{BudgetRules.Jod(r.Spent)} of {BudgetRules.Jod(b)} spent{(b > 0 ? $", {r.Used}%" : "")}, {(r.Left < 0 ? $"{BudgetRules.Jod(-r.Left)} over its budget" : $"{BudgetRules.Jod(r.Left)} left")}{(r.State == MoneyState.TooFast ? ", spends too fast" : "")}");
        lines.AddRange(plan.Rows.Select(Line));
        if (await FactsAsync(ask.Asker.CityId, BriefingSections.Money, f => f.Id is "M8" or "M9") is { Length: > 0 } more) lines.Add(more);

        LiveMark[] states =
        [
            new("state", nameof(MoneyState.Over), "over its budget", "over", "over budget", "over its budget", "over their budget", "over their budgets", "تجاوزت", "تجاوز"),
            new("state", nameof(MoneyState.TooFast), "spends too fast", "too fast", "spend too fast", "spends too fast", "spending too fast"),
            new("state", nameof(MoneyState.NoBudget), "no budget yet", "no budget", "no budget yet", "without a budget", "still without a budget", "بلا ميزانية", "بدون ميزانية"),
        ];
        var pick = ask.Pick([.. states, .. plan.Rows.Select(r => OfDepartment(r.Name))], $"budget, budgets, money, cost, costs, spent, spend, spends, spending, left, remaining, remains, go, going, doing, used, use, total, together, department, departments, jod, dinar, year, this year, {plan.Year}, "
            + "ميزانية, ميزانيات, بقي, تبقى, متبقي, مال, أموال, صرف, صرفنا, أنفقنا, دينار, سنة, عام, قسم, أقسام, هذا العام, هذه السنة");
        var some = pick.Sure ? plan.Rows.Where(r => pick.Takes([OfDepartment(r.Name), .. states.Where(s => s.Key == r.State.ToString())])).ToList() : plan.Rows;
        var text = Fit(lines, bullets: false);
        if (some.Count == 0) return Plain(ask, text);
        // About some departments: the first sentence is about them too, or it says another number than the card.
        var part = some.Count < plan.Rows.Count;
        if (part)
        {
            var one = some[0];
            first = some.Count > 1 ? $"{some.Count} of the {plan.Rows.Count} departments: {string.Join(", ", some.Select(r => r.Short))}."
                : one.Budget is null ? $"{one.Short} has no budget for {plan.Year} yet." : one.Left < 0 ? $"{one.Short} is {BudgetRules.Jod(-one.Left)} over its budget."
                : $"{one.Short} has {BudgetRules.Jod(one.Left)} left.{(one.Spent == 0 ? " " + nothing : "")}";
            text = Fit([first, .. some.Select(Line)], bullets: false);
        }
        // For the city as a whole the model gets only the totals and who is over. From the whole list it once wrote the budget where the rest belonged.
        var told = part || !pick.Sure ? text : Fit([.. lines.Take(2), .. some.Where(r => r.Left < 0).Select(Line)], bullets: false);
        var counted = some.Where(r => r.Budget is not null).ToList();
        decimal budget = counted.Sum(r => r.Budget ?? 0), spent = counted.Sum(r => r.Spent), left = budget - spent, without = some.Where(r => r.Budget is null).Sum(r => r.Spent);
        var (jod, year) = (w.Say("JOD", "دينار"), w.Say(gone, $"مضى {plan.YearGone}% من السنة."));
        string Cost(decimal amount) => $"{BudgetRules.Amount(amount)} {jod}";
        var none = w.Say(nothing, $"لا توجد تكاليف مسجلة لسنة {plan.Year} بعد.");
        LivePart Part(BudgetRow r) => new(r.Short,
            r.Budget is null ? (r.Spent == 0 ? w.Say("No budget yet", "بلا ميزانية بعد") : w.Say($"No budget yet, {Cost(r.Spent)} spent", $"بلا ميزانية بعد، صرف {Cost(r.Spent)}"))
                : r.Left < 0 ? w.Say($"{Cost(-r.Left)} over", $"تجاوز {Cost(-r.Left)}") : w.Say($"{Cost(r.Left)} left", $"بقي {Cost(r.Left)}"),
            r.Budget is null ? null : r.Budget == 0 && r.Spent > 0 ? 100 : Math.Min(100, r.Used),
            r.State switch { MoneyState.Over or MoneyState.NothingLeft => LiveTone.Late, MoneyState.TooFast => LiveTone.Soon, _ => null });
        var card = ask.Card(LiveShape.Money, Now) with
        {
            Big = BudgetRules.Amount(counted.Count == 0 ? without : Math.Abs(left)),
            Unit = counted.Count == 0 ? w.Say("JOD spent", "دينار صرف") : left < 0 ? w.Say("JOD over", "دينار فوق الميزانية") : w.Say("JOD left", "دينار متبق"),
            Say = string.Join(' ', new[]
            {
                counted.Count == 0 ? w.Say("No budget yet.", "بلا ميزانية بعد.") : null,
                spent + without == 0 ? none : counted.Count == 0 ? null : w.Say($"{BudgetRules.Amount(spent)} of {Cost(budget)} spent.", $"صرف {BudgetRules.Amount(spent)} من {Cost(budget)}."),
                counted.Count > 0 && without > 0 ? w.Say($"{Cost(without)} more by departments without a budget.", $"و{Cost(without)} من أقسام بلا ميزانية.") : null,
                year,
            }.OfType<string>()),
            Parts = some.Select(Part).ToList(),
        };
        var leadArabic = counted.Count == 0 ? $"لا ميزانية لسنة {plan.Year} بعد." : left < 0 ? $"تجاوز الصرف الميزانية بمقدار {Cost(-left)}." : $"بقي {Cost(left)}{(spent + without == 0 ? $". {none}" : " من الميزانية.")}";
        return new(text, null, card, pick.Sure, part ? $"{string.Join("، ", some.Select(r => r.Short))}: {leadArabic}" : leadArabic, told);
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

    private async Task<Found> ReportAsync(Ask ask, string? number)
    {
        if (ReportNumber().Match(number ?? "") is not { Success: true } found) return Plain(ask, "Write the number of the report, like RN-2026-0123, and ask again.");
        var end = $"{(found.Groups["year"].Success ? found.Groups["year"].Value : "")}-{found.Groups["n"].Value.PadLeft(4, '0')}";
        var matches = await reports.ListAsync(r => r.MunicipalityId == ask.Asker.CityId && r.Reference.EndsWith(end));
        // The same words for "no such report" and "another city's report": nobody learns that it exists.
        if (matches.MaxBy(r => r.CreatedAt) is not { } hit || await reports.GetWithDetailsAsync(hit.Id) is not { } r) return Plain(ask, "There is no report with this number in your city.");

        List<string> lines =
        [
            $"Report {r.Reference} {Say.Title(r.Title)}{In(r.Area?.Name)}: {Stage(r.Stage)}.",
            $"- Kind: {r.Category.Name}. Priority: {r.Priority}.", $"- Sent {AmmanTime.Label(r.CreatedAt, Now)}, {DurationText.Of(Now - r.CreatedAt)} ago.",
        ];
        var w = ask.Words;
        var row = new LiveRow(CategoryLook.Icon(r.Category.Name), r.Title, w.Join(r.Area?.Name, w.Priority(r.Priority)), w.Stage(r.Stage), r.Stage == Statuses.ReportStage.Closed ? LiveTone.Good : null, r.Reference);
        if ((await overview.ListOpenOrdersAsync()).FirstOrDefault(o => o.ReportId == r.Id) is { } job)
        {
            row = JobItem(ask, job).Row;
            lines.Add($"- Crew: {job.Team} ({job.Department}, leader {job.Leader}), {WorkStatusText.Label(job.Status).ToLowerInvariant()}. Deadline: {Due(job.DueAt)}.");
            if (job.ReworkCount > 0) lines.Add($"- Sent back to the crew {Say.Count(job.ReworkCount, "time", "times")}.");
            if (job.Escalated) lines.Add("- Escalated: it waits for the manager's decision.");
        }
        lines.AddRange((await history.GetHistoryAsync(r.Id) ?? []).TakeLast(5).Select(h => $"- {AmmanTime.Label(h.At, Now)}: {OneLine(h.What)}"));
        return new(Fit(lines, bullets: false), null, ask.Card(LiveShape.Rows, Now) with { Rows = [row] });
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

    private async Task<Found> MyTasksAsync(Ask ask)
    {
        if (await teams.FindForMemberAsync(ask.Asker.UserId) is null) return Plain(ask, "You are in no crew yet, so there are no jobs to show.");
        var list = await tasks.GetTasksAsync(ask.Asker.UserId, allCrews: false);
        // The same order as on the page: the job to do now, then the others.
        var todo = list.Todo;
        var w = ask.Words;
        // The number and the reason are those of the page. What the row says already (late, how long is left, sent back) is not said twice.
        Item Row(TaskCard t, int place) => new(
            $"{t.Report.Reference} {Say.Title(t.Report.Title)}{In(t.AreaName)}, {(t.Turn is { } turn ? $"number {turn.Number}, " : "")}{t.Report.Priority}, {(t.DueAt < Now ? "" : "not late, ")}{Due(t.DueAt)}, {WorkStatusText.Label(t.Order.Status).ToLowerInvariant()}{t.Turn?.Reason switch { CrewReason.Close => ", close to the crew", CrewReason.Paused => ", paused for an emergency", _ => "" }}",
            new(CategoryLook.Icon(t.Category), t.Turn is null ? t.Report.Title : $"{t.Turn.Number}. {t.Report.Title}",
                w.Join(t.Turn?.Reason switch { CrewReason.Emergency => w.Say("emergency", "حالة طارئة"), CrewReason.Paused => w.Say("paused for an emergency", "متوقف بسبب حالة طارئة"), CrewReason.Close => w.Say("close to you", "قريب منك"), _ => null },
                    t.AreaName, t.Turn?.Reason == CrewReason.Emergency ? null : w.Priority(t.Report.Priority), w.Step(t.Order.Status)), w.Against(t.DueAt), Tone(t.Order.CreatedAt, t.DueAt), t.Report.Reference, $"/team/task/{t.Order.Id}"),
            [LivePick.Priority(t.Report.Priority), .. LivePick.Area(t.AreaName), LivePick.Step(t.Order.Status), .. t.DueAt < Now ? (LiveMark[])[LivePick.IsLate] : []], -place);
        var (toDo, checking) = (todo.Select(Row).ToList(), list.Checking.Select(Row).ToList());
        var pick = ask.Pick([.. LivePick.Priorities, .. LivePick.Steps, LivePick.IsLate, .. Names(toDo.Concat(checking))], "crew, our crew, my crew, crews, team, open, left, to do, must we do, should we do, start, فريق, فريقنا, أعمالنا, مهامنا, " + JobWords,
            "next, first, do now, do next, start with, now first, التالي, التالية, أولا");
        // Work the crew handed in is not in the list to do. A question about it gets those jobs.
        var handedIn = pick.Asks("step", Statuses.WorkOrderStatus.Checking);
        if (handedIn) toDo = checking;
        return Listed(ask, pick, handedIn ? "jobs your crew handed in" : "jobs your crew has to do", $"{list.TeamName}: {Say.Count(todo.Count, "job", "jobs")} to do, {todo.Count(t => t.DueAt < Now)} late. {Say.Count(list.Checking.Count, "job waits", "jobs wait")} for a check. Handed in today: {list.DoneToday}."
            + (todo.Count == 0 || handedIn ? "" : " The one to do now comes first."), toDo, toDo.Count, toDo.Count, "the one to do now");
    }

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
