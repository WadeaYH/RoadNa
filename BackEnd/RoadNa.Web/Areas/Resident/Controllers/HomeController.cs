using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/home. The resident's own reports, fixes in their city this week, an open vote and their newest messages.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class HomeController(
    IProfileService profile, IReportService reports, IOverviewService overview, IProposalBoardService community, INotificationService notifications,
    ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index()
    {
        var me = user.UserId ?? 0;
        var now = clock.GetUtcNow().UtcDateTime;
        var who = await profile.GetAsync(me);
        if (who is null) return Forbid();

        var latest = (await reports.ListMineAsync(me)).Take(3).Select(ReportRow.From).ToList();
        var fixedThisWeek = (await overview.ListArchiveAsync(60))
            .Where(r => r.Stage == Statuses.ReportStage.Closed && r.ClosedAt >= now.AddDays(-7)).Take(3).ToList();
        var open = (await community.GetBoardAsync(me)).Where(p => p.State == ProposalState.Open).ToList();
        var news = (await notifications.ListAsync(me)).Take(3).Select(NoteRow.From).ToList();
        return View(new HomePage(who, latest, fixedThisWeek, open.Count, open.FirstOrDefault(), news, now));
    }
}
