namespace RoadNa.Web.Data.Entities;

/// <summary>
/// An extra fact the resident ticked on a report: blocks traffic, risk to pedestrians, near a school, worse at night.
/// Mirrors the <c>report_flag</c> table in DataBase/database-data.js.
/// </summary>
public class ReportFlag
{
    public int ReportId { get; set; }
    /// <summary>One of: traffic, pedestrians, school, night (see Infrastructure/Statuses.Values.cs).</summary>
    public string Flag { get; set; } = "";

    public Report Report { get; set; } = null!;
}
