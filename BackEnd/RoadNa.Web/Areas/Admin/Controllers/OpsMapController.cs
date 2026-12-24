using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/ops-map. A map of the city's open reports (and, when asked, the fixed ones) and where the crews' vehicles last were. View only.
// ?kind= narrows it to one kind of problem, which it offers when there are more reports than one map draws.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class OpsMapController(IOverviewService overview, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int? kind) => View(new OpsMapPage(await overview.GetOpsMapAsync(kind), user.Role ?? "", user.WorkingCityId ?? 0, clock.GetUtcNow().UtcDateTime));
}
