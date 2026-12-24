using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/archive. Finished reports of the city; a click loads the history of one (GET /admin/archive/history?id=12).
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager, Statuses.AppUserRole.Reviewer)]
public class ArchiveController(IOverviewService overview, TimeProvider clock) : Controller
{
    // The search, the filters and the page are all in the address, so Back works. The top-bar search arrives as ?q=.
    public async Task<IActionResult> Index(string? q, string? outcome, string? dept, int? days, int page = 1)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var filter = new ArchiveFilter(PagedQuery.Words(q), outcome, string.IsNullOrEmpty(dept) ? null : dept,
            days is 30 or 90 ? now.AddDays(-days.Value) : null);
        var rows = await overview.PageArchiveAsync(filter, page);
        var lines = rows.With(rows.Items.Select(r => new ArchiveLine(r)).ToList());
        var filtered = filter.Words is not null || !string.IsNullOrEmpty(outcome) || filter.Department is not null || filter.Since is not null;
        return View(new ArchivePage(lines, await overview.ListArchiveDepartmentsAsync(), filtered));
    }

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        var lines = await overview.GetHistoryAsync(id);
        if (lines is null) return NotFound();
        return Json(lines.Select(l => new { at = l.At.ToString("MMM d, yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture), who = l.Who, what = l.What }));
    }
}
