using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/people. Who is in which crew. A supervisor sees and moves the members of the crews they check.
// Accounts are added by the super admin on /admin/accounts, and roles never change here.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor)]
public class PeopleController(ICrewBoardService board, ICrewAdminService crews, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?q= words, ?who=free the people in no crew, ?person= opens that person's move box.
    public async Task<IActionResult> Index(string? q, string? who, int? person, int page = 1)
    {
        var free = who == "free";
        var words = PagedQuery.Words(q);
        return await board.GetPeopleAsync(Me, words, free, page) is { } people ? View(new PeoplePage(people, words, free, person)) : NotFound();
    }

    /// <summary>Adds, moves, takes out or swaps. No crew to go to and nobody to swap with means: out of the crew.</summary>
    [HttpPost]
    public async Task<IActionResult> Move(int userId, int? toTeamId, int? swapWithId, int fromVersion, int toVersion)
    {
        var result = await crews.MoveAsync(Me, new PersonMove(userId, toTeamId, swapWithId, fromVersion, toVersion));
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, stale = result.Error == CrewAdminService.Stale });
    }
}
