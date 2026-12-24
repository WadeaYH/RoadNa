using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/vehicle. The crew looks at its own vehicle: what it is, whether it works, and who to call about it.
// The vehicle pages of the city are at /admin/vehicles; the super admin, who may open every screen, is sent there.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader)]
public class VehicleController(IVehicleBoardService vehicles, ICurrentUser user) : Controller
{
    public async Task<IActionResult> Index() =>
        CrewService.IsCrew(user.Role) ? View(await vehicles.GetMineAsync(user.UserId ?? 0, user.Role)) : Redirect("/admin/vehicles");
}
