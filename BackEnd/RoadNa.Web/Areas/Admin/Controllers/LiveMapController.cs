using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/live-map. Shows the screen; its data will come from services and a ViewModel.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Manager)]
public class LiveMapController : Controller
{
    public IActionResult Index() => View();
}
