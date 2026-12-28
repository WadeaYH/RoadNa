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
public class ArchiveController(IOverviewService overview, ICurrentUser user, TimeProvider clock) : Controller
{
    // The search, the filters and the page are all in the address, so Back works. The top-bar search arrives as ?q=.
    // ?month=2026-12 is the month of the chart "What happened to reports"; with &sent=1 the list has only the reports sent in it.
    public async Task<IActionResult> Index(string? q, string? outcome, string? dept, int? days, string? crews, string? month, int? sent, int page = 1)
    {
        var filter = Filter(q, outcome, dept, days, crews, month, sent);
        var rows = await overview.PageArchiveAsync(filter, page);
        var lines = rows.With(rows.Items.Select(r => new ArchiveLine(r)).ToList());
        var filtered = filter.Words is not null || !string.IsNullOrEmpty(outcome) || filter.Department is not null || filter.Since is not null || filter.SupervisorId is not null || filter.SentIn is not null;
        var chart = await overview.GetSentAsync(SentChart.Read(month));
        // A group is marked only while the list has exactly its reports.
        var exact = filter is { SentIn: not null, Words: null, Department: null, Since: null, SupervisorId: null };
        return View(new ArchivePage(lines, await overview.ListArchiveDepartmentsAsync(), filtered)
        {
            OnlyTheirCrews = filter.SupervisorId is not null,
            Sent = new SentChart(chart, exact ? filter.Outcome : null, WholeCity: filter.SupervisorId is not null),
            SentIn = filter.SentIn is { } sentIn ? SentChart.Name(sentIn, clock.GetUtcNow().UtcDateTime) : null,
        });
    }

    /// <summary>GET /admin/archive/export with the same filters: everything they find as an Excel file, not only one page.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? q, string? outcome, string? dept, int? days, string? crews, string? month, int? sent) =>
        File(await overview.ExportArchiveAsync(Filter(q, outcome, dept, days, crews, month, sent)), ExcelFile.ContentType,
            $"roadna-archive-{AmmanTime.ToLocal(clock.GetUtcNow().UtcDateTime):yyyy-MM-dd}.xlsx");

    // ?days= 1 (today, in Jordan), 30 or 90. ?crews=mine works for a supervisor only.
    private ArchiveFilter Filter(string? q, string? outcome, string? dept, int? days, string? crews, string? month, int? sent)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new ArchiveFilter(PagedQuery.Words(q), string.IsNullOrEmpty(outcome) ? null : outcome, string.IsNullOrEmpty(dept) ? null : dept,
            days switch { ArchivePage.Today => AmmanTime.DayStart(now), 30 or 90 => now.AddDays(-days.Value), _ => null },
            SupervisorId: crews == "mine" && user.Role == Statuses.AppUserRole.Supervisor ? user.UserId : null,
            SentIn: sent == 1 ? SentMonth.Of(SentChart.Read(month), now) : null);
    }

    [HttpGet]
    public async Task<IActionResult> History(int id)
    {
        var lines = await overview.GetHistoryAsync(id);
        if (lines is null) return NotFound();
        return Json(lines.Select(l => new { at = l.At.ToString("MMM d, yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture), who = l.Who, what = l.What }));
    }
}
