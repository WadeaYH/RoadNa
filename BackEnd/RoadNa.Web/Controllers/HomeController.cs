using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Controllers;

// The site's front door, the screen directory and the page-not-found screen.
public class HomeController : Controller
{
    // The home page of the site is the landing page.
    [HttpGet("/")]
    public IActionResult Index() => View("~/Views/Public/Landing.cshtml");

    [HttpGet("directory")]
    public IActionResult Directory() => View();

    [Route("not-found")]
    [Route("error")]
    public IActionResult NotFound404() { Response.StatusCode = 404; return View("NotFound"); }
}
