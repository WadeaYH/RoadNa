using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Controllers;

/// <summary>
/// The RoadNa AI chat box of the staff screens: POST /ai/ask with the question. Staff only; the assistant itself
/// refuses residents again and takes the role and city from the account, never from the browser.
/// </summary>
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class AiController(IAiAssistantService assistant, ICurrentUser user) : Controller
{
    [HttpPost]
    public async Task<IActionResult> Ask(string question)
    {
        var answer = await assistant.AskAsync(user.UserId ?? 0, question ?? "");
        if (!answer.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = answer.Succeeded, error = answer.Error, text = answer.Succeeded ? answer.Value.Text : "" });
    }
}
