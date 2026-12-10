namespace RoadNa.Web.Data.Entities;

/// <summary>
/// A department's budget for one year. Spending and what is left are worked out from work_cost.
/// Mirrors the <c>budget</c> table in DataBase/database-data.js.
/// </summary>
public class Budget
{
    public int DepartmentId { get; set; }
    public short Year { get; set; }
    public decimal Amount { get; set; }

    public Department Department { get; set; } = null!;
}
