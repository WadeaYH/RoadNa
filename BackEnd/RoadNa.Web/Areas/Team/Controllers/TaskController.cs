using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Team.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Work;
using RoadNa.Web.ViewModels;

namespace RoadNa.Web.Areas.Team.Controllers;

// Address: /team/task/12 (the page); the actions are /team/task/on-my-way/12, /arrived, /start, /note, /photo, /submit, /cant-finish,
// and for the messages about the job /messages (only the messages, to refresh them), /message, /remove-message-photo and /read. /remove-photo takes a crew photo out.
// Only the crew of the job acts (the leader also submits and gives the job back); the others only look.
[Area("Team")]
[AllowRoles(Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager)]
public class TaskController(
    ITaskBoardService board, IWorkOrderService work, IJobMessageService talk, IPhotoStorage storage, ICurrentUser user, TimeProvider clock) : JsonReplyController
{
    private const int MaxPhotosAtOnce = 4;

    private bool CanAct => user.Role is Statuses.AppUserRole.TeamMember or Statuses.AppUserRole.TeamLeader;
    private int Me => user.UserId ?? 0;

    // /team/task without a job number goes to the list.
    public IActionResult Index() => RedirectToAction("Index", "Tasks");

    [HttpGet("team/task/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var detail = await board.GetTaskAsync(id, Me, allCrews: !CanAct);
        if (detail is null) return RedirectToAction("Index", "Tasks");
        return View("Index", new TaskPage(detail, clock.GetUtcNow().UtcDateTime, user.Role == Statuses.AppUserRole.TeamLeader, CanAct,
            CanAct ? await talk.GetAsync(id, Me) : null, Me));
    }

    [HttpPost] public async Task<IActionResult> OnMyWay(int id) => CanAct ? Reply(await work.OnMyWayAsync(id, Me), "On the way. The supervisor can see this.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> Arrived(int id) => CanAct ? Reply(await work.ArrivedAsync(id, Me), "On site. Take the before photo next.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> Start(int id) => CanAct ? Reply(await work.StartWorkAsync(id, Me), "Work started.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> Note(int id, string body) => CanAct ? Reply(await work.AddNoteAsync(id, Me, body ?? ""), "Note added.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> Submit(int id) => CanAct ? Reply(await work.SubmitAsync(id, Me), "Sent to the supervisor for checking.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> CantFinish(int id, string reason) => CanAct ? Reply(await work.ReturnJobAsync(id, Me, reason ?? ""), "Returned to the reviewer. They will give it to another team.") : ViewOnly();

    [HttpGet]
    public async Task<IActionResult> Messages(int id) =>
        CanAct && await talk.GetAsync(id, Me) is { } found ? PartialView("_JobTalkLines", new JobTalkBox(found, clock.GetUtcNow().UtcDateTime, "/team/task")) : NotFound();

    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUpload)]
    public async Task<IActionResult> Message(int id, string? body, IFormFile? photo, CancellationToken cancel) =>
        CanAct ? Reply(await storage.AttachAsync(photo, url => talk.SendAsync(id, Me, body, url), cancel)) : ViewOnly();

    // ?photo= the photo, or for a message its number
    [HttpPost] public async Task<IActionResult> RemovePhoto(int id, int photo) => CanAct ? Reply(storage.PutAway(await work.RemovePhotoAsync(id, photo, Me)), "Photo removed.") : ViewOnly();
    [HttpPost] public async Task<IActionResult> RemoveMessagePhoto(int id, int message) => CanAct ? Reply(storage.PutAway(await talk.RemovePhotoAsync(id, message, Me))) : ViewOnly();

    [HttpPost, ByItself] public async Task<IActionResult> Read(int id, int last) => CanAct ? Reply(await talk.MarkReadAsync(id, Me, last)) : ViewOnly();

    // Photos taken with the phone camera: saved on disk first, then attached to the job. A photo the job refuses is removed again.
    [HttpPost]
    [RequestSizeLimit(PhotoStorage.MaxUploadOfFive)]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUploadOfFive)]
    public async Task<IActionResult> Photo(int id, string kind, List<IFormFile> photos, CancellationToken cancel)
    {
        if (!CanAct) return ViewOnly();
        if (photos.Count == 0) return Reply(Result.Fail("Choose a photo first."));
        if (photos.Count > MaxPhotosAtOnce) return Reply(Result.Fail($"Add up to {MaxPhotosAtOnce} photos at a time."));

        foreach (var file in photos)
        {
            await using var stream = file.OpenReadStream();
            var saved = await storage.SaveAsync(stream, file.FileName, cancel);
            if (!saved.Succeeded) return Reply(saved);
            var attached = await work.AddPhotoAsync(id, Me, kind, saved.Value);
            if (!attached.Succeeded) { storage.Delete([saved.Value]); return Reply(attached); }
        }
        return Reply(Result.Ok(), photos.Count == 1 ? "Photo added." : "Photos added.");
    }

    private IActionResult ViewOnly() => Refuse("Only the crew of this job can change it. Your role can look.");
}
