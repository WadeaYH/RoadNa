namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A crew vehicle. The plate is unique; its GPS points feed the live map.
/// Mirrors the <c>vehicle</c> table in DataBase/database-data.js.
/// </summary>
public class Vehicle
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public string Plate { get; set; } = "";
    /// <summary>One of: patch, bucket, compactor, jetter, van (see Infrastructure/Statuses.Values.cs).</summary>
    public string Kind { get; set; } = "";

    public Department Department { get; set; } = null!;
}
