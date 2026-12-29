using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Export;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/finance?year=2026. The next step and the departments are written by the server; the charts below are drawn
// from the overview in #finance-data. A manager sets the budgets or moves money (POST).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class FinanceController(IFinanceService finance, IBudgetPlanService plans, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int? year)
    {
        var plan = await plans.GetAsync(year ?? plans.ThisYear);   // a year without data opens this year
        var overview = await finance.GetOverviewAsync(plan.Year, user.MunicipalityId);
        return View(new FinancePage(plan, overview, user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin));
    }

    /// <summary>GET /admin/finance/export?year=2026: the year that is open on the page, for the city this person works in, as an Excel file.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(int? year)
    {
        if (user.MunicipalityId is not { } city) return NotFound();
        var chosen = year is int y && y >= 2000 && y <= plans.ThisYear + 1 ? y : plans.ThisYear;
        return File(await finance.ExportAsync(chosen, city, Me), ExcelFile.ContentType, $"roadna-budget-{chosen}.xlsx");
    }

    [HttpPost] public async Task<IActionResult> SetBudget(int departmentId, int year, decimal amount) => Reply(await finance.SetBudgetAsync(Me, departmentId, year, amount));

    /// <summary>POST /admin/finance/set-budgets: one amount for each department, in the same order. All are saved, or none.</summary>
    [HttpPost]
    public async Task<IActionResult> SetBudgets(int year, int[] departmentId, string?[] amount) =>
        Reply(departmentId.Length != amount.Length ? Result.Fail("Something is missing. Open the page again.")
            : await finance.SetBudgetsAsync(Me, year, departmentId.Zip(amount, (id, text) => new BudgetInput(id, text)).ToList()));

    [HttpPost]
    public async Task<IActionResult> Transfer(int fromDepartmentId, int toDepartmentId, int year, string? amount, string? reason) =>
        Reply(MoneyText.Read(amount) is { } sum ? await finance.TransferAsync(Me, fromDepartmentId, toDepartmentId, year, sum, reason ?? "") : Result.Fail(MoneyText.Help));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
