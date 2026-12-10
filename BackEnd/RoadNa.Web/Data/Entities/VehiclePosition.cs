namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A GPS point from a crew vehicle, every few seconds. The live map shows the latest; the day's points draw Replay and Coverage.
/// Mirrors the <c>vehicle_position</c> table in DataBase/database-data.js.
/// </summary>
public class VehiclePosition
{
    public long Id { get; set; }
    public int VehicleId { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public short? Heading { get; set; }
    public short? SpeedKmh { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    public Vehicle Vehicle { get; set; } = null!;
}
