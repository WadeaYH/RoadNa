using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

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
    public double Bar => BarOf(HoursLeft);
    public static double BarOf(double hoursLeft) => Math.Clamp(Math.Abs(hoursLeft) / FullBarHours * 100, 1.5, 100);
    /// <summary>"57 min left", "1 h 10 min late".</summary>
    public string LeftText => $"{DurationText.Of(TimeSpan.FromHours(HoursLeft))} {(HoursLeft < 0 ? "late" : "left")}";
    public string Priority => Order.Priority;
    public string PriorityLabel => char.ToUpperInvariant(Order.Priority[0]) + Order.Priority[1..];
}

/// <summary>One report without a crew: how much of the promised time to answer is left, and who already asked for a crew.</summary>
public sealed record WaitingLine(WaitingRow Report, string Level, double HoursLeft, string Sent, string? AskedBy, string? AskedAt, bool CanAsk)
{
    public static WaitingLine From(WaitingRow r, DateTime now)
    {
        var total = Math.Max(1, (r.AnswerBy - r.CreatedAt).TotalMinutes);
        var left = (r.AnswerBy - now).TotalMinutes;
        return new WaitingLine(r, left < 0 ? "breach" : left < 0.2 * total ? "risk" : "ok", left / 60, AmmanTime.Label(r.CreatedAt, now),
            r.AskBody is null ? null : CrewAsk.Asker(r.AskBody), r.AskedAt is { } at ? AmmanTime.Label(at, now) : null, CrewAsk.MayAsk(r.AskedAt, now));
    }

    public double Bar => SlaLine.BarOf(HoursLeft);
    /// <summary>"18 h left to answer", "2 days too long".</summary>
    public string LeftText => $"{DurationText.Of(TimeSpan.FromHours(HoursLeft))} {(HoursLeft < 0 ? "too long" : "left to answer")}";
}

/// <summary>The Deadlines page. <paramref name="SupervisorId"/> is the supervisor who looks at it, or null for a manager or super admin.</summary>
public sealed record SlaPage(
    Paged<SlaLine> Lines, OrderCounts Counts, IReadOnlyList<SlaTarget> Targets, double? OnTimePercent,
    int? SupervisorId, bool CanEditTargets)
{
    /// <summary>?show= of the reports without a crew.</summary>
    public const string NoCrew = "none";
    /// <summary>?show= of the jobs that are not sent for a check yet. For a supervisor: those of their own crews. The Work board opens it.</summary>
    public const string Fixing = "fixing";

    /// <summary>The reports without a crew, only when that list is open.</summary>
    public Paged<WaitingLine>? Waiting { get; init; }
    public WaitingCounts WaitingCounts { get; init; } = new(0, 0);
    /// <summary>False: nobody in this city would read "Ask for a crew", so the page says so instead.</summary>
    public bool HasReviewer { get; init; } = true;
    public bool CanOpenAccounts { get; init; }
    /// <summary>The finished jobs of the last six months: by month and by priority.</summary>
    public OnTimeFigures OnTime { get; init; } = new([], []);
    /// <summary>A supervisor acts on the jobs of their own crews only; a manager may move any deadline.</summary>
    public bool CanGiveTime(SlaLine l) => SupervisorId is null || l.Order.SupervisorId == SupervisorId;
    /// <summary>Only the supervisor of the crew escalates, and only while no escalation waits.</summary>
    public bool CanEscalate(SlaLine l) => l.Order.SupervisorId == SupervisorId && !l.Order.Escalated;
    public int Count(string level) => level switch { "breach" => Counts.Late, "risk" => Counts.Close, _ => Counts.OnTrack };
}
