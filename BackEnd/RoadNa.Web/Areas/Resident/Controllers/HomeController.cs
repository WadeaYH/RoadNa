using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/home. The resident's own reports, fixes in their city this week, an open vote and their newest messages.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class HomeController(
    IProfileService profile, IReportService reports, IOverviewService overview, IProposalBoardService community, INotificationService notifications, IVolunteerBoardService volunteers,
    ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index()
    {
        var me = user.UserId ?? 0;
        var now = clock.GetUtcNow().UtcDateTime;
        var who = await profile.GetAsync(me);
        if (who is null) return Forbid();

        var mine = await ReportRow.ListAsync(reports, me, user.MunicipalityId);
        var lead = HomePage.PickLead(mine);
        var photo = lead is null ? null : await reports.FirstPhotoAsync(lead.Id);
        var vote = (await community.GetBoardAsync(me)).FirstOrDefault(p => p.State == ProposalState.Open);
        var help = await volunteers.GetResidentBoardAsync(me);
        var news = (await notifications.ListAsync(me)).Take(4).Select(NoteRow.From).ToList();
        return View(new HomePage(who, lead, photo, mine.Where(r => r != lead).OrderBy(r => r.Status.Key == "ended").Take(3).ToList(), await overview.ListArchiveAsync(60, user.MunicipalityId), vote, help?.FirstOpenAd, help?.OpenAds ?? 0, news, await notifications.CountUnreadAsync(me), now));
    }
}
