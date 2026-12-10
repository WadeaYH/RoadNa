namespace RoadNa.Web.Data.Entities;

/// <summary>
/// One published version of a city's volunteer policy. A new version asks every volunteer to sign again.
/// Mirrors the <c>volunteer_policy</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerPolicy
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public int Version { get; set; }
    public string Body { get; set; } = "";
    public string? Changes { get; set; }
    public int PublishedById { get; set; }
    public DateTime PublishedAt { get; set; } = DateTime.UtcNow;

    public Municipality Municipality { get; set; } = null!;
    public AppUser PublishedBy { get; set; } = null!;
}
