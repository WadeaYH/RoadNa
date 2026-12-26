using RoadNa.Web.Repositories;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/sla-orders. The open work orders with their service level, the city's SLA targets,
// and small actions: a supervisor escalates a job, a supervisor or manager extends a deadline, a manager changes a target,
// and each of them asks the reviewers for a crew (/admin/sla-orders/ask-crew).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class SlaOrdersController(
    IOverviewService overview, IDashboardService dashboard, ISlaTargetService targets, IEscalationService escalations,
    ICrewAskService crewAsks, ICurrentUser user, TimeProvider clock) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?show= risk, breach, fixing or none (reports without a crew), ?q= words, ?page=. The figures at the top count the jobs that fit the words.
    public async Task<IActionResult> Index(string? show, string? q, int page = 1)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var words = PagedQuery.Words(q);
        var noCrew = show == SlaPage.NoCrew;
        var orders = await overview.PageOpenOrdersAsync(words, show is "risk" or "breach" or SlaPage.Fixing ? show : null, noCrew ? 1 : page,
            supervisorId: show == SlaPage.Fixing && user.Role == Statuses.AppUserRole.Supervisor ? Me : null);
        var lines = orders.With(orders.Items.Select(o => SlaLine.From(o, now)).ToList());
        var figures = await dashboard.GetFiguresAsync();
        return View(new SlaPage(lines, await overview.CountOpenOrdersAsync(words), await targets.ListAsync(), figures.OnTimePercent,
            SupervisorId: user.Role == Statuses.AppUserRole.Supervisor ? Me : null,
            CanEditTargets: user.Role is Statuses.AppUserRole.Manager or Statuses.AppUserRole.Admin)
        {
            Months = await dashboard.ListOnTimeMonthsAsync(),
            WaitingCounts = await overview.CountWaitingAsync(),
            Waiting = noCrew ? await WaitingAsync(words, page, now) : null,
            HasReviewer = !noCrew || await crewAsks.HasReviewerAsync(),
            CanOpenAccounts = user.IsSuperAdmin(),
        });
    }

    private async Task<Paged<WaitingLine>> WaitingAsync(string? words, int page, DateTime now)
    {
        var found = await overview.PageWaitingAsync(words, page);
        return found.With(found.Items.Select(r => WaitingLine.From(r, now)).ToList());
    }

    /// <summary>Asks the city's reviewers for a crew for a report that waits for one.</summary>
    [HttpPost]
    public async Task<IActionResult> AskCrew(int reportId) => Reply(await crewAsks.AskAsync(reportId, Me));

    [HttpPost]
    public async Task<IActionResult> Escalate(int orderId, string reason) => Reply(await escalations.RaiseAsync(orderId, Me, reason ?? ""));

    /// <summary>Moves a job's deadline (City mode's Clock Tower). <paramref name="newDueAt"/> is UTC, as the server stores it.</summary>
    [HttpPost]
    public async Task<IActionResult> Extend(int orderId, DateTime? newDueAt, string reason, string? note, bool residentsTold = true)
    {
        if (newDueAt is null) return Reply(Result.Fail("Choose the new deadline."));
        return Reply(await escalations.ExtendDeadlineAsync(orderId, Me, newDueAt.Value, reason ?? "", note, residentsTold));
    }

    [HttpPost]
    public async Task<IActionResult> SetTarget(string priority, int respondHours, int fixHours) => Reply(await targets.SetAsync(Me, priority ?? "", respondHours, fixHours));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
