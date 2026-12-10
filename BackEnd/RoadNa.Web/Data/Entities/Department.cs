namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A part of a city's municipality that fixes one kind of problem, such as Roads or Lighting.
/// Mirrors the <c>department</c> table in DataBase/database-data.js.
/// </summary>
public class Department
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public string Name { get; set; } = "";

    public Municipality Municipality { get; set; } = null!;
}
