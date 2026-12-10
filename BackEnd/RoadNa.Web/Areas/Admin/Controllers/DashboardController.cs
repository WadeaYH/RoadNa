using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/dashboard?days=14. The page is drawn by the server; the two small calls (summary, decide) answer JSON.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class DashboardController(IOverviewService overview, IAiAssistantService ai, IEscalationService escalations, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int days = 14)
    {
        var page = await overview.GetDashboardAsync(user.UserId ?? 0, days);
        return View(new DashboardView(page, clock.GetUtcNow().UtcDateTime, user.IsSuperAdmin(),
            user.Role == Statuses.AppUserRole.Manager, DashboardChart.From(page.PerDay)));
    }

    // The AI card loads after the page, so a slow AI service never holds the dashboard back.
    [HttpGet]
    public async Task<IActionResult> Summary()
    {
        var answer = await ai.SummarizeDashboardAsync(user.UserId ?? 0);
        return Json(new { ok = answer.Succeeded, error = answer.Error, text = answer.Succeeded ? answer.Value.Text : "", fromAi = answer.Succeeded && answer.Value.FromAi });
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string choice, string message, DateTime? newDueAt)
    {
        var result = await escalations.DecideAsync(id, user.UserId ?? 0, choice ?? "", message ?? "", newDueAt);
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
