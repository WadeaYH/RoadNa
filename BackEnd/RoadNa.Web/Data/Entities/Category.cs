namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A type of problem, shared by every city (Pothole, Streetlight…). Each city decides which department fixes it.
/// Mirrors the <c>category</c> table in DataBase/database-data.js.
/// </summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Keywords { get; set; }
}
