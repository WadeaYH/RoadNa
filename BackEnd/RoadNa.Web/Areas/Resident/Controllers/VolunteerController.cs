using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/volunteer. Ads from every city, offering your own help, and "my volunteering". Small POST actions change things;
// after each one the page asks GET /resident/volunteer/board for fresh data.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident, Statuses.AppUserRole.Manager)]
public class VolunteerController(
    IVolunteerBoardService board, IVolunteerAdService ads, IVolunteerOfferService offers, IVolunteerPolicyService policy,
    IVolunteerProfileService profiles, IVolunteerAskService asks, IVolunteerInviteService invites, IThingCheckService checks, IPhotoStorage storage, ICurrentUser user) : Controller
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

    /// <summary><paramref name="times"/> is the list js/time-pick.js makes, as JSON.</summary>
    [HttpPost]
    public async Task<IActionResult> Offer(string kind, string what, string? times) =>
        FreeTimes.Read(times) is { } free ? Reply(await offers.OfferAsync(Me, kind ?? "", what ?? "", free)) : Reply(Unreadable);

    [HttpPost]
    public async Task<IActionResult> ChangeOffer(int offerId, string what, string? times) =>
        FreeTimes.Read(times) is { } free ? Reply(await offers.ChangeAsync(offerId, Me, what ?? "", free)) : Reply(Unreadable);

    /// <summary>A thing to lend or give, new or changed. The new pictures come as files, in the order of the "new" words in <see cref="ThingForm.Pictures"/>.</summary>
    [HttpPost]
    [RequestSizeLimit(Things.MaxUpload)]
    [RequestFormLimits(MultipartBodyLengthLimit = Things.MaxUpload)]
    public async Task<IActionResult> Thing([FromForm] ThingForm form, CancellationToken cancel)
    {
        if (FreeTimes.Read(form.Times) is not { } free) return Reply(Unreadable);
        var pictures = new List<ThingPicture>();
        var saved = new List<string>();
        var done = false;
        try
        {
            if (form.Pictures.Count > Things.MaxPictures) return Reply(Result.Fail($"Add up to {Things.MaxPictures} pictures."));
            foreach (var picture in form.Pictures)
            {
                if (int.TryParse(picture, out var id)) { pictures.Add(new ThingPicture(id, null)); continue; }
                if (saved.Count == form.Photos.Count) return Reply(Result.Fail("One of the pictures did not arrive. Please try again."));
                await using var stream = form.Photos[saved.Count].OpenReadStream();
                var photo = await storage.SaveAsync(stream, form.Photos[saved.Count].FileName, cancel);
                if (!photo.Succeeded) return Reply(photo);
                saved.Add(photo.Value);
                pictures.Add(new ThingPicture(null, photo.Value));
            }
            var input = new ThingInput(form.Name, form.Type, form.Quantity, form.Give, form.BackBy, form.Condition, form.Delivery, form.WithDriver, form.Note);
            var result = await offers.SaveThingAsync(Me, form.OfferId, input, free, pictures, form.AdId);
            done = result.Succeeded;
            return result.Succeeded ? Json(new { ok = true, offerId = result.Value.Id, joined = result.Value.AdId is not null }) : Reply(result);
        }
        finally { if (!done) storage.Delete(saved); }
    }

    /// <summary>How the check of one of my things goes. The page asks it again and again while it waits.</summary>
    [HttpGet]
    public async Task<IActionResult> Check(int offerId) => VolunteerPage.Check(await checks.GetAsync(offerId, Me)) is { } card ? Json(card) : NotFound();
    /// <summary>The answer to a check: an explanation, or the unit it asked for.</summary>
    [HttpPost] public async Task<IActionResult> CheckAgain(int offerId, string? explanation, string? unit) => Reply(await checks.AgainAsync(offerId, Me, explanation, unit));
    [HttpPost] public async Task<IActionResult> StopCheck(int offerId) => Reply(await checks.StopAsync(offerId, Me));

    [HttpPost] public async Task<IActionResult> WithdrawOffer(int offerId) => Reply(await offers.WithdrawAsync(offerId, Me));
    /// <summary>Yes or no to a question of the city for one report.</summary>
    [HttpPost] public async Task<IActionResult> AnswerAsk(int offerId, bool yes) => Reply(await asks.AnswerAsync(offerId, Me, yes));
    /// <summary>Yes or no to an invitation to an ad. An ad for things is answered with a thing: <see cref="OfferForAd"/>, or the form <see cref="Thing"/>.</summary>
    [HttpPost] public async Task<IActionResult> AnswerInvite(int applicationId, bool yes) => Reply(await invites.AnswerAsync(applicationId, Me, yes));
    [HttpPost] public async Task<IActionResult> OfferForAd(int applicationId, int offerId) => Reply(await invites.OfferThingAsync(applicationId, Me, offerId));
    [HttpPost] public async Task<IActionResult> Available(bool on) => Reply(await policy.SetAvailableAsync(Me, on));

    [HttpPost]
    public async Task<IActionResult> Profile(bool canWork, bool canLend, string? skills, string? times, List<int> cities) =>
        FreeTimes.Read(times) is { } free ? Reply(await profiles.SaveAsync(Me, new ProfileInput(canWork, canLend, skills, free, cities))) : Reply(Unreadable);

    private static Result Unreadable => Result.Fail("We could not read your times. Load the page again.");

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

/// <summary>The form "Lend or give something".</summary>
public sealed class ThingForm
{
    /// <summary>The offer that is changed; empty for a new one.</summary>
    public int? OfferId { get; set; }
    /// <summary>The ad the city invited them to, when the thing is the answer to that.</summary>
    public int? AdId { get; set; }
    public string? Name { get; set; }
    public string? Type { get; set; }
    public int? Quantity { get; set; }
    public bool Give { get; set; }
    public DateOnly? BackBy { get; set; }
    public string? Condition { get; set; }
    public string? Delivery { get; set; }
    public bool WithDriver { get; set; }
    public string? Note { get; set; }
    public string? Times { get; set; }
    /// <summary>The pictures in their order: the number of a saved one, or "new" for the next file.</summary>
    public List<string> Pictures { get; set; } = [];
    public List<IFormFile> Photos { get; set; } = [];
}
