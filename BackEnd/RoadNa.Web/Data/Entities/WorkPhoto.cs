namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Before and after photos taken by the team.
/// Mirrors the <c>work_photo</c> table in DataBase/database-data.js.
/// </summary>
public class WorkPhoto
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int TakenById { get; set; }
    /// <summary>One of: before, after (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    public string Url { get; set; } = "";
    public DateTime TakenAt { get; set; } = DateTime.UtcNow;

    /// <summary>When it was ticked for the home page. Empty: only signed-in people of the city can see it.</summary>
    public DateTime? PublicAt { get; set; }
    public int? PublicById { get; set; }

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser TakenBy { get; set; } = null!;
    public AppUser? PublicBy { get; set; }
}
