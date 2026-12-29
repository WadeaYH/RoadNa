using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The budget page: the plan on top (the next step and the departments), the year's figures below, and whether this person may change budgets.</summary>
public sealed record FinancePage(BudgetPlan Plan, FinanceOverview Overview, bool CanChange)
{
    /// <summary>The state of a department in words.</summary>
    public static string Say(BudgetRow row, BudgetPlan plan) => row.State switch
    {
        MoneyState.NoBudget => "No budget yet",
        MoneyState.Over => $"{BudgetRules.Jod(-row.Left)} over its budget",
        MoneyState.NothingLeft => "Nothing left",
        MoneyState.TooFast => "Spends too fast",
        _ when row.Budget == 0 => "Its budget is 0",
        _ => plan.Year > plan.Today.Year ? "Planned" : plan.Year < plan.Today.Year ? "Stayed in its budget" : "Going well",
    };

    public static string Colour(BudgetRow row) => row.State switch
    {
        MoneyState.Over or MoneyState.NothingLeft => "is-over",
        MoneyState.TooFast => "is-soon",
        _ => "",
    };
}
