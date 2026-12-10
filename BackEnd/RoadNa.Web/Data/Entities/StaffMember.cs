namespace RoadNa.Web.Data.Entities;

/// <summary>
/// The department a staff account works in. Residents have no row here; a manager has no department.
/// Mirrors the <c>staff_member</c> table in DataBase/database-data.js.
/// </summary>
public class StaffMember
{
    public int UserId { get; set; }
    public int? DepartmentId { get; set; }
    public string? JobTitle { get; set; }

    public AppUser User { get; set; } = null!;
    public Department? Department { get; set; }
}
