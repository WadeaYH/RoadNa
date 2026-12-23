using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Controllers;

// The site's front door, the screen directory (Development only) and the page-not-found screen.
public class HomeController(IPublicPageService pages, ICurrentUser user, IWebHostEnvironment environment) : Controller
{
    // The home page of the site is the landing page.
    [HttpGet("/")]
    public async Task<IActionResult> Index() => View("~/Views/Public/Landing.cshtml", await pages.GetLandingAsync(user.MunicipalityId, user.ResidentId));

    // The list of screens is a developer's page: anywhere else the address does not exist.
    [HttpGet("directory")]
    public IActionResult Directory() => environment.IsDevelopment() ? View() : NotFound();

    [Route("not-found")]
    [Route("error")]
    public IActionResult NotFound404() { Response.StatusCode = 404; ViewData["Home"] = RoleHome.For(user.Role); return View("NotFound"); }
}
