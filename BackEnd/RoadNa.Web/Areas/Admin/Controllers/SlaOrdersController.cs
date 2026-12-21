using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/sla-orders. The open work orders with their service level, the city's SLA targets,
// and small actions: a supervisor escalates a job, a supervisor or manager extends a deadline, a manager changes a target.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class SlaOrdersController(
    IOverviewService overview, IDashboardService dashboard, ISlaTargetService targets, IEscalationService escalations,
    ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var lines = (await overview.ListOpenOrdersAsync()).Select(o => SlaLine.From(o, now)).ToList();
        var figures = await dashboard.GetFiguresAsync();
        return View(new SlaPage(lines, await targets.ListAsync(), figures.OnTimePercent,
            CanEscalate: user.Role == Statuses.AppUserRole.Supervisor,
            CanEditTargets: user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin,
            ViewOnly: false));
    }

    [HttpPost]
    public async Task<IActionResult> Escalate(int orderId, string reason) => Reply(await escalations.RaiseAsync(orderId, Me, reason ?? ""));

    /// <summary>Moves a job's deadline (City mode's Clock Tower). <paramref name="newDueAt"/> is UTC, as the server stores it.</summary>
    [HttpPost]
    public async Task<IActionResult> Extend(int orderId, DateTime? newDueAt, string reason, string? note, bool residentsTold = true)
    {
        if (newDueAt is null) return Reply(Result.Fail("Choose the new deadline."));
        return Reply(await escalations.ExtendDeadlineAsync(orderId, Me, newDueAt.Value, reason ?? "", note, residentsTold));
    }

    [HttpPost]
    public async Task<IActionResult> SetTarget(string priority, int respondHours, int fixHours) => Reply(await targets.SetAsync(Me, priority ?? "", respondHours, fixHours));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
