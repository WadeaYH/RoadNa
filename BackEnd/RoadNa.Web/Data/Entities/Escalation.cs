namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A supervisor sends a late or stuck order to the manager with a reason. It is open until it has a decision.
/// Mirrors the <c>escalation</c> table in DataBase/database-data.js.
/// </summary>
public class Escalation
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public int RaisedById { get; set; }
    public int SentToId { get; set; }
    public string Reason { get; set; } = "";
    public DateTime RaisedAt { get; set; } = DateTime.UtcNow;

    public WorkOrder WorkOrder { get; set; } = null!;
    public AppUser RaisedBy { get; set; } = null!;
    public AppUser SentTo { get; set; } = null!;
}
