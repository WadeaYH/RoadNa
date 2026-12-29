using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.AiCards;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/review-assign. The page, and the small actions on it (each answers with JSON the page script reads):
// /admin/review-assign/assign/12, /reject/12, /merge/12, /ask-photo/12, /ai-again/12, and /ai-card/12 to read. Only the reviewer acts; the others (and the super admin) only look.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class ReviewAssignController(IReviewBoardService board, IReviewService review, IPhotoAskService photoAsks, IReportCardService cards, ISlaTargetService targets, ICurrentUser user, TimeProvider clock) : JsonReplyController
{
    private bool CanAct => user.Role == Statuses.AppUserRole.Reviewer;
    private int Me => user.UserId ?? 0;

    // ?tab= review, waiting or returned, ?q= the search, ?page= the page of the list.
    public async Task<IActionResult> Index(string? tab, string? q, int page = 1) =>
        View(new ReviewAssignPage(await board.GetAsync(new ReviewQuery(tab, q, page)), (await targets.ListAsync()).ToDictionary(t => t.Priority, t => t.FixHours), clock.GetUtcNow().UtcDateTime, CanAct));

    // No crew given = the service picks the free team with the fewest jobs, or pulls a crew for a critical report.
    [HttpPost]
    public async Task<IActionResult> Assign(int id, int? teamId, string? priority, int? categoryId, string? photos)
    {
        if (!CanAct) return ViewOnly();
        var result = await review.AssignAsync(id, Me, teamId, priority, categoryId, Seen(photos));
        if (!result.Succeeded) return Decided(result);

        var (outcome, order, paused) = result.Value;
        var message = outcome == AssignOutcome.Waiting
            ? "No crew is free yet. The report is on the Waiting list. The resident still sees Received."
            : paused is not null
                ? $"Emergency: {order!.Code} was given to the crew, which stopped {paused.Code}. That job goes back to \"assigned\" and the crew leader is told."
                : $"{order!.Code} was given to a crew. The resident now sees In progress.";
        return Reply(result, message);
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string reason, string? photos) =>
        CanAct ? Decided(await review.RejectAsync(id, Me, reason, Seen(photos)), "Report rejected. The resident sees the reason.") : ViewOnly();

    [HttpPost]
    public async Task<IActionResult> Merge(int id, int intoId, string? photos) =>
        CanAct ? Decided(await review.MergeAsync(id, intoId, Me, Seen(photos)), "Merged. The resident now follows the earlier report.") : ViewOnly();

    /// <summary>Asks the resident for another photo. <paramref name="reason"/> is dark, close, street or empty.</summary>
    [HttpPost]
    public async Task<IActionResult> AskPhoto(int id, string? reason)
    {
        if (!CanAct) return ViewOnly();
        var asked = await photoAsks.AskAsync(id, Me, reason);
        return Reply(asked, asked.Succeeded ? asked.Value : null);
    }

    /// <summary>What RoadNa AI says about this report. Everyone on this page may read it.</summary>
    [HttpGet]
    public async Task<IActionResult> AiCard(int id) => await cards.GetAsync(id) is { } card ? Json(card with { MayAsk = card.MayAsk && CanAct }) : NotFound();

    [HttpPost]
    public async Task<IActionResult> AiAgain(int id) => CanAct ? Reply(await cards.AgainAsync(id)) : ViewOnly();

    // The photos the page showed. The maps show none and do not send the field, so there is nothing to compare for them.
    private string? Seen(string? photos) => Request.Form.ContainsKey("photos") ? photos ?? "" : null;

    // "look": the resident changed the photos while the page was open, so the page shows the new ones before the reviewer decides again.
    private IActionResult Decided(Result result, string? message = null)
    {
        if (result.Succeeded || result.Error != ReportPhotos.Changed) return Reply(result, message);
        Response.StatusCode = StatusCodes.Status409Conflict;
        return Json(new { ok = false, error = result.Error, look = true });
    }

    private IActionResult ViewOnly() => Refuse("Only the reviewer can change reports here. Your role can look.");
}
