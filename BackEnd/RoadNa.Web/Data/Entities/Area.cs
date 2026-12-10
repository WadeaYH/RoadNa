namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A district of a city, used to place reports and to see where problems cluster.
/// Mirrors the <c>area</c> table in DataBase/database-data.js.
/// </summary>
public class Area
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public string Name { get; set; } = "";
    public decimal CenterLat { get; set; }
    public decimal CenterLng { get; set; }

    public Municipality Municipality { get; set; } = null!;
}
