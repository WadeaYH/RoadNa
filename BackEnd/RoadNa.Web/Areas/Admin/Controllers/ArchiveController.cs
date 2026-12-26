using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Export;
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
        var filter = Filter(q, outcome, dept, days);
        var rows = await overview.PageArchiveAsync(filter, page);
        var lines = rows.With(rows.Items.Select(r => new ArchiveLine(r)).ToList());
        var filtered = filter.Words is not null || !string.IsNullOrEmpty(outcome) || filter.Department is not null || filter.Since is not null;
        return View(new ArchivePage(lines, await overview.ListArchiveDepartmentsAsync(), filtered));
    }

    /// <summary>GET /admin/archive/export with the same filters: everything they find as an Excel file, not only one page.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? q, string? outcome, string? dept, int? days) =>
        File(await overview.ExportArchiveAsync(Filter(q, outcome, dept, days)), ExcelFile.ContentType,
            $"roadna-archive-{AmmanTime.ToLocal(clock.GetUtcNow().UtcDateTime):yyyy-MM-dd}.xlsx");

    private ArchiveFilter Filter(string? q, string? outcome, string? dept, int? days) =>
        new(PagedQuery.Words(q), string.IsNullOrEmpty(outcome) ? null : outcome, string.IsNullOrEmpty(dept) ? null : dept,
            days is 30 or 90 ? clock.GetUtcNow().UtcDateTime.AddDays(-days.Value) : null);

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        var lines = await overview.GetHistoryAsync(id);
        if (lines is null) return NotFound();
        return Json(lines.Select(l => new { at = l.At.ToString("MMM d, yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture), who = l.Who, what = l.What }));
    }
}
