namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Who belongs to a team. A person works in at most one team.
/// Mirrors the <c>team_member</c> table in DataBase/database-data.js.
/// </summary>
public class TeamMember
{
    public int TeamId { get; set; }
    public int UserId { get; set; }

    public Team Team { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
