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

    // /public/public-map   (?report=12 opens with that report picked)
    public async Task<IActionResult> PublicMap(int? report)
    {
        ViewData["Picked"] = report;
        return View(await pages.GetMapAsync(user.MunicipalityId, user.ResidentId));
    }
}
