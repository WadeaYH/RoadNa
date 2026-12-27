using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/report-details/12 (the page); the actions are /resident/report-details/vote/12 and so on. The page, and the small actions on it (each answers with JSON the page script reads).
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class ReportDetailsController(
    IReportDetailsService details, IReportService reports, IReportActivityService activity, IPhotoStorage storage, ICurrentUser user) : Controller
{
    private int Me => user.UserId ?? 0;

    [HttpGet("resident/report-details/{id:int}")]
    public async Task<IActionResult> Index(int id, string? photo = null)   // ?photo=asked: from the message "The city asks for a photo"
    {
        var report = await details.GetAsync(id, Me);
        if (report is null) return RedirectToAction("Index", "MyReports");
        ViewData["FromPhotoAsk"] = photo == "asked" && report.IsMine;
        return View(report);
    }

    [HttpPost] public async Task<IActionResult> Vote(int id, bool on) => Reply(on ? await activity.UpvoteAsync(id, Me) : await activity.RemoveUpvoteAsync(id, Me));
    [HttpPost] public async Task<IActionResult> Follow(int id, bool on) => Reply(on ? await activity.FollowAsync(id, Me) : await activity.UnfollowAsync(id, Me));
    [HttpPost] public async Task<IActionResult> Comment(int id, string body) => Reply(await activity.AddCommentAsync(id, Me, body));
    [HttpPost] public async Task<IActionResult> Rate(int id, int stars, string? comment) => Reply(await reports.RateAsync(id, Me, stars, comment));
    [HttpPost] public async Task<IActionResult> Reopen(int id, string reason) => Reply(await reports.ReopenAsync(id, Me, reason));
    [HttpPost] public async Task<IActionResult> Edit(int id, string description) => Reply(await reports.EditAsync(id, Me, ReportTitle.From(description), (description ?? "").Trim()));
    [HttpPost] public async Task<IActionResult> RemovePhoto(int id, int photo) => Reply(storage.PutAway(await reports.RemovePhotoAsync(id, photo, Me)));

    [HttpPost]
    [RequestSizeLimit(PhotoStorage.MaxUploadOfFive)]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoStorage.MaxUploadOfFive)]
    public async Task<IActionResult> AddPhotos(int id, List<IFormFile> photos, CancellationToken cancel)
    {
        if (photos.Count == 0) return Reply(Result.Fail("Choose a photo first."));
        foreach (var photo in photos)
        {
            var added = await storage.AttachAsync(photo, url => reports.AddPhotoAsync(id, Me, url!), cancel);
            if (!added.Succeeded) return Reply(added);
        }
        return Reply(Result.Ok());
    }

    [HttpPost] public async Task<IActionResult> Withdraw(int id) => Reply(await reports.WithdrawAsync(id, Me));

    private IActionResult Reply(Result result)
    {
        if (!result.Succeeded) Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = result.Succeeded, error = result.Error });
    }
}
