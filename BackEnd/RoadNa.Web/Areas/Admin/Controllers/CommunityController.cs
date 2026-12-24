using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Community;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/community. The city's proposals: publish one, read the results after voting closes, post the decision.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class CommunityController(IProposalBoardService board, IProposalService proposals, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int page = 1)
    {
        var (current, decided) = await board.GetPagedAsync(null, page, Paging.Rows);
        return View(new Areas.Admin.ViewModels.CommunityPage(current, decided, clock.GetUtcNow().UtcDateTime, false));
    }

    /// <summary>Voting closes at the end of the chosen day, Jordan time.</summary>
    [HttpPost]
    public async Task<IActionResult> Publish(string question, string? details, DateTime? closesOn, string[]? options)
    {
        if (closesOn is null) return Reply(Result.Fail("Pick the date voting closes."));
        var closesAt = AmmanTime.ToUtc(closesOn.Value.Date.AddHours(23).AddMinutes(59));
        return Reply(await proposals.PublishAsync(Me, new NewProposal(question ?? "", details, closesAt, options?.Where(o => !string.IsNullOrWhiteSpace(o)).ToList() ?? [])));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int proposalId, string choice, string message) => Reply(await proposals.DecideAsync(proposalId, Me, choice ?? "", message ?? ""));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
