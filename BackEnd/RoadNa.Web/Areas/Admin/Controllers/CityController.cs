using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/city. City mode: the 3D city as dashboard and navigation. The building drawers show the city's real
// figures (in #city-db); their buttons post to the same actions as the classic screens. The reports and crews on the
// streets are real too, and /admin/city/live gives them again so the page follows the team leaders' updates.
// The manager watches the crews; the reviewer is the one who gives reports to them, here as on Review and assign.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer)]
public class CityController(
    IOverviewService overview, ISlaTargetService targets, IProposalBoardService proposals, IVolunteerBoardService volunteers,
    IFinanceService finance, ILiveMapService map, ICityMapService places, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int? kind)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var board = await volunteers.GetManagerBoardAsync(user.MunicipalityId);
        return View(new CityPage(
            await overview.GetDashboardAsync(user.UserId ?? 0, 14),
            await targets.ListAsync(),
            await proposals.GetBoardAsync(null),
            board,
            await finance.GetOverviewAsync(AmmanTime.Today(now).Year, user.MunicipalityId),
            board.CityName,
            User.FindFirst(AppClaims.FullName)?.Value ?? "Signed in",
            CanAssign: user.Role == Statuses.AppUserRole.Reviewer,
            await map.GetAsync(user.UserId ?? 0, user.MunicipalityId, kind),
            user.WorkingCityId ?? 0,
            now,
            await places.CenterAsync(user.WorkingCityId)));
    }

    [HttpGet]
    public async Task<IActionResult> Live(int? kind) => Json(await map.GetAsync(user.UserId ?? 0, user.MunicipalityId, kind));
}
