using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One open job as the Deadlines page shows it. <paramref name="Level"/> is ok, risk (under 20% of the time is left) or breach.</summary>
public sealed record SlaLine(OrderRow Order, string Level, string StatusLabel)
{
    /// <summary>The deadline in Jordan time, relative to today: "Today, 3:00 pm", "Tomorrow, 9:30 am", "12 Dec, 2:00 pm".</summary>
    public string Deadline { get; init; } = "";

    public static SlaLine From(OrderRow o, DateTime now)
    {
        var total = Math.Max(1, (o.DueAt - o.CreatedAt).TotalMinutes);
        var left = (o.DueAt - now).TotalMinutes;
        var level = left < 0 ? "breach" : left < 0.2 * total ? "risk" : "ok";
        var label = o.Status switch
        {
            Statuses.WorkOrderStatus.Assigned => "Assigned",
            Statuses.WorkOrderStatus.OnWay => "On the way",
            Statuses.WorkOrderStatus.Arrived => "On site",
            Statuses.WorkOrderStatus.InProgress => "In progress",
            Statuses.WorkOrderStatus.Checking => "Being checked",
            Statuses.WorkOrderStatus.SentBack => "Sent back",
            _ => o.Status,
        };
        var due = AmmanTime.Label(o.DueAt, now);
        return new SlaLine(o, level, label) { HoursLeft = left / 60, Deadline = due.Length == 0 ? due : char.ToUpperInvariant(due[0]) + due[1..] };
    }

    // The time bar: full at 12 hours or more, and never too thin to see.
    private const double FullBarHours = 12;
    public double HoursLeft { get; init; }
    public double Bar => Math.Clamp(Math.Abs(HoursLeft) / FullBarHours * 100, 1.5, 100);
    /// <summary>"57 min left", "1 h 10 min late".</summary>
    public string LeftText => $"{DurationText.Of(TimeSpan.FromHours(HoursLeft))} {(HoursLeft < 0 ? "late" : "left")}";
    public string Priority => Order.Priority;
    public string PriorityLabel => char.ToUpperInvariant(Order.Priority[0]) + Order.Priority[1..];
}

/// <summary>The Deadlines page. <paramref name="SupervisorId"/> is the supervisor who looks at it, or null for a manager or super admin.</summary>
public sealed record SlaPage(
    Paged<SlaLine> Lines, OrderCounts Counts, IReadOnlyList<SlaTarget> Targets, double? OnTimePercent,
    int? SupervisorId, bool CanEditTargets)
{
    /// <summary>A supervisor acts on the jobs of their own crews only; a manager may move any deadline.</summary>
    public bool CanGiveTime(SlaLine l) => SupervisorId is null || l.Order.SupervisorId == SupervisorId;
    /// <summary>Only the supervisor of the crew escalates, and only while no escalation waits.</summary>
    public bool CanEscalate(SlaLine l) => l.Order.SupervisorId == SupervisorId && !l.Order.Escalated;
    public int Count(string level) => level switch { "breach" => Counts.Late, "risk" => Counts.Close, _ => Counts.OnTrack };
}
