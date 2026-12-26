using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Work;

/// <summary>What happened to a job, in words. The job page and Check work both read it here, so they always say the same.</summary>
public static class JobHistory
{
    /// <summary>The steps of one job, oldest first. <paramref name="name"/> gives the name of a person, or "System" for nobody.</summary>
    public static List<TaskHistoryLine> Steps(Report report, IEnumerable<WorkOrderEvent> events, IEnumerable<DeadlineExtension> moved,
        IEnumerable<WorkCheck> checks, Func<int?, string> name, DateTime now)
    {
        var lines = new List<TaskHistoryLine> { new(report.CreatedAt, "System", $"Report {report.Reference} received.") };
        lines.AddRange(events.Select(e => new TaskHistoryLine(e.CreatedAt, name(e.ActorId), StepText(e))));
        lines.AddRange(moved.Select(e => new TaskHistoryLine(e.CreatedAt, name(e.ExtendedById),
            $"New deadline: {AmmanTime.Label(e.NewDueAt, now)}. Reason: {DeadlineReasons.Text(e.Reason, e.Note)}")));
        lines.AddRange(checks.Select(c => new TaskHistoryLine(c.CheckedAt, name(c.SupervisorId),
            c.Decision == Statuses.WorkCheckDecision.Approved ? "Approved. Report closed and archived." : $"Sent back for rework: {c.Reason}")));
        return lines.OrderBy(l => l.At).ToList();
    }

    /// <summary>The steps and the crew's notes together, newest first.</summary>
    public static IReadOnlyList<TaskHistoryLine> Past(IEnumerable<TaskHistoryLine> steps, IEnumerable<(DateTime At, string By, string Text)> notes) =>
        steps.Concat(notes.Select(n => new TaskHistoryLine(n.At, n.By, $"“{n.Text}”"))).OrderByDescending(l => l.At).ToList();

    private static string StepText(WorkOrderEvent e) => e.Step switch
    {
        Statuses.WorkOrderEventStep.Assigned => "Assigned to the crew.",
        Statuses.WorkOrderEventStep.Reassigned => string.IsNullOrWhiteSpace(e.Note) ? "Assigned again." : e.Note,
        Statuses.WorkOrderEventStep.OnWay => "On the way.",
        Statuses.WorkOrderEventStep.Arrived => "Arrived on site.",
        Statuses.WorkOrderEventStep.InProgress => "Started work.",
        Statuses.WorkOrderEventStep.Submitted => string.IsNullOrWhiteSpace(e.Note) ? "Submitted the work for checking." : e.Note,
        Statuses.WorkOrderEventStep.Returned => $"Returned to the reviewer: {e.Note}",
        _ => e.Step,
    };
}
