using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/work-board. Only to look: a card opens the page where the work is done. ?show= is the column a phone shows.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class WorkBoardController(IWorkBoardService board, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(string? show) =>
        View(WorkBoardPage.From(await board.GetAsync(), user.Role ?? "", show, clock.GetUtcNow().UtcDateTime));
}
