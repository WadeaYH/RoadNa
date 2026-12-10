using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Controllers;

// Public screens: landing, public map, help.
public class PublicController : Controller
{
    // /public/help
    public IActionResult Help() => View();

    // /public/landing
    public IActionResult Landing() => View();

    // /public/public-map
    public IActionResult PublicMap() => View();
}
