namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A comment under a report, from a neighbour or the municipality.
/// Mirrors the <c>comment</c> table in DataBase/database-data.js.
/// </summary>
public class Comment
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public int UserId { get; set; }
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
