namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Someone says the repair did not hold. It creates a new work order for a supervisor to check.
/// Mirrors the <c>reopen_request</c> table in DataBase/database-data.js.
/// </summary>
public class ReopenRequest
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public int RequestedById { get; set; }
    public string Reason { get; set; } = "";
    public int? WorkOrderId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Report Report { get; set; } = null!;
    public AppUser RequestedBy { get; set; } = null!;
    public WorkOrder? WorkOrder { get; set; }
}
