using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/ai (?chat=5 opens that chat). RoadNa AI as a full page for the crew. The chats themselves come from /ai/chats, for this person only.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader)]
public class AiController : Controller
{
    public IActionResult Index() => View();
}
