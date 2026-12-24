namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One change to a crew or a vehicle: who did it, what changed, the old value, the new value and when. Rows are only added.
/// A move between two crews writes one row for each, so both crews show it.
/// Mirrors the <c>crew_history</c> table in DataBase/database-data.js.
/// </summary>
public class CrewHistory
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public DateTime ChangedAt { get; set; }
    public int ChangedById { get; set; }
    /// <summary>One of Statuses.CrewChange.</summary>
    public string What { get; set; } = "";
    public int? TeamId { get; set; }
    public int? VehicleId { get; set; }
    /// <summary>The person the change is about (who joined, left or became the leader).</summary>
    public int? UserId { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}
