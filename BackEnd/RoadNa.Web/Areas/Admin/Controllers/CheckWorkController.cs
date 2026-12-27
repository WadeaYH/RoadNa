using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/check-work. The page, and the small actions on it (each answers with JSON the page script reads):
// /admin/check-work/approve/12, /reassess/12, /send-back/12. The supervisor sees and checks the jobs of their own crews;
// the manager and the super admin see every crew's jobs and cannot decide.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class CheckWorkController(
    ICheckBoardService board, IWorkCheckService checks, IReassessmentAdvisor advisor, ICurrentUser user, TimeProvider clock) : JsonReplyController
{
    private bool CanAct => user.Role == Statuses.AppUserRole.Supervisor;
    private int Me => user.UserId ?? 0;

    // ?tab= checking, sent_back or approved, ?q= a report number or title, ?page= the page of the list.
    public async Task<IActionResult> Index(string? tab, string? q, int page = 1) =>
        View(new CheckWorkPage(await board.GetAsync(CanAct ? Me : null, new CheckQuery(tab, q, page)), clock.GetUtcNow().UtcDateTime, CanAct));

    [HttpPost]
    public async Task<IActionResult> Approve(int id, string? note, int? homeBefore, int? homeAfter) =>
        CanAct ? Reply(await checks.ApproveAsync(id, Me, note, homeBefore is int b && homeAfter is int a ? new HomePhotos(b, a) : null), "Approved. The report is closed and the resident sees Fixed.") : ViewOnly();

    // The suggestion the supervisor can edit before sending the job back.
    [HttpPost]
    public async Task<IActionResult> Reassess(int id, string reason)
    {
        if (!CanAct) return ViewOnly();
        var advice = await advisor.AdviseAsync(id, reason);
        if (!advice.Succeeded) return Reply(advice);
        var (risk, priority, work, note) = advice.Value;
        return Json(new { ok = true, risk, priority, work, note });
    }

    [HttpPost]
    public async Task<IActionResult> SendBack(int id, string reason, string? note) =>
        CanAct ? Reply(await checks.SendBackAsync(id, Me, reason, note), "Sent back to the crew. It appears at the top of their task list.") : ViewOnly();

    private IActionResult ViewOnly() => Refuse("Only the supervisor of the crew can check its work. Your role can look.");
}
