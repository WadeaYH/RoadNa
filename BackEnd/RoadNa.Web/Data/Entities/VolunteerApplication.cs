using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A resident applies to an ad; the city that posted it accepts or declines. Hours are recorded after the job.
/// The city can also invite a person: then the row starts as "invited" and the person decides.
/// Mirrors the <c>volunteer_application</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerApplication
{
    public int Id { get; set; }
    public int AdId { get; set; }
    public int UserId { get; set; }
    public string? Note { get; set; }
    /// <summary>One of: pending, invited, accepted, declined, withdrawn, ended (see Infrastructure/Statuses.Values.cs).</summary>
    public string Status { get; set; } = "";
    /// <summary>Who decided. While an invitation waits, the manager who sent it; after the answer, the person themself.</summary>
    public int? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public decimal? HoursGiven { get; set; }
    /// <summary>What they brought, for an ad that asks for resources.</summary>
    public string? ItemsGiven { get; set; }
    /// <summary>When they applied, or when the city invited them the last time.</summary>
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
    /// <summary>How often the city invited this person to this ad.</summary>
    public byte InvitedTimes { get; set; }

    /// <summary>The person said no to the invitation. The city does not ask again for this ad, but they can still join by themselves.</summary>
    public bool SaidNo => Status == Statuses.VolunteerApplicationStatus.Declined && DecidedById == UserId;

    public VolunteerAd Ad { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public AppUser? DecidedBy { get; set; }
}
