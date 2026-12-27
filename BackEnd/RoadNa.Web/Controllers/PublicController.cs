using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Controllers;

// Public screens: landing, public map, help. Anyone may open them; a signed-in person sees their own city.
public class PublicController(IPublicPageService pages, ICurrentUser user) : Controller
{
    // /public/help
    public IActionResult Help() => View();

    // /public/landing
    public async Task<IActionResult> Landing() => View(await pages.GetLandingAsync(user.MunicipalityId, user.ResidentId));

    // /public/fix-photo/12: one of the two photos on the home page. Every other number answers "not found", and no browser keeps the photo,
    // so it is gone at once when somebody turns it off or the report is opened again.
    [HttpGet("public/fix-photo/{id:int}")]
    public async Task<IActionResult> FixPhoto(int id)
    {
        Response.Headers.CacheControl = "no-store";
        return await pages.OpenFixPhotoAsync(id) is { } photo ? File(photo.Content, photo.ContentType) : NotFound();
    }

    // /public/public-map   (?report=12 opens with that report picked; ?status= ?category= ?q= ?sort=votes filter and order it, ?page= is the list's page)
    public async Task<IActionResult> PublicMap(int? report, string? status, string? category, string? q, string? sort, int page = 1)
    {
        ViewData["Picked"] = report;
        return View(await pages.GetMapAsync(user.MunicipalityId, user.ResidentId, new MapQuery(status, category, q, sort, page)));
    }
}
