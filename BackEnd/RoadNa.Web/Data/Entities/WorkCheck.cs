namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The supervisor's verdict on submitted work: approve, or send back with a reason and the AI reassessment.
/// Mirrors the <c>work_check</c> table in DataBase/database-data.js.
/// </summary>
public class WorkCheck
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int SupervisorId { get; set; }
    /// <summary>One of: approved, sent_back (see Infrastructure/Statuses.Values.cs).</summary>
    public string Decision { get; set; } = "";
    public string? Reason { get; set; }
    public string? AiReassessment { get; set; }
    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser Supervisor { get; set; } = null!;
}
