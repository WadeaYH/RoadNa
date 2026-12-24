namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A maintenance crew with one leader, one supervisor and at most one vehicle. Its city comes through its department.
/// Mirrors the <c>team</c> table in DataBase/database-data.js.
/// </summary>
public class Team
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public int LeaderId { get; set; }
    public int SupervisorId { get; set; }
    public int? VehicleId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Set when the crew is closed. A closed crew is never deleted: old jobs keep showing its name (see CrewRules.IsOpen).</summary>
    public DateTime? ClosedAt { get; set; }
    public int? ClosedById { get; set; }

    public Department Department { get; set; } = null!;
    public AppUser Leader { get; set; } = null!;
    public AppUser Supervisor { get; set; } = null!;
    public Vehicle? Vehicle { get; set; }
}
