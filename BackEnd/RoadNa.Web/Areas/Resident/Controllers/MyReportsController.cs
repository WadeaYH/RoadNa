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
    public async Task<IActionResult> Index() =>
        View(new MyReportsPage(await ReportRow.ListAsync(reports, user.UserId ?? 0), clock.GetUtcNow().UtcDateTime));
}
