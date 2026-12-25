using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/report-submitted?ref=RN-2026-0001. Shown right after sending a report.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class ReportSubmittedController(IReportService reports, ICurrentUser user) : Controller
{
    public async Task<IActionResult> Index(string? @ref)
    {
        var mine = await reports.ListMineAsync(user.UserId ?? 0);
        var report = mine.FirstOrDefault(r => r.Reference == @ref);
        if (report is null) return RedirectToAction("Index", "MyReports");
        return View(new ReportSubmittedPage(ReportRow.From(report, user.MunicipalityId), (User.FindFirst(AppClaims.FullName)?.Value ?? "neighbor").Split(' ')[0]));
    }
}
