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
    public async Task<IActionResult> Index()
    {
        var rows = (await notifications.ListAsync(user.UserId ?? 0)).Select(StaffNote.From).ToList();
        var today = AmmanTime.ToLocal(clock.GetUtcNow().UtcDateTime).Date;
        return View(new StaffNotificationsPage(
            rows.Where(r => AmmanTime.ToLocal(r.At).Date >= today).ToList(), rows.Where(r => AmmanTime.ToLocal(r.At).Date < today).ToList(), rows.Count(r => r.Unread)));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await notifications.MarkAllReadAsync(user.UserId ?? 0);
        return Json(new { ok = true });
    }
}
