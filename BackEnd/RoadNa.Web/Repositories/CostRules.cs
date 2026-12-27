using System.Linq.Expressions;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>
/// Which costs count: the ones that are valid now, not corrected and not cancelled. Every sum in the code asks here.
/// The database view vw_department_money says the same ([voided_at] IS NULL); BudgetExcelTests checks that the two agree.
/// </summary>
public static class CostRules
{
    public static readonly Expression<Func<WorkCost, bool>> Counts = c => c.VoidedAt == null;

    /// <summary>What a line that no longer counts is called.</summary>
    public static string Word(bool replaced) => replaced ? "Corrected" : "Cancelled";
}
