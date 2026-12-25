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
    /// <summary>Where reports are accepted. Read and checked by Services/Cities/CityBorder.cs.</summary>
    public Geometry? Boundary { get; set; }
    /// <summary>Where the border came from, in words people can read ("OpenStreetMap ..."). Shown next to it.</summary>
    public string? BorderSource { get; set; }
    /// <summary>When and by whom the city was opened. Empty while it is getting ready, and for a city opened before this was kept.</summary>
    public DateTime? OpenedAt { get; set; }
    public int? OpenedById { get; set; }
    public decimal VolunteerHourValue { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
