namespace RoadNa.Web.Data.Entities;

/// <summary>
/// How the reporter rates the repair. One per report; who rated is the report's reporter.
/// Mirrors the <c>rating</c> table in DataBase/database-data.js.
/// </summary>
public class Rating
{
    public int ReportId { get; set; }
    public byte Stars { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
}
