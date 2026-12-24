using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/notifications. What the bell in the staff sidebar opens: this person's messages, newest first.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class NotificationsController(INotificationService notifications, ICurrentUser user, TimeProvider clock) : Controller
{
    public async Task<IActionResult> Index(int page = 1)
    {
        var me = user.UserId ?? 0;
        var rows = await notifications.PageAsync(me, unreadOnly: false, page);
        return View(new StaffNotificationsPage(rows.With(rows.Items.Select(StaffNote.From).ToList()), await notifications.CountUnreadAsync(me),
            AmmanTime.DayStart(clock.GetUtcNow().UtcDateTime)));
    }

    // Pressing a message: /admin/notifications/open/5. LocalRedirect refuses any address outside this site.
    [HttpPost]
    public async Task<IActionResult> Open(int id, [FromServices] INotificationOpenService opener)
    {
        if (await opener.OpenAsync(id) is { } page) return LocalRedirect(page);
        TempData["NoteMessage"] = "That report cannot be opened any more.";
        return Redirect("/admin/notifications");
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await notifications.MarkAllReadAsync(user.UserId ?? 0);
        return Json(new { ok = true });
    }
}
