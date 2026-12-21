using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/dashboard?days=14. The page is drawn by the server; the small call (decide) answers JSON.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class DashboardController(IOverviewService overview, IEscalationService escalations, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int days = 14)
    {
        var page = await overview.GetDashboardAsync(user.UserId ?? 0, days);
        return View(new DashboardView(page, clock.GetUtcNow().UtcDateTime, false,
            user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin, DashboardChart.From(page.PerDay)));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string choice, string message, DateTime? newDueAt)
    {
        var result = await escalations.DecideAsync(id, user.UserId ?? 0, choice ?? "", message ?? "", newDueAt);
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
