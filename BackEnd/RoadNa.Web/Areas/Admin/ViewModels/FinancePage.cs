using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The Finance screen: the year's figures, and whether this person may change budgets (a manager; never the super admin).</summary>
public sealed record FinancePage(FinanceOverview Overview, bool CanChange, bool ViewOnly);
