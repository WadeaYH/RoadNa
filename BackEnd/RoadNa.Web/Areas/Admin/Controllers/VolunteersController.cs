using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/volunteers. The city's volunteer ads with who applied, offers of help from its residents, the people who signed the
// policy, and the policy itself. Small POST actions change them; after each one the page asks GET /admin/volunteers/board for fresh data.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Reviewer)]
public class VolunteersController(
    IVolunteerBoardService board, IVolunteerAdService ads, IVolunteerOfferService offers, IVolunteerPolicyService policy, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index() => View(await LoadPageAsync());

    [HttpGet]
    public async Task<IActionResult> Board() => Json((await LoadPageAsync()).Data);

    [HttpPost]
    public async Task<IActionResult> Post(string kind, string title, string place, string? details, int spots, DateTime? startsAt, DateTime? endsAt)
    {
        if (startsAt is null) return Reply(Result.Fail("Choose when it starts."));
        var request = new NewAd(kind ?? "", title ?? "", place ?? "", AmmanTime.ToUtc(startsAt.Value), spots, details, endsAt is DateTime end ? AmmanTime.ToUtc(end) : null);
        return Reply(await ads.PostAsync(Me, request));
    }

    [HttpPost] public async Task<IActionResult> Close(int adId) => Reply(await ads.CloseAsync(adId, Me));
    [HttpPost] public async Task<IActionResult> Accept(int applicationId) => Reply(await ads.AcceptAsync(applicationId, Me));
    [HttpPost] public async Task<IActionResult> Decline(int applicationId) => Reply(await ads.DeclineAsync(applicationId, Me));
    [HttpPost] public async Task<IActionResult> Hours(int applicationId, decimal hours) => Reply(await ads.RecordHoursAsync(applicationId, Me, hours));

    [HttpPost] public async Task<IActionResult> AcceptOffer(int offerId, int? adId) => Reply(await offers.AcceptAsync(offerId, Me, adId, null));
    [HttpPost] public async Task<IActionResult> DeclineOffer(int offerId, string reason) => Reply(await offers.DeclineAsync(offerId, Me, reason ?? ""));

    [HttpPost] public async Task<IActionResult> PublishPolicy(string body, string? changes) => Reply(await policy.PublishAsync(Me, body ?? "", changes));

    private async Task<VolunteersPage> LoadPageAsync() =>
        new(await board.GetManagerBoardAsync(user.MunicipalityId), user.Role == Statuses.AppUserRole.Manager);

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
