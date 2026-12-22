using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/volunteer. Ads from every city, offering your own help, and "my volunteering". Small POST actions change things;
// after each one the page asks GET /resident/volunteer/board for fresh data.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident, Statuses.AppUserRole.Manager)]
public class VolunteerController(
    IVolunteerBoardService board, IVolunteerAdService ads, IVolunteerOfferService offers, IVolunteerPolicyService policy,
    IVolunteerProfileService profiles, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        var page = await LoadAsync();
        return page is null ? Forbid() : View(page);
    }

    [HttpGet]
    public async Task<IActionResult> Board()
    {
        var page = await LoadAsync();
        return page is null ? NotFound() : Json(page.Data);
    }

    [HttpPost] public async Task<IActionResult> Apply(int adId, string? note) => Reply(await ads.ApplyAsync(Me, adId, note));
    [HttpPost] public async Task<IActionResult> Withdraw(int applicationId) => Reply(await ads.WithdrawAsync(applicationId, Me));
    [HttpPost] public async Task<IActionResult> Offer(string kind, string what, string when) => Reply(await offers.OfferAsync(Me, kind ?? "", what ?? "", when ?? ""));
    [HttpPost] public async Task<IActionResult> WithdrawOffer(int offerId) => Reply(await offers.WithdrawAsync(offerId, Me));
    [HttpPost] public async Task<IActionResult> Available(bool on) => Reply(await policy.SetAvailableAsync(Me, on));

    [HttpPost]
    public async Task<IActionResult> Profile(bool canWork, bool canLend, string? skills, List<string> days, List<string> times, List<int> cities) =>
        Reply(await profiles.SaveAsync(Me, new ProfileInput(canWork, canLend, skills, days, times, cities)));

    /// <summary>The pen picture arrives as a data URL from the canvas; typing the name instead sends no picture.</summary>
    [HttpPost]
    public async Task<IActionResult> Sign(string? typedName, string? picture)
    {
        byte[]? png = null;
        var comma = picture?.IndexOf(',') ?? -1;
        if (comma > 0)
        {
            try { png = Convert.FromBase64String(picture![(comma + 1)..]); }
            catch (FormatException) { return Reply(Result.Fail("The signature picture could not be read.")); }
        }
        return Reply(await policy.SignAsync(Me, typedName, png));
    }

    private async Task<VolunteerPage?> LoadAsync()
    {
        var resident = await board.GetResidentBoardAsync(Me);
        return resident is null ? null : new VolunteerPage(resident);
    }

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
