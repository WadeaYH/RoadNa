using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/profile. A crew member's own name, phone and password; passkeys are on /account/security.
// Staff who open the crew screens have their own profile at /admin/profile, so they are sent there.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class ProfileController(IProfileService profile, ICurrentUser user) : JsonReplyController
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        if (!Services.Work.CrewService.IsCrew(user.Role)) return Redirect("/admin/profile");
        var view = await profile.GetStaffAsync(Me);
        return view is null ? Forbid() : View(new CrewProfilePage(view));
    }

    [HttpPost] public async Task<IActionResult> Details(string fullName, string? phone) => Reply(await profile.UpdateStaffDetailsAsync(Me, fullName ?? "", phone), "Details saved.");
    [HttpPost] public async Task<IActionResult> Password(string currentPassword, string newPassword) => Reply(await profile.ChangePasswordAsync(Me, currentPassword ?? "", newPassword ?? ""), "Password updated.");
}
