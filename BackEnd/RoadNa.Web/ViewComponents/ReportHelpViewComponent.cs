using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.ViewComponents;

/// <summary>
/// "Volunteers on this report", the same list on every staff screen. The crew's task page draws it with the page;
/// the review, check and archive screens load it from /admin/volunteers/report-help when a report is opened (js/admin/report-help.js).
/// </summary>
public sealed class ReportHelpViewComponent(IReportHelpService help) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int reportId) =>
        await help.ListAsync(reportId) is { Count: > 0 } people ? View(people) : Content("");
}
