using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.ViewModels;

/// <summary>The crew's list. <see cref="CanAct"/> is false for people who only look (supervisor, manager, super admin).</summary>
public sealed record TasksPage(TaskList List, DateTime Now, bool IsLeader, bool CanAct);

/// <summary>One job. <see cref="IsLeader"/> decides who may submit the work or give the job back.</summary>
public sealed record TaskPage(TaskDetail Detail, DateTime Now, bool IsLeader, bool CanAct);

/// <summary>
/// Today: what to do first. A sent-back job comes first (the alert), then the next job to move on (the large card),
/// then the jobs already being worked on, and the whole day as a route in the order of the list.
/// </summary>
/// <see cref="IsLeader"/>: only the team leader moves a job to its next step; a member sees who does.
public sealed record TodayPage(TaskList List, CrewView? Crew, DateTime Now, bool CanAct, bool IsLeader = false)
{
    private static readonly string[] MoveOn = [Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Assigned];
    public const int RouteStops = 6;

    public IReadOnlyList<TaskCard> SentBack => List.Todo.Where(c => c.Order.Status == Statuses.WorkOrderStatus.SentBack).ToList();
    /// <summary>The job to move on now: one already on the way or on site before a new one.</summary>
    public TaskCard? Next => List.Todo.Where(c => MoveOn.Contains(c.Order.Status)).OrderBy(c => Array.IndexOf(MoveOn, c.Order.Status)).FirstOrDefault();
    public IReadOnlyList<TaskCard> Working => List.Todo.Where(c => c.Order.Status == Statuses.WorkOrderStatus.InProgress).ToList();
    public IReadOnlyList<TaskCard> Route => List.Todo.Take(RouteStops).ToList();
    public string LeaderFirstName => Crew?.Leader?.FirstName ?? "Your leader";
    public bool IsEmpty => List.Todo.Count == 0 && List.Checking.Count == 0 && List.Done.Count == 0;
}

/// <summary>The crew page: the signed-in member's crew, or for a supervisor or manager the crews they can look at.</summary>
public sealed record CrewPage(IReadOnlyList<CrewView> Crews, bool CanAct);

/// <summary>The crew member's own account page.</summary>
public sealed record CrewProfilePage(StaffProfileView Profile);

/// <summary>One card on a crew list: the job, the time line under it ("Today, 3:00 pm", "Sent 2 hr ago") and an optional flag ("Next up").</summary>
public sealed record TaskCardModel(TaskCard Card, string When, bool Late = false, string? Flag = null, bool Directions = true)
{
    public static string Cap(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Open jobs show the due time (red once late) and Directions; checked and approved jobs show when they were sent or approved.</summary>
    public static TaskCardModel For(TaskCard card, DateTime now, string? flag = null)
    {
        var o = card.Order;
        return o.Status switch
        {
            Statuses.WorkOrderStatus.Checking => new(card, $"Sent {TimeAgo.Since(card.SubmittedAt ?? o.CreatedAt, now)}", Flag: flag, Directions: false),
            Statuses.WorkOrderStatus.Approved => new(card, $"Approved {TimeAgo.Since(card.ApprovedAt ?? o.CreatedAt, now)}", Flag: flag, Directions: false),
            _ => new(card, $"Due {AmmanTime.Label(o.DueAt, now)}", o.DueAt < now, flag),
        };
    }
}
