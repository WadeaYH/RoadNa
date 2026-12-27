using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Reports;

/// <summary>What the reviewers' pages say about asking for a photo. <see cref="New"/>: the resident added one after the last question.</summary>
/// <param name="Asked">"Asked today, 11:20 am".</param>
public sealed record PhotoAskNote(string Asked, bool CanAsk, string? New)
{
    public static PhotoAskNote? From(PhotoAskRow? row, DateTime now) => row is null ? null : new(
        PhotoAsk.Said(row.AskedAt, now), PhotoAsk.MayAsk(row.AskedAt, now), row.AddedAt is { } at ? $"New photo {AmmanTime.Label(at, now)}" : null);
}

/// <summary>The rule and the words of "Ask for a photo". The message to the resident is also the record of the question.</summary>
public static class PhotoAsk
{
    public const string NotNeeded = "A reviewer has looked at your report, no photo is needed any more.";

    /// <summary>What a reviewer can pick, and how the resident reads it.</summary>
    public static readonly IReadOnlyList<(string Key, string Name, string Says)> Reasons =
    [
        ("dark", "Too dark", "The photo is too dark."),
        ("close", "Too close", "The photo is too close."),
        ("street", "Show the whole street", "Please show the whole street."),
    ];

    /// <summary>Once a day for each report, by the calendar in Jordan.</summary>
    public static bool MayAsk(DateTime? lastAskedAt, DateTime now) => lastAskedAt is not { } at || AmmanTime.Today(at) < AmmanTime.Today(now);

    public static string Said(DateTime askedAt, DateTime now) => $"Asked {AmmanTime.Label(askedAt, now)}";

    public static string Body(Report report, string? says, bool full) =>
        $"The city asks for another photo of {report.Reference}.{(says is null ? "" : $" {says}")}{(full ? $" Your report has {ReportService.MaxPhotos} photos already, so one must be replaced." : "")}";
}

/// <summary>A reviewer asks the resident who sent a report for another photo. Used by Review and assign and by the Live map.</summary>
public interface IPhotoAskService
{
    /// <summary>Sends the question and answers what both pages show then ("Asked today, 11:20 am"). No reason is fine.</summary>
    Task<Result<string>> AskAsync(int reportId, int reviewerId, string? reason);
}

public sealed class PhotoAskService(
    IReportRepository reports, INotificationRepository notes, IRepository<ReportPhoto> photos, IRepository<AppUser> users,
    INotificationService notifications, IUnitOfWork unitOfWork, TimeProvider clock) : IPhotoAskService
{
    // The same lock as a photo change and a decision: two reviewers never both ask, and nobody asks about a decided report.
    public async Task<Result<string>> AskAsync(int reportId, int reviewerId, string? reason)
    {
        try { return await unitOfWork.LockedAsync(ReportPhotos.Lock(reportId), () => AskLockedAsync(reportId, reviewerId, reason)); }
        catch (BusyException) { return Result<string>.Fail("The resident is changing the photos. Try again in a moment."); }
    }

    private async Task<Result<string>> AskLockedAsync(int reportId, int reviewerId, string? reason)
    {
        var report = await reports.FindAsync(reportId);
        var person = await users.FindAsync(reviewerId);
        if (report is null || person is not { IsActive: true, Role: Statuses.AppUserRole.Reviewer } || person.MunicipalityId != report.MunicipalityId)
            return Result<string>.Fail("Report not found.");
        if (report.Stage != Statuses.ReportStage.Review) return Result<string>.Fail("This report was already reviewed, so its photos stay.");

        string? says = null;
        if (!string.IsNullOrEmpty(reason))
        {
            says = PhotoAsk.Reasons.FirstOrDefault(r => r.Key == reason).Says;
            if (says is null) return Result<string>.Fail("Choose one of the listed reasons.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var last = (await notes.ListPhotoAsksAsync([reportId])).GetValueOrDefault(reportId);
        if (!PhotoAsk.MayAsk(last?.AskedAt, now)) return Result<string>.Fail($"{PhotoAsk.Said(last!.AskedAt, now)}. You can ask again tomorrow.");

        var full = await photos.CountAsync(p => p.ReportId == reportId) >= ReportService.MaxPhotos;
        notifications.Send(report.ReporterId, report, NotificationKinds.PhotoAsked, PhotoAsk.Body(report, says, full));
        await unitOfWork.SaveChangesAsync();
        return Result<string>.Ok(PhotoAsk.Said(now, now));
    }
}
