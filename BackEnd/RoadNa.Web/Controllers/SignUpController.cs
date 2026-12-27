using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Controllers;

/// <summary>
/// The small questions the sign up page asks while the form is filled in: a code for the email, is this code right, which city is this place in, could this be a name.
/// The account itself is made by /account/register, which asks everything that counts again.
/// </summary>
[Route("account")]
public class SignUpController(ISignUpCodeService codes, IHomeCityService homes, INameChecks names, ISignUpMemory memory, ICurrentUser user, ILogger<SignUpController> log) : Controller
{
    // /account/send-code. The same words, whether or not the email has an account.
    [HttpPost("send-code"), EnableRateLimiting(AskLimits.SendCode)]
    public async Task<IActionResult> SendCode(string? email)
    {
        if (user.IsSignedIn) return Refuse("You are signed in already.");
        var sent = await codes.SendAsync(email, memory.Browser);
        if (!sent.Succeeded) return Refuse(sent.Error);
        if (sent.Value.Browser is { } word) memory.Browser = word;
        return Json(new { ok = true, confirmed = sent.Value.Confirmed, wait = SignUpCodeService.WaitSeconds, shown = sent.Value.Shown });
    }

    // /account/check-code
    [HttpPost("check-code"), EnableRateLimiting(AskLimits.CheckCode)]
    public async Task<IActionResult> CheckCode(string? email, string? code)
    {
        var right = await codes.CheckAsync(email, code, memory.Browser);
        return right.Succeeded ? Json(new { ok = true }) : Refuse(right.Error);
    }

    // /account/check-name: "odd" only makes the page ask "Is this your full name?". It never stops anybody.
    [HttpPost("check-name"), ByItself, EnableRateLimiting(AskLimits.CheckName)]
    public async Task<IActionResult> CheckName(string? fullName)
    {
        var name = NameRules.Tidy(fullName);
        if (user.IsSignedIn || NameRules.Problem(name) is not null) return Json(new { ok = true, odd = false });
        return Json(new { ok = true, odd = await names.LooksOddAsync(name) });
    }

    // /account/find-place: at sign up it finds the city and the nearest area; in the profile of a resident it confirms the city they chose by hand.
    [HttpPost("find-place"), EnableRateLimiting(AskLimits.FindCity)]
    public Task<IActionResult> FindPlace(AskedPlace at) => this.AnswerPlaceAsync(log, async () =>
    {
        if (user.ResidentId is int me)
        {
            var done = await homes.ConfirmAsync(me, at.Lat, at.Lng, at.AccuracyMeters);
            return new { ok = done.Succeeded, error = done.Error, said = done.Succeeded ? done.Value : null };
        }
        if (user.IsSignedIn) return new { ok = false, error = "Only residents have a home city." };
        var found = await homes.FindAsync(at.Lat, at.Lng, at.AccuracyMeters);
        memory.FoundCities = [.. found.Places.Select(p => p.CityId)];
        return new { ok = true, places = found.Places, sure = found.Sure, notOpen = found.NotOpen };
    });

    private JsonResult Refuse(string error) => Json(new { ok = false, error });
}
