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
    // The crew gets its own list. Staff get the table: ?crew= one crew only (the top-bar search), ?dept= the crews of one department (the dashboard), ?page= and ?checking= the pages.
    public async Task<IActionResult> Index(int? crew, int? dept, int page = 1, int checking = 1)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (user.Role is not (Statuses.AppUserRole.TeamMember or Statuses.AppUserRole.TeamLeader))
            return View("Staff", new StaffTasksPage(await board.GetStaffTasksAsync(crew, page, checking, dept), now));
        var list = await board.GetTasksAsync(user.UserId ?? 0, allCrews: false);
        return View(new TasksPage(list, now, user.Role == Statuses.AppUserRole.TeamLeader, CanAct: true));
    }
}
