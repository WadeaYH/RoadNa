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
    /// <summary>What they can do, or the name of the thing.</summary>
    public string What { get; set; } = "";
    /// <summary>When they are free, in their own words. Only offers from before the calendar have it; newer ones have <see cref="FreeTimes"/>.</summary>
    public string Availability { get; set; } = "";
    /// <summary>One of: checking, new, accepted, declined, withdrawn (see Infrastructure/Statuses.Values.cs).</summary>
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
    public List<FreeTime> FreeTimes { get; set; } = [];
    /// <summary>The facts of a thing to lend or give. Null for work, and for things offered before there was a form for them.</summary>
    public VolunteerThing? Thing { get; set; }
}
