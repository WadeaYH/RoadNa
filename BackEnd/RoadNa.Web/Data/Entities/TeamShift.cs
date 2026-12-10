namespace RoadNa.Web.Data.Entities;

/// <summary>
/// When a crew is on duty. Putting a crew on duty from the City view adds a shift.
/// Mirrors the <c>team_shift</c> table in DataBase/database-data.js.
/// </summary>
public class TeamShift
{
    public int Id { get; set; }
    public int TeamId { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }

    public Team Team { get; set; } = null!;
}
