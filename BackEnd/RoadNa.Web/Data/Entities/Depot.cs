namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Where a city's crews start and end their day. A city can have more than one.
/// Mirrors the <c>depot</c> table in DataBase/database-data.js.
/// </summary>
public class Depot
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public string Name { get; set; } = "";
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }

    public Municipality Municipality { get; set; } = null!;
}
