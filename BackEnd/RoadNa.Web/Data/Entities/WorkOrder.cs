namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The job for a team. A report can have several over time (rework, reopening), only one open at once. Queue position is the order of stops on the crew's route.
/// Mirrors the <c>work_order</c> table in DataBase/database-data.js.
/// </summary>
public class WorkOrder
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int ReportId { get; set; }
    public int TeamId { get; set; }
    public int AssignedById { get; set; }
    public int? ReworkOfId { get; set; }
    /// <summary>One of: assigned, on_way, arrived, in_progress, checking, sent_back, returned, approved (see Infrastructure/Statuses.Values.cs).</summary>
    public string Status { get; set; } = "";
    /// <summary>The place the job got when it was given. The order a crew works in comes from Services/Work/CrewOrder.cs, not from here.</summary>
    public short QueuePosition { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the supervisor was told that the job is late. An older time than the deadline (it was moved since) counts as not told.</summary>
    public DateTime? LateToldAt { get; set; }

    public Report Report { get; set; } = null!;
    public Team Team { get; set; } = null!;
    public AppUser AssignedBy { get; set; } = null!;
    public WorkOrder? ReworkOf { get; set; }
}
