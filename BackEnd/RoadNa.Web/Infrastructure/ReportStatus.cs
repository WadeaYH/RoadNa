namespace RoadNa.Web.Infrastructure;

/// <summary>
/// What a resident is told about a report. This is the one rule for chips, the status road, the timeline, lists, home and messages.
/// Review and waiting are "Received"; assigned, in progress and checking are "In progress". The steps inside the city stay with the staff.
/// </summary>
/// <param name="Key">The CSS key: received, progress, fixed, rejected or ended.</param>
/// <param name="Step">Where it is on the road: 1 received, 2 in progress, 3 fixed; 0 when it left the road.</param>
/// <param name="Group">The tab on My reports: open, fixed or closed.</param>
public sealed record ReportStatus(string Key, string Label, int Step, string Group, string Headline, string Sentence)
{
    public static readonly ReportStatus Received = new("received", "Received", 1, "open", "The city has your report", "We will tell you when work starts.");
    public static readonly ReportStatus InProgress = new("progress", "In progress", 2, "open", "A crew is working on it", "We will tell you when it is fixed.");
    public static readonly ReportStatus Fixed = new("fixed", "Fixed", 3, "fixed", "Your street is fixed", "The city checked the repair.");
    public static readonly ReportStatus Rejected = new("rejected", "Rejected", 0, "closed", "The city did not accept this report", "The reason is on the report.");
    public static readonly ReportStatus Merged = new("ended", "Joined another report", 0, "closed", "This report joined another one", "Someone reported the same problem first. Your report counts with it.");
    public static readonly ReportStatus Withdrawn = new("ended", "Withdrawn", 0, "closed", "You withdrew this report", "The city will not work on it.");

    /// <summary>The status for a stage. An unknown stage is "Received", so no internal word can ever reach a resident.</summary>
    public static ReportStatus Of(string stage) => stage switch
    {
        Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking => InProgress,
        Statuses.ReportStage.Closed => Fixed,
        Statuses.ReportStage.Rejected => Rejected,
        Statuses.ReportStage.Merged => Merged,
        Statuses.ReportStage.Withdrawn => Withdrawn,
        _ => Received,
    };

    /// <summary>True while the report is still on the road from Received to Fixed.</summary>
    public bool OnRoad => Step > 0;
}
