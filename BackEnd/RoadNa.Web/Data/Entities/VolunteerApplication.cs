namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A resident applies to an ad; the city that posted it accepts or declines. Hours are recorded after the job.
/// Mirrors the <c>volunteer_application</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerApplication
{
    public int Id { get; set; }
    public int AdId { get; set; }
    public int UserId { get; set; }
    public string? Note { get; set; }
    /// <summary>One of: pending, accepted, declined, withdrawn (see Infrastructure/Statuses.Values.cs).</summary>
    public string Status { get; set; } = "";
    public int? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    public decimal? HoursGiven { get; set; }
    /// <summary>What they brought, for an ad that asks for resources.</summary>
    public string? ItemsGiven { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    public VolunteerAd Ad { get; set; } = null!;
    public AppUser User { get; set; } = null!;
    public AppUser? DecidedBy { get; set; }
}
