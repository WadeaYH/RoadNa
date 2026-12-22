using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/dashboard?days=7. The page is drawn by the server; the small call (decide) answers JSON.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class DashboardController(
    IOverviewService overview, ITrendService trends, IWorkingCityService cities, IEscalationService escalations, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int days = 7) => View(new DashboardView(
        await overview.GetDashboardAsync(user.UserId ?? 0, days),
        await trends.GetAsync(),
        (await cities.GetAsync()).Current?.ShortName ?? "Your city",
        User.FindFirst(AppClaims.FullName)?.Value ?? "",
        clock.GetUtcNow().UtcDateTime,
        CanDecide: user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin));

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string choice, string message, DateTime? newDueAt)
    {
        var result = await escalations.DecideAsync(id, user.UserId ?? 0, choice ?? "", message ?? "", newDueAt);
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
