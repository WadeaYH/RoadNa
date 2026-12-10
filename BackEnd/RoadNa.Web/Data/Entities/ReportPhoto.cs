namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A photo attached to the report.
/// Mirrors the <c>report_photo</c> table in DataBase/database-data.js.
/// </summary>
public class ReportPhoto
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public string Url { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
}
