using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/profile. The resident's own details, privacy switches and password. Each form is a small POST.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class ProfileController(IProfileService profile, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index()
    {
        var view = await profile.GetAsync(Me);
        return view is null ? Forbid() : View(view);
    }

    [HttpPost] public async Task<IActionResult> Details(string fullName, string? phone, int? homeAreaId, bool nameIsRight)
    {
        var saved = await profile.UpdateDetailsAsync(Me, fullName ?? "", phone, homeAreaId, nameIsRight);
        // Not saved yet: the page asks "Is this your full name?" first.
        return saved is { Succeeded: true, Value: true } ? Json(new { ok = true, askName = true }) : Reply(saved);
    }
    [HttpPost] public async Task<IActionResult> Privacy(bool showFirstName, bool allowContact) => Reply(await profile.SetPrivacyAsync(Me, showFirstName, allowContact));
    [HttpPost] public async Task<IActionResult> Password(string currentPassword, string newPassword) => Reply(await profile.ChangePasswordAsync(Me, currentPassword ?? "", newPassword ?? ""));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
