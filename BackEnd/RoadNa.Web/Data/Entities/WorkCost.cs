namespace RoadNa.Web.Data.Entities;

/// <summary>
/// What a repair cost: labour, materials or equipment. Every figure on the Finance page adds these up.
/// Mirrors the <c>work_cost</c> table in DataBase/database-data.js.
/// </summary>
public class WorkCost
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    /// <summary>One of: labour, materials, equipment (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    public decimal Amount { get; set; }
    public string? Note { get; set; }
    public int RecordedById { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When this line stopped counting: corrected (then <see cref="ReplacedById"/> is the line that counts) or cancelled. It is never deleted.</summary>
    public DateTime? VoidedAt { get; set; }
    public int? VoidedById { get; set; }
    public string? VoidReason { get; set; }
    public int? ReplacedById { get; set; }

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser RecordedBy { get; set; } = null!;
    public AppUser? VoidedBy { get; set; }
    public WorkCost? ReplacedBy { get; set; }
}
