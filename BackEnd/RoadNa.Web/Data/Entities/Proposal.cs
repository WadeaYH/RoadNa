namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A question a city asks its residents, with an end date. Open, closed or decided is worked out from the date and the decision.
/// Mirrors the <c>proposal</c> table in DataBase/database-data.js.
/// </summary>
public class Proposal
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public int? AreaId { get; set; }
    public int CreatedById { get; set; }
    public string Question { get; set; } = "";
    public string? Details { get; set; }
    /// <summary>One picture the manager may add ("/uploads/{name}").</summary>
    public string? PhotoUrl { get; set; }
    public DateTime ClosesAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Municipality Municipality { get; set; } = null!;
    public Area? Area { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
}
