using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/ai (?chat=5 opens that chat). RoadNa AI as a full page. The chats themselves come from /ai/chats, for this person only.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class AiController : Controller
{
    public IActionResult Index() => View();
}
