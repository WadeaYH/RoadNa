namespace RoadNa.Web.Data.Entities;

/// <summary>
/// What a resident can help with, when they are free and which cities may ask them. One per resident, optional.
/// Being available at all is <see cref="AppUser.VolunteerAvailable"/> (the signed policy and the pause switch).
/// Mirrors the <c>volunteer_profile</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerProfile
{
    public int UserId { get; set; }
    /// <summary>Gives time and hands, for example takes part in a repair.</summary>
    public bool CanWork { get; set; }
    /// <summary>Lends things: a truck, tools, materials.</summary>
    public bool CanLend { get; set; }
    public string? Skills { get; set; }
    /// <summary>Comma-separated days, for example "sat,sun" (see Statuses.VolunteerDay).</summary>
    public string FreeDays { get; set; } = "";
    /// <summary>Comma-separated parts of the day, for example "morning" (see Statuses.VolunteerTime).</summary>
    public string FreeTimes { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public List<VolunteerProfileCity> Cities { get; set; } = [];
}

/// <summary>One city that may ask this volunteer for help. Mirrors the <c>volunteer_profile_municipality</c> table.</summary>
public class VolunteerProfileCity
{
    public int UserId { get; set; }
    public int MunicipalityId { get; set; }

    public VolunteerProfile Profile { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
}
