using NetTopologySuite.Geometries;

namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A city on the platform (one per governorate). Everything belongs to one, and each sees only its own rows, inside its boundary.
/// Mirrors the <c>municipality</c> table in DataBase/database-data.js.
/// </summary>
public class Municipality
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? NameAr { get; set; }
    /// <summary>One of: setup, live (see Infrastructure/Statuses.Values.cs).</summary>
    public string Status { get; set; } = Infrastructure.Statuses.MunicipalitySetup;
    public Geometry? Boundary { get; set; }
    public decimal VolunteerHourValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
