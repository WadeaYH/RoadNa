using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Controllers;

// The site's front door, the screen directory (Development only) the page-not-found screen and the error screen.
public class HomeController(IPublicPageService pages, ICurrentUser user, IWebHostEnvironment environment) : Controller
{
    // The home page of the site is the landing page.
    [HttpGet("/")]
    public async Task<IActionResult> Index() => View("~/Views/Public/Landing.cshtml", await pages.GetLandingAsync(user.MunicipalityId, user.ResidentId));

    // The list of screens is a developer's page: anywhere else the address does not exist.
    [HttpGet("directory")]
    public IActionResult Directory() => environment.IsDevelopment() ? View() : NotFound();

    // Program.cs shows this when a page failed. Opened by hand there is no failure, so the address does not exist.
    [Route("error")]
    public IActionResult Error()
    {
        if (HttpContext.Features.Get<IExceptionHandlerPathFeature>() is not { } failure) return NotFound404();
        Response.StatusCode = 500;
        ViewData["Home"] = RoleHome.For(user.Role);
        ViewData["Again"] = HttpMethods.IsGet(Request.Method) && Url.IsLocalUrl(failure.Path) ? failure.Path + Request.QueryString : null;
        return View("Error");
    }

    [Route("not-found")]
    public IActionResult NotFound404() { Response.StatusCode = 404; ViewData["Home"] = RoleHome.For(user.Role); return View("NotFound"); }
}
