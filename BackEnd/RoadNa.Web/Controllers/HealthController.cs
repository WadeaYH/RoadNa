using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Health;

namespace RoadNa.Web.Controllers;

// The health check is the one screen-less controller.
public class HealthController(DatabaseHealthService health) : Controller
{
    // /health shows whether the site can reach its database. It returns 503 when it cannot,
    // so a monitor or a deployment check can use it.
    [HttpGet("health")]
    public async Task<IActionResult> Index(CancellationToken cancel)
    {
        var report = await health.CheckAsync(cancel);
        Response.StatusCode = report.DatabaseReachable ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable;
        return Json(new
        {
            status = report.DatabaseReachable ? "ok" : "database unreachable",
            municipalities = report.Municipalities,
            liveMunicipalities = report.LiveMunicipalities,
            error = report.Error,
        });
    }
}
