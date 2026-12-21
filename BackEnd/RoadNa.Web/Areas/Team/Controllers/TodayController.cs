using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/today (and /team). The crew's front page: the sent-back job first, the next job with its one main action,
// the jobs being worked on, today's route and the crew. The supervisor, the manager and the super admin look at every crew's day.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class TodayController(ITaskBoardService board, ICrewService crews, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index()
    {
        var inCrew = CrewService.IsCrew(user.Role);
        var me = user.UserId ?? 0;
        var list = await board.GetTasksAsync(me, allCrews: !inCrew);
        var crew = inCrew ? (await crews.GetCrewsAsync(me, user.Role, user.MunicipalityId)).FirstOrDefault() : null;
        return View(new TodayPage(list, crew, clock.GetUtcNow().UtcDateTime, inCrew, IsLeader: crew?.Leader?.Id == me));
    }
}
