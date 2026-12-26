using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/ai (?chat=5 opens that chat). RoadNa AI as a full page for the crew. The chats themselves come from /ai/chats, for this person only.
// The super admin, who may open every screen, is sent to the staff page.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader)]
public class AiController(ICurrentUser user) : Controller
{
    public IActionResult Index() => CrewService.IsCrew(user.Role) ? View() : Redirect("/admin/ai");
}
