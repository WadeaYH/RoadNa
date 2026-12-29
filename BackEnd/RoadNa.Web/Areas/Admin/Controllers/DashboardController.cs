using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.ForYou;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/dashboard?days=7. The page is drawn by the server; the small call (decide) answers JSON.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class DashboardController(
    IOverviewService overview, ITrendService trends, IVehicleBoardService vehicles, ILiveMapService map, IWorkingCityService cities, IEscalationService escalations, IForYouService forYou, IBriefingService briefings, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int days = 7)
    {
        var page = await overview.GetDashboardAsync(user.UserId ?? 0, days);
        return View(new DashboardView(page, await trends.GetAsync(),
            (await cities.GetAsync()).Current?.ShortName ?? "Your city",
            User.FindFirst(AppClaims.FullName)?.Value ?? "",
            clock.GetUtcNow().UtcDateTime,
            user.Role ?? "",
            await vehicles.GetListAsync(user.UserId ?? 0, null, null, 1),   // a supervisor gets only their department's
            new DashboardMap(await map.ListPinsAsync(), page.Figures, user.Role ?? "")));
    }

    /// <summary>Only the "For you" card, after the person changed something in it.</summary>
    [HttpGet]
    public IActionResult ForYou() => ViewComponent("ForYou");

    /// <summary>The buttons of "For you": pin, hide, free (back to RoadNa), show-all, on, off and forget. Always for the person who is signed in.</summary>
    [HttpPost]
    public async Task<IActionResult> ForYou(string what, string? card)
    {
        var result = what switch
        {
            "pin" => await forYou.ChooseAsync(card, Statuses.ForYouCardChoice.Always),
            "hide" => await forYou.ChooseAsync(card, Statuses.ForYouCardChoice.Never),
            "free" => await forYou.ChooseAsync(card, null),
            "show-all" => await forYou.ShowAllAgainAsync(),
            "on" or "off" => await forYou.TurnAsync(what == "on"),
            "forget" => await forYou.ForgetAsync(),
            _ => Result.Fail("There is no such button."),
        };
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }

    /// <summary>"Refresh" on a daily AI card: a new analysis for the whole city, in the background. It is not only for the dashboard: all six pages read the same one.</summary>
    [HttpPost, AllowRoles(Statuses.AppUserRole.Manager)]
    public async Task<IActionResult> RefreshAi()
    {
        var result = await briefings.RefreshAsync();
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }

    /// <summary>The same address, only to look how it goes.</summary>
    [HttpGet, ActionName("RefreshAi"), AllowRoles(Statuses.AppUserRole.Manager)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RefreshState() => await briefings.GetAgainAsync() is { } again ? Json(new { state = again.State, text = again.Text, left = again.Left }) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string choice, string message, DateTime? newDueAt)
    {
        var result = await escalations.DecideAsync(id, user.UserId ?? 0, choice ?? "", message ?? "", newDueAt);
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
