namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Help a city asks for. Residents of every city can see it and apply. Full is worked out from accepted applications.
/// Mirrors the <c>volunteer_ad</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerAd
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int MunicipalityId { get; set; }
    public int PostedById { get; set; }
    /// <summary>One of: work, resources (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Details { get; set; }
    public string Place { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public int Spots { get; set; }
    public int? ReportId { get; set; }
    public DateTime? ClosedAt { get; set; }
    /// <summary>One picture the manager may add ("/uploads/{name}").</summary>
    public string? PhotoUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Municipality Municipality { get; set; } = null!;
    public AppUser PostedBy { get; set; } = null!;
    public Report? Report { get; set; }
}
