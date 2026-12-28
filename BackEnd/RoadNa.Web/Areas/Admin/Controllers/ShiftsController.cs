using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/shifts. The week plan of the city's crews. A supervisor reads the crews they check; the service refuses
// their changes. It is only a plan: it never stops a crew from being sent.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor)]
public class ShiftsController(IShiftService shifts, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?week= any day of the week, 2026-12-27. Without it, or with something that is not a day: this week.
    public async Task<IActionResult> Index(DateOnly? week) => await shifts.GetWeekAsync(Me, week) is { } plan ? View(new ShiftsPage(plan)) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Save(int crew, DateOnly day, string? kind, string? seen) => Reply(await shifts.SaveAsync(Me, crew, day, kind, seen));

    [HttpPost]
    public async Task<IActionResult> CopyLastWeek(DateOnly week) => Reply(await shifts.CopyLastWeekAsync(Me, week));

    // The script (js/admin/shifts.js) reads { ok, error, stale, days }: with stale someone else saved first, so the plan is drawn again.
    private IActionResult Reply(ShiftResult result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, stale = result.Stale, days = result.Days });
    }
}
