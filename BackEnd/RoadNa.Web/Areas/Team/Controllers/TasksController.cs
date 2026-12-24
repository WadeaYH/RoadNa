using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/tasks. The crew's own list. The supervisor, the manager and the super admin see every crew's list, to look at.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class TasksController(ITaskBoardService board, ICurrentUser user, TimeProvider clock) : Controller
{
    // ?crew= shows the staff one crew only (the top-bar search).
    public async Task<IActionResult> Index(int? crew)
    {
        var inCrew = user.Role is Statuses.AppUserRole.TeamMember or Statuses.AppUserRole.TeamLeader;
        var list = await board.GetTasksAsync(user.UserId ?? 0, allCrews: !inCrew, onlyTeam: crew);
        return View(new TasksPage(list, clock.GetUtcNow().UtcDateTime, user.Role == Statuses.AppUserRole.TeamLeader, inCrew, !inCrew && list.TeamName != "All crews" ? crew : null));
    }
}
