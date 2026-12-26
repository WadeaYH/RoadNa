using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Work;
using RoadNa.Web.ViewModels;

namespace RoadNa.Web.Areas.Admin.Controllers;

// Address: /admin/job/12 (the page), /admin/job/messages/12 (only the messages, to refresh them); the actions are
// /admin/job/message/12, /read, /more-time and /take-back. The services decide who may do what.
[Area("Admin")]
[AllowRoles(Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class JobController(
    IJobPageService pages, IJobMessageService talk, IEscalationService deadlines, IWorkOrderService work, IPhotoStorage storage,
    ICurrentUser user, TimeProvider clock) : JsonReplyController
{
    private int Me => user.UserId ?? 0;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // /admin/job without a job number
    public IActionResult Index() => Redirect(RoleHome.For(user.Role));

    [HttpGet("admin/job/{id:int}")]
    public async Task<IActionResult> Details(int id) =>
        await pages.GetAsync(id, Me, user.Role) is { } sheet ? View("Index", new JobPage(sheet, user.Role ?? "", Me, Now)) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Messages(int id) =>
        await talk.GetAsync(id, Me) is { } found ? PartialView("_JobTalkLines", new JobTalkBox(found, Now, "/admin/job")) : NotFound();

    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Message(int id, string? body, IFormFile? photo, CancellationToken cancel) =>
        Reply(await storage.AttachAsync(photo, url => talk.SendAsync(id, Me, body, url), cancel));

    [HttpPost, ByItself] public async Task<IActionResult> Read(int id, int last) => Reply(await talk.MarkReadAsync(id, Me, last));
    [HttpPost] public async Task<IActionResult> MoreTime(int id) => Reply(await deadlines.GiveHourAsync(id, Me));
    [HttpPost] public async Task<IActionResult> TakeBack(int id, string? reason) => Reply(await work.TakeBackAsync(id, Me, reason ?? ""));
}
