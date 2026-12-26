using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Export;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/finance?year=2026. The page is drawn from the overview the server puts in #finance-data;
// a manager can set a budget or move money (POST).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class FinanceController(IFinanceService finance, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int? year)
    {
        var chosen = year ?? clock.GetUtcNow().Year;
        var overview = await finance.GetOverviewAsync(chosen, user.MunicipalityId);
        return View(new FinancePage(overview, user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin, false));
    }

    /// <summary>GET /admin/finance/export?year=2026: the year that is open on the page, for the city this person works in, as an Excel file.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(int? year)
    {
        if (user.MunicipalityId is not { } city) return NotFound();
        var chosen = year ?? clock.GetUtcNow().Year;
        return File(await finance.ExportAsync(chosen, city, Me), ExcelFile.ContentType, $"roadna-budget-{chosen}.xlsx");
    }

    [HttpPost] public async Task<IActionResult> SetBudget(int departmentId, int year, decimal amount) => Reply(await finance.SetBudgetAsync(Me, departmentId, year, amount));

    [HttpPost] public async Task<IActionResult> Transfer(int fromDepartmentId, int toDepartmentId, int year, decimal amount, string reason) =>
        Reply(await finance.TransferAsync(Me, fromDepartmentId, toDepartmentId, year, amount, reason ?? ""));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
