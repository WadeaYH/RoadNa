namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Each step of a work order with who did it and when: on the way, arrived, started, submitted, returned (with the reason).
/// Mirrors the <c>work_order_event</c> table in DataBase/database-data.js.
/// </summary>
public class WorkOrderEvent
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int? ActorId { get; set; }
    /// <summary>One of: assigned, reassigned, on_way, arrived, in_progress, submitted, returned (see Infrastructure/Statuses.Values.cs).</summary>
    public string Step { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser? Actor { get; set; }
}
