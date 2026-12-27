using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Controllers;

// The site's front door, the page-not-found screen and the error screen.
public class HomeController(IPublicPageService pages, ICurrentUser user) : Controller
{
    // The home page of the site is the landing page, with the same ?city= as /public/landing. Its parts must stand in Views/Shared: from here Views/Public is not searched.
    [HttpGet("/")]
    public async Task<IActionResult> Index(string? city) =>
        View("~/Views/Public/Landing.cshtml", await pages.GetLandingAsync(user.MunicipalityId, user.ResidentId, PublicController.WishOf(Request, user, city)));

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
