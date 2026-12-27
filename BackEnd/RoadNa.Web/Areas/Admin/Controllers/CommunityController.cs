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
        var (current, finished) = await board.GetPagedAsync(null, page, Paging.Rows, staff: true);
        return View(new Areas.Admin.ViewModels.CommunityPage(current, finished, await board.CountCancelledAsync(), clock.GetUtcNow().UtcDateTime, false,
            user.Role == Statuses.AppUserRole.Manager, await board.ListByHandAsync([.. current, .. finished.Items])));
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

    /// <summary>Ends an open vote early or cancels it (kind: early or cancelled), with a reason for residents. The service lets in only the manager of this city.</summary>
    [HttpPost]
    public async Task<IActionResult> End(int proposalId, string? kind, string? reason) => Reply(await proposals.EndAsync(proposalId, Me, kind ?? "", reason ?? ""));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
