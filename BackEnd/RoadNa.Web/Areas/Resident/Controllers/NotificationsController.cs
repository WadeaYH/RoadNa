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
    public async Task<IActionResult> Index()
    {
        var rows = (await notifications.ListAsync(user.UserId ?? 0)).Select(NoteRow.From).ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        var today = AmmanTime.DayStart(now);
        return View(new NotificationsPage(
            rows.Where(r => r.At >= today).ToList(), rows.Where(r => r.At < today).ToList(), rows.Count(r => r.Unread), now));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await notifications.MarkAllReadAsync(user.UserId ?? 0);
        return Json(new { ok = true });
    }
}
