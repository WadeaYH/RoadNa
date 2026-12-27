using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/community. The city's proposals: publish one, read the results after voting closes, post the decision.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class CommunityController(IProposalBoardService board, IProposalService proposals, IPhotoStorage storage, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int page = 1)
    {
        var (current, decided) = await board.GetPagedAsync(null, page, Paging.Rows);
        return View(new Areas.Admin.ViewModels.CommunityPage(current, decided, clock.GetUtcNow().UtcDateTime, false, await board.ListByHandAsync([.. current, .. decided.Items])));
    }

    /// <summary>Voting closes at the end of the chosen day, Jordan time. One picture may go with the question.</summary>
    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Publish(string question, string? details, DateTime? closesOn, string[]? options, IFormFile? photo, CancellationToken cancel)
    {
        if (closesOn is null) return Reply(Result.Fail("Pick the date voting closes."));
        var closesAt = AmmanTime.ToUtc(closesOn.Value.Date.AddHours(23).AddMinutes(59));
        var request = new NewProposal(question ?? "", details, closesAt, options?.Where(o => !string.IsNullOrWhiteSpace(o)).ToList() ?? []);
        return Reply(await storage.AttachAsync(photo, async url => await proposals.PublishAsync(Me, request with { PhotoUrl = url }), cancel));
    }

    /// <summary>Another picture on an open vote. Without a file the vote has none.</summary>
    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Picture(int proposalId, IFormFile? photo, CancellationToken cancel) =>
        Reply(await storage.ReplaceAsync(photo, url => proposals.SetPictureAsync(proposalId, Me, url), cancel));

    [HttpPost]
    public async Task<IActionResult> Decide(int proposalId, string choice, string message) => Reply(await proposals.DecideAsync(proposalId, Me, choice ?? "", message ?? ""));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
