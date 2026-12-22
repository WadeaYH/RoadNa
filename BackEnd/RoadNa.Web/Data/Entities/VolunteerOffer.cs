namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Free help a resident offers on their own to their home city: work or resources. Accepted offers are linked to an ad or a report.
/// Mirrors the <c>volunteer_offer</c> table in DataBase/database-data.js.
/// </summary>
public class VolunteerOffer
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int MunicipalityId { get; set; }
    /// <summary>One of: work, resources (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";
    public string What { get; set; } = "";
    public string Availability { get; set; } = "";
    /// <summary>One of: new, accepted, declined, withdrawn (see Infrastructure/Statuses.Values.cs).</summary>
    public string Status { get; set; } = "";
    public int? AdId { get; set; }
    public int? ReportId { get; set; }
    public string? DeclineReason { get; set; }
    public int? DecidedById { get; set; }
    public DateTime? DecidedAt { get; set; }
    /// <summary>When the manager recorded that the help arrived, with the hours, the items or both.</summary>
    public DateTime? ReceivedAt { get; set; }
    public decimal? HoursGiven { get; set; }
    public string? ItemsGiven { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public AppUser User { get; set; } = null!;
    public Municipality Municipality { get; set; } = null!;
    public VolunteerAd? Ad { get; set; }
    public Report? Report { get; set; }
    public AppUser? DecidedBy { get; set; }
}
