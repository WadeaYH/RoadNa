using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/live-map. The city's real crews, jobs, reports and escalations on the 3D map. The vans move on the page
// (no vehicle sends GPS yet). Actions post to the screens that own them: assign, merge and ask for a photo (review-assign),
// decide (dashboard), more time (sla-orders).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer)]
public class LiveMapController(ILiveMapService map, ICityMapService cities, ICurrentUser user) : Controller
{
    public async Task<IActionResult> Index(int? kind) =>
        View(new LiveMapPage(await map.GetAsync(user.UserId ?? 0, user.MunicipalityId, kind), user.Role ?? "",
            User.FindFirst(AppClaims.FullName)?.Value ?? "Signed in", CanAssign: user.Role == Statuses.AppUserRole.Reviewer,
            await cities.ListAsync(user.MunicipalityId)));
}
