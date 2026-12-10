using Microsoft.AspNetCore.Mvc;

namespace RoadNa.Web.Controllers;

// The screen directory (every preview screen in one list) and the page-not-found screen.
public class HomeController : Controller
{
    [HttpGet("directory")]
    public IActionResult Directory() => View();

    [Route("not-found")]
    [Route("error")]
    public IActionResult NotFound404() { Response.StatusCode = 404; return View("NotFound"); }
}
