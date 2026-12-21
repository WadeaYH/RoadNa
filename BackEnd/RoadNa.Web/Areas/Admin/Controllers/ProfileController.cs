using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/profile. A staff member's own name, phone and password (passkeys are on /account/security).
// Changing your own account is not acting inside a city, so the super admin may save here too.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class ProfileController(IProfileService profile, ICurrentUser user) : JsonReplyController
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        var view = await profile.GetStaffAsync(Me);
        return view is null ? Forbid() : View(view);
    }

    [HttpPost, AllowSuperAdminAction] public async Task<IActionResult> Details(string fullName, string? phone) => Reply(await profile.UpdateStaffDetailsAsync(Me, fullName ?? "", phone), "Details saved.");
    [HttpPost, AllowSuperAdminAction] public async Task<IActionResult> Password(string currentPassword, string newPassword) => Reply(await profile.ChangePasswordAsync(Me, currentPassword ?? "", newPassword ?? ""), "Password updated.");
}
