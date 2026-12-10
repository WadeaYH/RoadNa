namespace RoadNa.Web.Data.Entities;

/// <summary>
/// Money the manager moves between two departments of the same city in one year, with the reason.
/// Mirrors the <c>budget_transfer</c> table in DataBase/database-data.js.
/// </summary>
public class BudgetTransfer
{
    public int Id { get; set; }
    public int FromDepartmentId { get; set; }
    public int ToDepartmentId { get; set; }
    public short Year { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public int MovedById { get; set; }
    public DateTime MovedAt { get; set; } = DateTime.UtcNow;

    public Department FromDepartment { get; set; } = null!;
    public Department ToDepartment { get; set; } = null!;
    public AppUser MovedBy { get; set; } = null!;
}
