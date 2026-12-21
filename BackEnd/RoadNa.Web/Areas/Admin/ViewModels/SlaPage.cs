using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>One open work order as the SLA table shows it: its service level now, the words for it, and the badge classes.</summary>
public sealed record SlaLine(OrderRow Order, string Level, string TimeText, string BadgeClass, string BarClass, double Used, string StatusLabel, string StatusChip)
{
    /// <summary>The deadline in Jordan time, relative to today: "Today, 3:00 pm", "Tomorrow, 9:30 am", "12 Dec, 2:00 pm".</summary>
    public string Deadline { get; init; } = "";

    public static SlaLine From(OrderRow o, DateTime now)
    {
        var total = Math.Max(1, (o.DueAt - o.CreatedAt).TotalMinutes);
        var left = (o.DueAt - now).TotalMinutes;
        var used = Math.Clamp(1 - left / total, 0, 1);
        var (level, badge, bar) = left < 0 ? ("breach", "sla-badge sla-badge--breach", "progress progress--red")
            : left < 0.2 * total ? ("risk", "sla-badge sla-badge--risk", "progress progress--amber")
            : ("ok", "sla-badge", "progress");
        var (label, chip) = o.Status switch
        {
            Statuses.WorkOrderStatus.Assigned => ("Assigned", "chip--assigned"),
            Statuses.WorkOrderStatus.OnWay => ("On the way", "chip--assigned"),
            Statuses.WorkOrderStatus.Arrived => ("On site", "chip--progress"),
            Statuses.WorkOrderStatus.InProgress => ("In progress", "chip--progress"),
            Statuses.WorkOrderStatus.Checking => ("Being checked", "chip--validated"),
            Statuses.WorkOrderStatus.SentBack => ("Sent back", "chip--escalated"),
            _ => (o.Status, "chip--closed"),
        };
        var due = AmmanTime.Label(o.DueAt, now);
        return new SlaLine(o, level, Words(left), badge, bar, used, label, chip) { Deadline = due.Length == 0 ? due : char.ToUpperInvariant(due[0]) + due[1..] };
    }

    // "6 h overdue", "52 min left", "6 d left"
    private static string Words(double minutesLeft)
    {
        var late = minutesLeft < 0;
        var m = Math.Abs(minutesLeft);
        var amount = m < 60 ? $"{Math.Max(1, (int)m)} min" : m < 48 * 60 ? $"{(int)(m / 60)} h" : $"{(int)(m / 1440)} d";
        return late ? $"{amount} overdue" : $"{amount} left";
    }

    public string Priority => Order.Priority;
    public string PriorityLabel => char.ToUpperInvariant(Order.Priority[0]) + Order.Priority[1..];
}

/// <summary>The SLA &amp; work orders screen.</summary>
public sealed record SlaPage(
    IReadOnlyList<SlaLine> Lines, IReadOnlyList<SlaTarget> Targets, double? OnTimePercent,
    bool CanEscalate, bool CanEditTargets, bool ViewOnly)
{
    public int Count(string level) => Lines.Count(l => l.Level == level);
}
