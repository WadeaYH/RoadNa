using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Areas.Admin.Controllers;

/// <summary>Base of the crew, people and vehicle pages. Their scripts read <c>{ ok, error, stale, id }</c>: with
/// <c>stale</c> someone else saved first, so the page draws itself again.</summary>
public abstract class CrewReplyController(ICurrentUser user) : Controller
{
    protected int Me => user.UserId ?? 0;
    protected string? Role => user.Role;

    protected IActionResult Reply(Result result, int? id = null)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, stale = result.Error == CrewChanges.Stale, id });
    }
}
