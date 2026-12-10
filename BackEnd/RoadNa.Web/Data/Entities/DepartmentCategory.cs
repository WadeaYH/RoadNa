namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Which department of a city fixes which category. One department per category per city.
/// Mirrors the <c>department_category</c> table in DataBase/database-data.js.
/// </summary>
public class DepartmentCategory
{
    public int MunicipalityId { get; set; }
    public int CategoryId { get; set; }
    public int DepartmentId { get; set; }

    public Municipality Municipality { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public Department Department { get; set; } = null!;
}
