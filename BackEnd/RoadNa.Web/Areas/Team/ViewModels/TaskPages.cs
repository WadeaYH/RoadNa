using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.ViewModels;

/// <summary>The crew's list. <see cref="CanAct"/> is false for people who only look (supervisor, manager, super admin).</summary>
public sealed record TasksPage(TaskList List, DateTime Now, bool IsLeader, bool CanAct);

/// <summary>Team tasks as the supervisor, the manager and the super admin see it.</summary>
public sealed record StaffTasksPage(StaffTaskList List, DateTime Now)
{
    /// <summary>"Number 2 in their order, 2 h left". Late, sent back and an emergency stand in the row already.</summary>
    public static string Place(CrewTurn turn, DateTime now) =>
        $"Number {turn.Number} in their order{(turn.Reason is CrewReason.Soon or CrewReason.Paused or CrewReason.Close ? $", {turn.Words(now, forStaff: true)!.ToLowerInvariant()}" : "")}";
}

/// <summary>One job. <see cref="IsLeader"/> decides who may submit the work or give the job back. <see cref="Talk"/>: the messages, only for the crew itself.</summary>
public sealed record TaskPage(TaskDetail Detail, DateTime Now, bool IsLeader, bool CanAct, JobTalk? Talk = null, int Me = 0)
{
    /// <summary>The leader may remove every photo that may go, a member their own. The service checks it again.</summary>
    public bool MayRemove(TaskPhoto photo) => CanAct && photo.Stays is null && (IsLeader || photo.TakenById == Me);
}

/// <summary>
/// Today: the one job to do now as the biggest thing on the page (<see cref="TaskList.Focus"/>), then the next jobs in order.
/// </summary>
/// <see cref="IsLeader"/>: only the team leader moves a job to its next step; a member sees who does.
public sealed record TodayPage(TaskList List, CrewView? Crew, DateTime Now, bool CanAct, bool IsLeader = false)
{
    public const int NextJobs = 5;

    public FocusJob? Focus => List.Focus is { } c ? new(c, Now, CanAct ? StepOf(c) : null, CanAct) : null;
    private CrewStep? StepOf(TaskCard c) => CrewStep.For(c.Order.Status, IsLeader, c.HasBefore, c.HasNewAfter, c.Reworked, LeaderFirstName, CrewText.ShortName(List.SupervisorName));

    /// <summary>"2 jobs done, 2 to go".</summary>
    public string Headline
    {
        get
        {
            var (done, todo) = (List.DoneToday, List.Todo.Count);
            var words = $"{done} {(done == 1 ? "job" : "jobs")} done";
            return (done, todo) switch
            {
                (0, 0) => "Nothing to do now",
                (0, _) => $"{todo} {(todo == 1 ? "job" : "jobs")} to do",
                (_, 0) => $"{words}, none left",
                _ => $"{words}, {todo} to go",
            };
        }
    }
    public string LeaderFirstName => Crew?.Leader?.FirstName ?? "Your leader";
    /// <summary>What an open page compares with later: each job with its reason and its deadline (js/crew/order.js).</summary>
    public string OrderKey => CrewOrderKey.Of(List);
    public bool IsEmpty => List.Todo.Count == 0 && List.Checking.Count == 0 && List.Done.Count == 0;
}

/// <summary>"12:late:29450" for each job, in order. Only for the script that says when the order changed while the page is open.</summary>
public static class CrewOrderKey
{
    public static string Of(TaskList list) => string.Join(' ', list.Todo.Select(c =>
        $"{c.Order.Id}:{(c.Turn?.Reason is { } why ? why.ToString().ToLowerInvariant() : "none")}:{new DateTimeOffset(c.DueAt, TimeSpan.Zero).ToUnixTimeSeconds() / 60}"));
}

/// <summary>The crew page: the signed-in member's crew, or for a supervisor or manager the crews they can look at.</summary>
public sealed record CrewPage(IReadOnlyList<CrewView> Crews, bool CanAct, int Me = 0);

/// <summary>The crew member's own account page.</summary>
/// <summary>The crew member's own page. <see cref="Crew"/> is null for someone who is in no crew.</summary>
public sealed record CrewProfilePage(StaffProfileView Profile, RoadNa.Web.Services.Work.CrewView? Crew = null, int Finished = 0);

/// <summary>One card on a crew list: the job, the time line under it ("Today, 3:00 pm", "Sent 2 hr ago") and an optional flag ("Next up").</summary>
public sealed record TaskCardModel(TaskCard Card, DateTime Now, string When, bool Late = false, string? Flag = null, bool Directions = true)
{
    public static string Cap(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Open jobs show the due time (red once late) and Directions; checked and approved jobs show when they were sent or approved.</summary>
    public static TaskCardModel For(TaskCard card, DateTime now, string? flag = null)
    {
        var o = card.Order;
        return o.Status switch
        {
            Statuses.WorkOrderStatus.Checking => new(card, now, $"Sent {TimeAgo.Since(card.SubmittedAt ?? o.CreatedAt, now)}", Flag: flag, Directions: false),
            Statuses.WorkOrderStatus.Approved => new(card, now, $"Approved {TimeAgo.Since(card.ApprovedAt ?? o.CreatedAt, now)}", Flag: flag, Directions: false),
            _ => new(card, now, $"Due {AmmanTime.Label(card.DueAt, now)}", card.DueAt < now, flag),
        };
    }
}
