using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Base class for screens whose page script posts small actions. Every action answers with JSON the script reads:
/// <c>{ ok, error }</c>, plus a <c>message</c> for the toast when the action has something to tell.
/// </summary>
public abstract class JsonReplyController : Controller
{
    protected IActionResult Reply(Result result, string? message = null)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error, message });
    }

    protected IActionResult Refuse(string error)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Json(new { ok = false, error });
    }
}
