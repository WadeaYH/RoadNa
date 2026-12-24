using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/notifications. The signed-in resident's messages, newest first.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class NotificationsController(INotificationService notifications, ICurrentUser user, TimeProvider clock) : Controller
{
    // ?show=unread lists only what was not read yet.
    public async Task<IActionResult> Index(string? show, int page = 1)
    {
        var me = user.UserId ?? 0;
        var rows = await notifications.PageAsync(me, show == "unread", page);
        var now = clock.GetUtcNow().UtcDateTime;
        return View(new NotificationsPage(rows.With(rows.Items.Select(NoteRow.From).ToList()), show == "unread", await notifications.CountUnreadAsync(me), now));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await notifications.MarkAllReadAsync(user.UserId ?? 0);
        return Json(new { ok = true });
    }
}
