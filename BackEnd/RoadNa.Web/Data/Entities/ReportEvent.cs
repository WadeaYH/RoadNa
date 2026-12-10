namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The history of a report: received, reviewed, rejected (with the reason), merged, closed, withdrawn.
/// Mirrors the <c>report_event</c> table in DataBase/database-data.js.
/// </summary>
public class ReportEvent
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public int? ActorId { get; set; }
    /// <summary>One of: received, reviewed, assigned, in_progress, checking, closed, rejected, merged, withdrawn, reopened, edited (see Infrastructure/Statuses.Values.cs).</summary>
    public string EventType { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
    public AppUser? Actor { get; set; }
}
