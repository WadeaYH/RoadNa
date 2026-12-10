using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/finance?year=2026. The page is drawn from the overview the server puts in #finance-data;
// the AI analysis loads after it (GET analysis); a manager can set a budget or move money (POST).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class FinanceController(IFinanceService finance, IAiAssistantService ai, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int? year)
    {
        var chosen = year ?? clock.GetUtcNow().Year;
        var overview = await finance.GetOverviewAsync(chosen, user.MunicipalityId);
        return View(new FinancePage(overview, user.Role == Statuses.AppUserRole.Manager, user.IsSuperAdmin()));
    }

    [HttpGet]
    public async Task<IActionResult> Analysis(int? year)
    {
        var answer = await ai.AnalyzeFinanceAsync(Me, year ?? clock.GetUtcNow().Year);
        return Json(new { ok = answer.Succeeded, error = answer.Error, text = answer.Succeeded ? answer.Value.Text : "", fromAi = answer.Succeeded && answer.Value.FromAi });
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
