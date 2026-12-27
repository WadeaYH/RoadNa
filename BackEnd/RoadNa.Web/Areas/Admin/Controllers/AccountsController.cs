using RoadNa.Web.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/accounts. Super admin only: staff accounts (add, turn on or off), and the teams and departments of every city to look at.
// The super admin may manage accounts even though they may not act inside a city, so these actions are marked [AllowSuperAdminAction].
[Area("Admin")]
[AllowRoles()]
[AllCities]   // the super admin manages every city's accounts here, not only the working city's
public class AccountsController(IStaffAccountService accounts, INameReviewService names, ICurrentUser user, IOptions<SmtpOptions> smtp) : Controller
{
    private int Me => user.UserId ?? 0;

    // ?q= words, ?who= crews or a role, ?page= for the people, ?crews= for the page of crews.
    public async Task<IActionResult> Index(string? q, string? who, int page = 1, int crews = 1) =>
        View(new AccountsPage(await accounts.GetBoardAsync(PagedQuery.Words(q), who, page, crews), smtp.Value.Enabled, await names.ListAsync()));

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> Add(string name, string email, string role, int municipalityId, int? departmentId, string? jobTitle)
    {
        var result = await accounts.AddAsync(Me, new NewStaff(name ?? "", email ?? "", role ?? "", municipalityId, departmentId, jobTitle));
        return Reply(result.Succeeded, result.Error);
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> SetActive(int userId, bool active)
    {
        var result = await accounts.SetActiveAsync(Me, userId, active);
        return Reply(result.Succeeded, result.Error);
    }

    // "Names to look at": the account of the resident keeps working, whichever button is pressed.
    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> NameFine(int userId)
    {
        var result = await names.FineAsync(Me, userId);
        return Reply(result.Succeeded, result.Error);
    }

    [HttpPost, AllowSuperAdminAction]
    public async Task<IActionResult> AskName(int userId)
    {
        var result = await names.AskAsync(Me, userId);
        return Reply(result.Succeeded, result.Error);
    }

    private IActionResult Reply(bool ok, string error)
    {
        if (!ok) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok, error });
    }
}
