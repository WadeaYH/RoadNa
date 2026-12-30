using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/volunteers. The city's volunteer ads with who applied, offers of help from its residents, the people who signed the
// policy, and the policy itself. Small POST actions change them; after each one the page draws itself again (js/list.js).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Reviewer)]
public class VolunteersController(
    IVolunteerBoardService board, IVolunteerAdService ads, IVolunteerOfferService offers, IVolunteerPolicyService policy,
    IVolunteerInviteService invites, IVolunteerAskService asks, IAdMatchService matches, IPhotoStorage storage, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?tab= the open tab, ?past= finished ads, ?done= answered offers, ?vols= volunteers with their filters ?kind=, ?day= and ?date=.
    public async Task<IActionResult> Index(string? kind, string? day, DateOnly? date, int past = 1, int done = 1, int vols = 1) =>
        View(new VolunteersPage(await board.GetManagerBoardAsync(user.MunicipalityId, new VolunteerPages(past, done, vols, kind, day, date)),
            user.Role == Statuses.AppUserRole.Manager, user.MunicipalityId is int cityId ? await matches.ListForCityAsync(cityId) : []));

    /// <summary>The report pickers ask here while the manager types. Only what the list shows is sent.</summary>
    [HttpGet]
    public async Task<IActionResult> Reports(string? q) =>
        Json((await board.SearchReportsAsync(user.MunicipalityId, q)).Select(r => new { id = r.Id, number = r.Reference, title = r.Title, area = r.Area }));

    /// <summary>One picture may go with the ad.</summary>
    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Post(string kind, string title, string place, string? details, int spots, DateTime? startsAt, DateTime? endsAt, int? reportId,
        IFormFile? photo, CancellationToken cancel)
    {
        if (startsAt is null) return Reply(Result.Fail("Choose when it starts."));
        var request = new NewAd(kind ?? "", title ?? "", place ?? "", AmmanTime.ToUtc(startsAt.Value), spots, details, endsAt is DateTime end ? AmmanTime.ToUtc(end) : null, reportId);
        // The page opens the matches of the new ad, so it needs its number.
        int? adId = null;
        var posted = await storage.AttachAsync(photo, async url =>
        {
            var ad = await ads.PostAsync(Me, request with { PhotoUrl = url });
            if (ad.Succeeded) adId = ad.Value.Id;
            return ad;
        }, cancel);
        return posted.Succeeded ? Json(new { ok = true, adId }) : Reply(posted);
    }

    /// <summary>Another picture on an open ad. Without a file the ad has none.</summary>
    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Picture(int adId, IFormFile? photo, CancellationToken cancel) =>
        Reply(await storage.ReplaceAsync(photo, url => ads.SetPictureAsync(adId, Me, url), cancel));

    [HttpPost] public async Task<IActionResult> Close(int adId) => Reply(await ads.CloseAsync(adId, Me));
    [HttpPost] public async Task<IActionResult> Accept(int applicationId) => Reply(await ads.AcceptAsync(applicationId, Me));
    [HttpPost] public async Task<IActionResult> Decline(int applicationId) => Reply(await ads.DeclineAsync(applicationId, Me));
    [HttpPost] public async Task<IActionResult> Help(int applicationId, decimal? hours, string? items) => Reply(await ads.RecordHelpAsync(applicationId, Me, hours, items));

    [HttpPost] public async Task<IActionResult> AcceptOffer(int offerId, int? adId, int? reportId) => Reply(await offers.AcceptAsync(offerId, Me, adId, reportId));
    [HttpPost] public async Task<IActionResult> OfferReceived(int offerId, decimal? hours, string? items) => Reply(await offers.RecordReceivedAsync(offerId, Me, hours, items));
    [HttpPost] public async Task<IActionResult> OfferReturned(int offerId) => Reply(await offers.RecordReturnedAsync(offerId, Me));
    [HttpPost] public async Task<IActionResult> DeclineOffer(int offerId, string reason) => Reply(await offers.DeclineAsync(offerId, Me, reason ?? ""));

    /// <summary>Invites one person by hand, or (<paramref name="together"/>) the people of the list who fit well.</summary>
    [HttpPost]
    public async Task<IActionResult> Invite(int adId, List<int> userIds, bool together)
    {
        var done = together ? await invites.InviteTogetherAsync(Me, adId, userIds)
            : userIds is [var one] ? await invites.InviteAsync(Me, adId, one) : Result<InvitesSent>.Fail("Choose one person.");
        return done.Succeeded ? Json(new { ok = true, sent = done.Value.Sent, busy = done.Value.Busy, leftOut = done.Value.LeftOut }) : Reply(done);
    }
    [HttpPost] public async Task<IActionResult> TakeBackInvite(int applicationId) => Reply(await invites.TakeBackAsync(applicationId, Me));

    /// <summary>Asks one volunteer for one report. <paramref name="from"/> and <paramref name="to"/> are minutes after midnight.</summary>
    [HttpPost]
    public async Task<IActionResult> AskForReport(int userId, int? reportId, string? what, DateOnly? day, int? from, int? to) =>
        Reply(await asks.AskAsync(Me, userId, new AskInput(reportId, what, day, from, to)));
    [HttpPost] public async Task<IActionResult> TakeBackAsk(int offerId) => Reply(await asks.TakeBackAsync(offerId, Me));

    /// <summary>The "Volunteers on this report" list as HTML, empty when nobody was accepted. Used by the review, check and archive screens.</summary>
    [HttpGet]
    public IActionResult ReportHelp(int reportId) => ViewComponent("ReportHelp", new { reportId });

    [HttpPost] public async Task<IActionResult> PublishPolicy(string body, string? changes) => Reply(await policy.PublishAsync(Me, body ?? "", changes));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
