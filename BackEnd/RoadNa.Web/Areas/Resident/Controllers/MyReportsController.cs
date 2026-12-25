using RoadNa.Web.Repositories;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/my-reports. The signed-in resident's own reports, newest first.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class MyReportsController(IReportService reports, ICurrentUser user, TimeProvider clock) : Controller
{
    // ?show= open, fixed or closed, ?q= words, ?sort=oldest, ?page=.
    public async Task<IActionResult> Index(string? show, string? q, string? sort, int page = 1)
    {
        var me = user.UserId ?? 0;
        var words = PagedQuery.Words(q);
        var stages = show is "open" or "fixed" or "closed" ? Statuses.ReportStage.All.Where(s => ReportStatus.Of(s).Group == show).ToArray() : null;
        var found = await reports.PageMineAsync(me, stages, words, sort == "oldest", page);
        var rows = found.With(await ReportRow.DecorateAsync(reports, found.Items, user.MunicipalityId));
        return View(new MyReportsPage(rows, await reports.CountMineAsync(me, words), stages is null ? "all" : show!, words is not null));
    }
}
