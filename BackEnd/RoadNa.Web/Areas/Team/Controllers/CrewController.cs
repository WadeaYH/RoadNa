using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/crew. Who is in the crew and their main job, the vehicle, and the supervisor to call.
// A supervisor sees the crews they check, a manager the crews of the city, to look at.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class CrewController(ICrewService crews, ICurrentUser user) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new CrewPage(await crews.GetCrewsAsync(user.UserId ?? 0, user.Role, user.MunicipalityId), CrewService.IsCrew(user.Role), user.UserId ?? 0));
}
