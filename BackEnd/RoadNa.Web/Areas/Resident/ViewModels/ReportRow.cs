using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Resident.ViewModels;

/// <summary>One line in a list of reports: title, reference, category and a chip that says where the report is.</summary>
public sealed record ReportRow(int Id, string Title, string Reference, string CategoryName, string Stage, string StageLabel, string ChipClass, DateTime CreatedAt)
{
    public static ReportRow From(Report r) => new(r.Id, r.Title, r.Reference, r.Category?.Name ?? "", r.Stage, Label(r.Stage), Chip(r.Stage), r.CreatedAt);

    /// <summary>The filter tab the report belongs to on My reports.</summary>
    public string Group => Stage switch
    {
        Statuses.ReportStage.Closed => "fixed",
        Statuses.ReportStage.Rejected or Statuses.ReportStage.Withdrawn or Statuses.ReportStage.Merged => "rejected",
        _ => "open",
    };

    /// <summary>Where the report is on the three-step line: 1 received, 2 in progress, 3 fixed.</summary>
    public int Step => Stage switch
    {
        Statuses.ReportStage.Closed => 3,
        Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking => 2,
        _ => 1,
    };

    public string Art => Category_Art(CategoryName);

    private static string Category_Art(string name) =>
        name.Contains("Light") ? "light" : name.Contains("Rubbish") || name.Contains("Sanitation") || name.Contains("Park") ? "park"
        : name.Contains("Sidewalk") ? "walk" : name.Contains("Water") || name.Contains("Drain") ? "drain" : "road";

    public string ArtIcon => Art switch { "light" => "i-lightbulb", "park" => "i-delete", "walk" => "i-walk", "drain" => "i-water-drop", _ => "i-construction" };

    public int AgeDays(DateTime now) => Math.Max(0, (int)(now - CreatedAt).TotalDays);

    public static string Label(string stage) => stage switch
    {
        Statuses.ReportStage.Review => "Received",
        Statuses.ReportStage.Waiting => "Waiting for a crew",
        Statuses.ReportStage.Assigned => "Crew assigned",
        Statuses.ReportStage.InProgress => "In progress",
        Statuses.ReportStage.Checking => "Being checked",
        Statuses.ReportStage.Closed => "Fixed",
        Statuses.ReportStage.Rejected => "Not accepted",
        Statuses.ReportStage.Merged => "Joined another report",
        Statuses.ReportStage.Withdrawn => "Withdrawn",
        _ => stage,
    };

    public static string Chip(string stage) => stage switch
    {
        Statuses.ReportStage.Closed => "chip--resolved",
        Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking => "chip--progress",
        Statuses.ReportStage.Rejected or Statuses.ReportStage.Withdrawn or Statuses.ReportStage.Merged => "chip--closed",
        _ => "chip--submitted",
    };
}

public sealed record ReportSubmittedPage(int ReportId, string Reference, IReadOnlyList<ReportRow> Recent);

public sealed record MyReportsPage(IReadOnlyList<ReportRow> Reports, DateTime Now);
