using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/profile. A crew member's own name, phone and password; passkeys are on /account/security.
// Staff who open the crew screens have their own profile at /admin/profile, so they are sent there.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class ProfileController(IProfileService profile, ICrewService crews, ICurrentUser user) : JsonReplyController
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        if (!CrewService.IsCrew(user.Role)) return Redirect("/admin/profile");
        var view = await profile.GetStaffAsync(Me);
        if (view is null) return Forbid();
        var crew = (await crews.GetCrewsAsync(Me, user.Role, user.MunicipalityId)).FirstOrDefault();
        return View(new CrewProfilePage(view, crew, crew is null ? 0 : await crews.CountFinishedAsync(crew.TeamId)));
    }

    [HttpPost] public async Task<IActionResult> Details(string fullName, string? phone) => Reply(await profile.UpdateStaffDetailsAsync(Me, fullName ?? "", phone), "Details saved.");
    [HttpPost] public async Task<IActionResult> Password(string currentPassword, string newPassword) => Reply(await profile.ChangePasswordAsync(Me, currentPassword ?? "", newPassword ?? ""), "Password updated.");
}
