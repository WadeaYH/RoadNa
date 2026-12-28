namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The plan of one crew for one day. A day without a row is not planned; "off" is a row, because someone chose it.
/// It is only a plan: nothing asks it before a crew is sent. A row keeps its own times, so an old week stays true
/// when the times of a shift change (Services/Work/ShiftTimes.cs).
/// Mirrors the <c>team_shift</c> table in DataBase/database-data.js.
/// </summary>
public class TeamShift
{
    public int Id { get; set; }
    public int TeamId { get; set; }
    /// <summary>The day in Jordan.</summary>
    public DateOnly Day { get; set; }
    /// <summary>One of Statuses.ShiftKind.</summary>
    public string Kind { get; set; } = "";
    /// <summary>UTC. Empty for on call and off.</summary>
    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    /// <summary>Who chose it and when. Both empty only for a row from before the week plan: nobody knows.</summary>
    public int? ChangedById { get; set; }
    public DateTime? ChangedAt { get; set; }

    public Team Team { get; set; } = null!;
}
