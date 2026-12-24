using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/review-assign. The page, and the small actions on it (each answers with JSON the page script reads):
// /admin/review-assign/assign/12, /reject/12, /merge/12. Only the reviewer acts; the others (and the super admin) only look.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class ReviewAssignController(IReviewBoardService board, IReviewService review, ISlaTargetService targets, ICurrentUser user, TimeProvider clock) : JsonReplyController
{
    private bool CanAct => user.Role == Statuses.AppUserRole.Reviewer;
    private int Me => user.UserId ?? 0;

    // ?tab= review, waiting or returned, ?q= the search, ?page= the page of the list.
    public async Task<IActionResult> Index(string? tab, string? q, int page = 1) =>
        View(new ReviewAssignPage(await board.GetAsync(new ReviewQuery(tab, q, page)), (await targets.ListAsync()).ToDictionary(t => t.Priority, t => t.FixHours), clock.GetUtcNow().UtcDateTime, CanAct));

    // No crew given = the service picks the free team with the fewest jobs, or pulls a crew for a critical report.
    [HttpPost]
    public async Task<IActionResult> Assign(int id, int? teamId, string? priority, int? categoryId)
    {
        if (!CanAct) return ViewOnly();
        var result = await review.AssignAsync(id, Me, teamId, priority, categoryId);
        if (!result.Succeeded) return Reply(result);

        var (outcome, order, paused) = result.Value;
        var message = outcome == AssignOutcome.Waiting
            ? "No crew is free yet. The report is on the Waiting list. The resident still sees Received."
            : paused is not null
                ? $"Emergency: {order!.Code} was given to the crew, which stopped {paused.Code}. That job goes back to \"assigned\" and the crew leader is told."
                : $"{order!.Code} was given to a crew. The resident now sees In progress.";
        return Reply(result, message);
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string reason) =>
        CanAct ? Reply(await review.RejectAsync(id, Me, reason), "Report rejected. The resident sees the reason.") : ViewOnly();

    [HttpPost]
    public async Task<IActionResult> Merge(int id, int intoId) =>
        CanAct ? Reply(await review.MergeAsync(id, intoId, Me), "Merged. The resident now follows the earlier report.") : ViewOnly();

    private IActionResult ViewOnly() => Refuse("Only the reviewer can change reports here. Your role can look.");
}
