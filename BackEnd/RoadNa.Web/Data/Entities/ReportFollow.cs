namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A resident following a report to get its updates.
/// Mirrors the <c>report_follow</c> table in DataBase/database-data.js.
/// </summary>
public class ReportFollow
{
    public int ReportId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
