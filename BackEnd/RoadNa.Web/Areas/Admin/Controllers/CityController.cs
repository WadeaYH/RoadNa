using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/city. Shows the screen; its data will come from services and a ViewModel.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class CityController : Controller
{
    public IActionResult Index() => View();
}
