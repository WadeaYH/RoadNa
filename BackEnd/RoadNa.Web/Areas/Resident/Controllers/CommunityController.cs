using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/community. The city's proposals; one vote each, changeable once every 24 hours until voting closes. The vote is a small POST to /resident/community/vote.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident, Statuses.AppUserRole.Manager)]
public class CommunityController(IProposalBoardService board, IProposalService proposals, IVolunteerBoardService volunteers, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?show= open or closed, ?page= the page of the finished votes.
    public async Task<IActionResult> Index(string? show, int page = 1)
    {
        var (current, finished) = await board.GetPagedAsync(Me, page, Paging.Cards);
        return View(new CommunityPage(current, finished, show is "open" or "closed" ? show : "", clock.GetUtcNow().UtcDateTime,
            user.Role == Statuses.AppUserRole.Resident, (await volunteers.GetResidentBoardAsync(Me))?.FirstOpenAd));
    }

    [HttpPost]
    public async Task<IActionResult> Vote(int proposalId, int optionId)
    {
        var result = await proposals.VoteAsync(proposalId, Me, optionId);
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, note = result.Value });
    }
}
