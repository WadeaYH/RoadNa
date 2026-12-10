namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A message to a person, for example 'your report is fixed'.
/// Mirrors the <c>notification</c> table in DataBase/database-data.js.
/// </summary>
public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? ReportId { get; set; }
    public string Kind { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public Report? Report { get; set; }
}
