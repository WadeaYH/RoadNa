using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.LiveRecords;

/// <summary>One list RoadNa AI may ask the website for. <see cref="About"/> tells the model when to choose it.</summary>
/// <param name="Name">For people: the source under an answer is called "Live records: late jobs".</param>
public sealed record LiveListKind(string Key, string Name, string About, string[] Roles);

/// <summary>Who may ask for which list. The roles are never wider than those of the pages that show the same records.</summary>
public static class LiveLists
{
    public const string Today = "today", ToReview = "to_review", Waiting = "waiting_for_crew", Crews = "crews", Report = "one_report", Late = "late_jobs",
        Close = "close_to_deadline", ToCheck = "work_to_check", Shifts = "shifts", Decisions = "decisions", Budget = "budget", Votes = "votes",
        Volunteers = "volunteers", Trends = "trends", MyTasks = "my_tasks", MyShift = "my_shift";

    private const string Reviewer = Statuses.AppUserRole.Reviewer, Supervisor = Statuses.AppUserRole.Supervisor, Manager = Statuses.AppUserRole.Manager,
        Leader = Statuses.AppUserRole.TeamLeader, Member = Statuses.AppUserRole.TeamMember;

    /// <summary>The super admin may ask for everything the manager may, in the city they work in.</summary>
    public static readonly IReadOnlyList<LiveListKind> All =
    [
        new(Today, "today in numbers", "how many reports or jobs stand at each step now: to review, waiting for a crew, being fixed, to check, done today, and how many are open", [Reviewer, Supervisor, Manager]),
        new(ToReview, "reports to review", "new reports that still need a review by a reviewer: how many, the oldest, the critical ones", [Reviewer, Manager]),
        new(Waiting, "reports waiting for a crew", "reviewed reports that have no crew yet, so nobody is working on them: how many, which ones, how long they wait", [Reviewer, Manager]),
        new(Crews, "crews now", "which crews are free or busy now, what each crew works on, who leads it", [Reviewer, Supervisor, Manager]),
        new(Late, "late jobs", "late or overdue jobs, reports or repairs, past their deadline: how many, which ones, how late, and which crews have the late jobs", [Supervisor, Manager]),
        new(Close, "jobs close to the deadline", "jobs that are not late yet but soon will be, due soon", [Supervisor, Manager]),
        new(ToCheck, "work to check", "finished work that waits for the supervisor to check or approve it", [Supervisor, Manager]),
        new(Shifts, "shifts of the crews", "the shift plan of the crews: who works today, tomorrow, this week, who is on call or off", [Supervisor, Manager]),
        new(Decisions, "decisions waiting for the manager", "what waits for the manager's decision: escalated jobs and closed votes", [Manager]),
        new(Budget, "budget and costs", "money of this year: budgets, spending and what is left by department, the most expensive repair", [Manager]),
        new(Votes, "community votes", "votes of the residents that are open, closed or waiting for a decision", [Manager]),
        new(Volunteers, "volunteer work", "volunteer ads, applications (طلبات) and offers of help (عروض) that wait for an answer, volunteer hours", [Manager]),
        new(Trends, "trends", "this week against last week, on-time work of the last 30 days, ratings, busiest area, most common problem, what the crews finished yesterday", [Manager]),
        new(Report, "one report", "one report by its number, like RN-2026-0123: its status, crew, deadline and history", [Reviewer, Supervisor, Manager]),
        new(MyTasks, "your crew's jobs", "the jobs of this person's own crew: what to do next, what is late, what waits for a check, what is done today", [Leader, Member]),
        new(MyShift, "your crew's shifts", "when this person's own crew works: today, tomorrow, the next days, on call or off", [Leader, Member]),
    ];

    public static IEnumerable<LiveListKind> For(string role) => All.Where(l => l.Roles.Contains(role == Statuses.AppUserRole.Admin ? Manager : role));
}
