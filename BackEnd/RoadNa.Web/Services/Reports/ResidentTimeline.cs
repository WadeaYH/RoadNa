using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Reports;

/// <summary>One status in the resident's timeline. <paramref name="Reason"/> is filled only for a rejection. <paramref name="Again"/>: the resident told us the repair broke.</summary>
public sealed record StatusStep(ReportStatus Status, DateTime? At, string? Reason = null, bool Again = false);

/// <summary>
/// Turns the saved history into what a resident may read: one row for each status they passed, never a staff note, a crew or a name.
/// The saved history is not changed; the staff pages still show all of it.
/// </summary>
public static class ResidentTimeline
{
    public static IReadOnlyList<StatusStep> Build(Report report, IEnumerable<ReportEvent> history)
    {
        var steps = new List<StatusStep> { new(ReportStatus.Received, report.CreatedAt) };
        foreach (var e in history.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id))
        {
            if (e.EventType == Statuses.ReportEventEventType.Reopened)
            {
                // The repair did not hold: it is back in progress, so "Fixed" is not true any more.
                steps.RemoveAll(s => s.Status.Step != 1);
                steps.Add(new(ReportStatus.InProgress, e.CreatedAt, Again: true));
                continue;
            }
            if (StatusOf(e.EventType) is not { } status || steps.Any(s => s.Status == status)) continue;
            steps.Add(new(status, e.CreatedAt, status == ReportStatus.Rejected ? e.Note : null));
        }

        // The last row always says the same as the chip, also when an old report misses part of its history.
        var now = ReportStatus.Of(report.Stage);
        var last = steps.FindIndex(s => s.Status == now);
        if (last < 0) steps.Add(new(now, null)); else steps.RemoveRange(last + 1, steps.Count - last - 1);
        return steps;
    }

    private static ReportStatus? StatusOf(string eventType) => eventType switch
    {
        Statuses.ReportEventEventType.Assigned or Statuses.ReportEventEventType.InProgress or Statuses.ReportEventEventType.Checking => ReportStatus.InProgress,
        Statuses.ReportEventEventType.Closed => ReportStatus.Fixed,
        Statuses.ReportEventEventType.Rejected => ReportStatus.Rejected,
        Statuses.ReportEventEventType.Merged => ReportStatus.Merged,
        Statuses.ReportEventEventType.Withdrawn => ReportStatus.Withdrawn,
        _ => null, // received, reviewed and edited: still "Received"
    };
}
