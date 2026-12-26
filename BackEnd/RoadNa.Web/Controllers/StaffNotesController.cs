using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.ViewModels;

namespace RoadNa.Web.Controllers;

/// <summary>The messages of a signed-in staff or crew member: /admin/notifications and /team/notifications are this same page in their own frame.
/// Everything here is only about the person's own messages and choices.</summary>
public abstract class StaffNotesController(INotificationService notifications, IStaffEmailService email, ICurrentUser user, TimeProvider clock, string address) : JsonReplyController
{
    protected ICurrentUser Person => user;
    private int Me => user.UserId ?? 0;

    public async Task<IActionResult> Index(int page = 1)
    {
        var found = await notifications.StaffPageAsync(Me, page);
        return View(new StaffNotificationsPage(found.Rows.With(found.Rows.Items.Select(n => StaffNote.From(n, found.Asking.Contains(n.Id))).ToList()),
            found.Asking.Count, found.Unread, await email.ListChoicesAsync(Me), email.Ready, clock.GetUtcNow().UtcDateTime, address));
    }

    // Pressing a message: .../open/5. LocalRedirect refuses any address outside this site.
    [HttpPost]
    public async Task<IActionResult> Open(int id, [FromServices] INotificationOpenService opener)
    {
        if (await opener.OpenAsync(id) is { } page) return LocalRedirect(page);
        TempData["NoteMessage"] = "That report cannot be opened any more.";
        return LocalRedirect(address);
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        await notifications.MarkAllReadAsync(Me);
        return Json(new { ok = true });
    }

    /// <summary>One switch of "How we tell you": .../email with the message (job-late, decision or sent-back) and on or off.</summary>
    [HttpPost]
    public async Task<IActionResult> Email(string? key, bool on) => Reply(await email.SetChoiceAsync(Me, key, on));
}
