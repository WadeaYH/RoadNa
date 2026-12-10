namespace RoadNa.Web.Data.Entities;

/// <summary>
/// More time for a work order, with the reason. The current deadline is the newest extension, or the order's own due date.
/// Mirrors the <c>deadline_extension</c> table in DataBase/database-data.js.
/// </summary>
public class DeadlineExtension
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int ExtendedById { get; set; }
    public DateTime NewDueAt { get; set; }
    /// <summary>One of: materials, weather, emergency, access, other (see Infrastructure/Statuses.Values.cs).</summary>
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public bool ResidentsTold { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser ExtendedBy { get; set; } = null!;
}
