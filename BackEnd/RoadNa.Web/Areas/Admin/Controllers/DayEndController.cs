using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/day-end?date=2026-12-27. The jobs that were finished on one day; without a date, today. The dashboard links here.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class DayEndController(IDayEndService days, IWorkingCityService cities, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(string? date)
    {
        DateOnly? day = DateOnly.TryParseExact(date, DayEndPage.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var asked) ? asked : null;
        return View(new DayEndPage(await days.GetAsync(user.UserId ?? 0, user.Role, day),
            (await cities.GetAsync()).Current?.ShortName ?? "Your city", clock.GetUtcNow().UtcDateTime));
    }
}
