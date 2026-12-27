namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A photo of a vehicle: 1 to 4 of the vehicle itself and one of its plate. A vehicle from before the photos can have none.
/// The file is only reached through /vehicle/photo/{id} (Services/Fleet/VehiclePhotoService says who may open it).
/// Mirrors the <c>vehicle_photo</c> table in DataBase/database-data.js.
/// </summary>
public class VehiclePhoto
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    /// <summary>One of Statuses.VehiclePhotoKind.</summary>
    public string Kind { get; set; } = "";
    /// <summary>The name of the file, never an address.</summary>
    public string FileKey { get; set; } = "";
    public DateTime AddedAt { get; set; }
    public int AddedById { get; set; }

    public Vehicle Vehicle { get; set; } = null!;
}
