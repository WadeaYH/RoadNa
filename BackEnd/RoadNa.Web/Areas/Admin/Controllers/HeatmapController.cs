using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/heatmap. The page hands its script the last 90 days of reports (points), the areas and the crews as JSON.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class HeatmapController(IOverviewService overview) : Controller
{
    public async Task<IActionResult> Index() => View(await overview.GetHeatmapAsync());
}
