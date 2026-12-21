using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/archive. Finished reports of the city; a click loads the history of one (GET /admin/archive/history?id=12).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer)]
public class ArchiveController(IOverviewService overview, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new ArchivePage((await overview.ListArchiveAsync()).Select(r => new ArchiveLine(r)).OrderByDescending(l => l.Finished).ToList(), clock.GetUtcNow().UtcDateTime, false));

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        var lines = await overview.GetHistoryAsync(id);
        if (lines is null) return NotFound();
        return Json(lines.Select(l => new { at = l.At.ToString("MMM d, yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture), who = l.Who, what = l.What }));
    }
}
