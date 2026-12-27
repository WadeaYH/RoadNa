using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Controllers;

/// <summary>/live/count: how many of my own messages are not read, the same number as on the notifications page. js/live.js asks it after news.</summary>
[Authorize]
public sealed class LiveController(INotificationService notifications, ICurrentUser user) : Controller
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Count() => Json(new { count = await notifications.CountUnreadAsync(user.UserId ?? 0) });
}
