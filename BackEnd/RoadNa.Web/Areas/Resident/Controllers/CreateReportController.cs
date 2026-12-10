using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Areas.Resident.Controllers;

// Address: /resident/create-report. The wizard collects a camera photo, the phone's live position and the details,
// then posts everything once to /resident/create-report/submit.
[Area("Resident")]
[AllowRoles(Statuses.AppUserRole.Resident)]
public class CreateReportController(IReportService reports, IPhotoStorage photos, ICurrentUser user) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new CreateReportPage((await reports.ListCategoriesAsync()).Select(CategoryTile.From).ToList()));

    [HttpPost]
    [RequestFormLimits(MultipartBodyLengthLimit = 60_000_000)]
    public async Task<IActionResult> Submit([FromForm] SubmitReportForm form, CancellationToken cancel)
    {
        if (user.UserId is not { } reporterId) return Unauthorized();

        // The place comes from the phone, never from a map pin. The age is measured on the phone (so a wrong phone clock cannot hurt).
        if (!TryParse(form.Lat, out var lat) || !TryParse(form.Lng, out var lng) || form.AccuracyMeters is null || form.LocationAgeSeconds is null)
            return Fail("We could not read your location. Allow location access and try again.");

        var saved = new List<string>();
        foreach (var file in form.Photos)
        {
            await using var stream = file.OpenReadStream();
            var result = await photos.SaveAsync(stream, file.FileName, cancel);
            if (!result.Succeeded) { photos.Delete(saved); return Fail(result.Error); }
            saved.Add(result.Value);
        }

        var description = (form.Description ?? "").Trim();
        var request = new NewReport(
            Title: ReportTitle.From(description), Description: description, Lat: lat, Lng: lng,
            CategoryId: form.CategoryId, Address: string.IsNullOrWhiteSpace(form.Landmark) ? null : form.Landmark.Trim(),
            Flags: form.Flags ?? [], PhotoUrls: saved,
            LocationAccuracyMeters: form.AccuracyMeters, LocationTakenAt: DateTime.UtcNow.AddSeconds(-Math.Max(0, form.LocationAgeSeconds.Value)));

        var created = await reports.CreateAsync(reporterId, request);
        if (!created.Succeeded) { photos.Delete(saved); return Fail(created.Error); }

        return Json(new { ok = true, reference = created.Value.Reference, redirect = $"/resident/report-submitted?ref={created.Value.Reference}" });
    }

    private IActionResult Fail(string error)
    {
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Json(new { ok = false, error });
    }

    private static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

public sealed class SubmitReportForm
{
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public string[]? Flags { get; set; }
    public string? Landmark { get; set; }
    public string? Lat { get; set; }
    public string? Lng { get; set; }
    public int? AccuracyMeters { get; set; }
    public int? LocationAgeSeconds { get; set; }
    public List<IFormFile> Photos { get; set; } = [];
}
