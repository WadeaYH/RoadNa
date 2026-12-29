using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Contact;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Controllers;

// Public screens: landing, public map, help, about us, contact us. Anyone may open them; a signed-in person starts with their own city, and ?city=zarqa shows another open one.
public class PublicController(IPublicPageService pages, IContactService letters, ICurrentUser user, ILogger<PublicController> log) : Controller
{
    // The last city a visitor chose on this device (js/public/city-menu.js writes it after a press). It is checked like the one in the address.
    private const string LastCity = "roadna_visit";
    public static CityWish WishOf(HttpRequest request, ICurrentUser user, string? city, int? report = null) => new(city, user.IsSignedIn ? null : request.Cookies[LastCity], report);
    private CityWish Wish(string? city, int? report = null) => WishOf(Request, user, city, report);

    // /public/help
    public IActionResult Help() => View();

    // /public/about
    public async Task<IActionResult> About() => View(await pages.GetAboutAsync());

    // /public/contact. The letter goes out as an email and is kept nowhere. { ok, error, field }: field is the one to correct.
    [HttpGet]
    public IActionResult Contact() => View();

    [HttpPost, EnableRateLimiting(AskLimits.Letter)]
    public async Task<IActionResult> Contact(string? kind, string? name, string? email, string? extra, string? message, string? website)
    {
        var answer = await letters.SendAsync(new Letter(kind, name, email, extra, message, website), HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");
        return Json(new { ok = answer.Sent, error = answer.Error, field = answer.Field });
    }

    // /public/landing   (?city=zarqa shows another open city)
    public async Task<IActionResult> Landing(string? city) => View(await pages.GetLandingAsync(user.MunicipalityId, user.ResidentId, Wish(city)));

    // /public/find-city: which open city is this place in? After a press on "Use my location" only. The place is not saved and not written down (PlaceAnswer).
    [HttpPost, EnableRateLimiting(AskLimits.FindCity)]
    public Task<IActionResult> FindCity(AskedPlace at) => this.AnswerPlaceAsync(log, async () =>
    {
        var found = await pages.FindCityAsync(at.Lat, at.Lng, at.AccuracyMeters);
        return new { ok = true, cities = found.Cities.Select(c => new { name = c.Name, slug = c.Slug }), sure = found.Sure, notOpen = found.NotOpen };
    });

    // /public/fix-photo/12: one of the two photos on the home page. Every other number answers "not found", and no browser keeps the photo,
    // so it is gone at once when somebody turns it off or the report is opened again.
    [HttpGet("public/fix-photo/{id:int}")]
    public async Task<IActionResult> FixPhoto(int id)
    {
        Response.Headers.CacheControl = "no-store";
        return await pages.OpenFixPhotoAsync(id) is { } photo ? File(photo.Content, photo.ContentType) : NotFound();
    }

    // /public/public-map   (?report=12 opens with that report picked; ?city=zarqa another open city; ?status= ?category= ?q= ?sort=votes filter and order it, ?page= is the list's page)
    public async Task<IActionResult> PublicMap(int? report, string? city, string? status, string? category, string? q, string? sort, int page = 1)
    {
        ViewData["Picked"] = report;
        return View(await pages.GetMapAsync(user.MunicipalityId, user.ResidentId, new MapQuery(status, category, q, sort, page), Wish(city, report)));
    }
}
