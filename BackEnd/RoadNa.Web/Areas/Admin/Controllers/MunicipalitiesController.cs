using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/municipalities. Super admin only: every city on the platform with a few figures, and a map of them. View only.
[Area("Admin")]
[AllowRoles()]
[AllCities]   // the list of cities and their figures covers every city
public class MunicipalitiesController(IPlatformService platform) : Controller
{
    public async Task<IActionResult> Index() => View(new MunicipalitiesPage(await platform.ListMunicipalitiesAsync()));
}
