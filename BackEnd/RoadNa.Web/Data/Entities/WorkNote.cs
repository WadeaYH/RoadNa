namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A note the team wrote while working.
/// Mirrors the <c>work_note</c> table in DataBase/database-data.js.
/// </summary>
public class WorkNote
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int AuthorId { get; set; }
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser Author { get; set; } = null!;
}
