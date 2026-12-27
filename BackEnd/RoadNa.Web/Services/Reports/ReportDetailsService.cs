using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Services.Reports;

public sealed record CommentEntry(string Author, bool IsStaff, string Body, DateTime At);

/// <summary>
/// Everything the resident's report page shows, gathered once. <c>Is...</c> and <c>Can...</c> flags are already worked out for the viewer.
/// <c>OtherCity</c> is the city that has the report when it is not the viewer's own.
/// <c>PhotoAsked</c> is the reviewer's question for another photo, for the person who sent the report, until a photo comes.
/// <c>FixPhotoUrl</c> is the crew's photo of the approved repair; it is null when the report is not fixed or no photo was taken.
/// </summary>
public sealed record ReportDetails(
    Report Report, IReadOnlyList<string> PhotoUrls, IReadOnlyList<string> Flags, IReadOnlyList<StatusStep> Timeline,
    IReadOnlyList<CommentEntry> Comments, int Votes, int Followers, bool IsMine, bool HasVoted, bool IsFollowing,
    int? MyStars, bool CanRate, bool CanReopen, bool CanChange, int VolunteersHelped, string? FixPhotoUrl, string? OtherCity = null, IReadOnlyList<ReviewPhoto>? Photos = null,
    string? PhotoAsked = null);

public interface IReportDetailsService
{
    /// <summary>The report as seen by one resident, or null when it does not exist (or is someone else's in another city).</summary>
    Task<ReportDetails?> GetAsync(int reportId, int viewerId);
}

public sealed class ReportDetailsService(
    IReportRepository reports,
    IRepository<ReportPhoto> photos,
    IRepository<ReportFlag> flags,
    IRepository<ReportEvent> events,
    IRepository<ReportVote> votes,
    IRepository<ReportFollow> follows,
    IRepository<Rating> ratings,
    IRepository<WorkPhoto> workPhotos,
    IRepository<AppUser> users,
    IVisitorReportRepository visitors,
    IReportActivityService activity,
    IReportHelpService help,
    INotificationRepository notes,
    TimeProvider clock) : IReportDetailsService
{
    private const int ReopenDays = ReportService.ReopenDays;

    public async Task<ReportDetails?> GetAsync(int reportId, int viewerId)
    {
        var report = await reports.GetWithDetailsAsync(reportId);
        if (report is null) return null;

        var photoRows = (await photos.ListAsync(p => p.ReportId == reportId)).OrderBy(p => p.Id).ToList();
        var photoList = photoRows.Select(p => p.Url).ToList();
        var flagList = (await flags.ListAsync(f => f.ReportId == reportId)).Select(f => f.Flag).ToList();
        var eventList = (await events.ListAsync(e => e.ReportId == reportId)).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToList();
        var commentRows = await activity.ListCommentsAsync(reportId);
        var authorIds = commentRows.Select(c => c.UserId).Distinct().ToList();
        var authors = (await users.ListAsync(u => authorIds.Contains(u.Id))).ToDictionary(u => u.Id);
        var staff = await visitors.ListStaffAsync(authorIds);   // the report may be in another city, where the accounts are hidden
        var comments = commentRows.Select(c => ToEntry(c, authors.GetValueOrDefault(c.UserId), staff.Contains(c.UserId))).ToList();
        var rating = await ratings.FirstOrDefaultAsync(r => r.ReportId == reportId);

        var isMine = report.ReporterId == viewerId;
        var homeId = (await users.FindAsync(viewerId))?.MunicipalityId;
        var closedAt = eventList.LastOrDefault(e => e.EventType == Statuses.ReportEventEventType.Closed)?.CreatedAt;
        var closed = report.Stage == Statuses.ReportStage.Closed;
        var withinReopen = closedAt is not null && (clock.GetUtcNow().UtcDateTime - closedAt.Value).TotalDays <= ReopenDays;

        return new ReportDetails(
            report, photoList, flagList,
            ResidentTimeline.Build(report, eventList), comments,
            Votes: await activity.CountUpvotesAsync(reportId),
            Followers: await follows.CountAsync(f => f.ReportId == reportId),
            IsMine: isMine,
            HasVoted: await votes.AnyAsync(v => v.ReportId == reportId && v.UserId == viewerId),
            IsFollowing: await follows.AnyAsync(f => f.ReportId == reportId && f.UserId == viewerId),
            MyStars: rating?.Stars,
            CanRate: isMine && closed && rating is null,
            CanReopen: isMine && closed && withinReopen,
            CanChange: isMine && report.Stage == Statuses.ReportStage.Review,
            VolunteersHelped: await help.CountHelpedAsync(reportId),
            FixPhotoUrl: closed ? await FixPhotoAsync(reportId) : null,
            OtherCity: homeId is int home && home != report.MunicipalityId ? CityName.Greater(report.Municipality.Name) : null,
            Photos: photoRows.Select(p => new ReviewPhoto(p.Id, p.Url, ReportPhotos.AddedLater(p, report) ? p.CreatedAt : null)).ToList(),
            PhotoAsked: isMine && (await notes.ListPhotoAsksAsync([reportId])).GetValueOrDefault(reportId) is { AddedAt: null } ask ? ask.Body : null);
    }

    // Only the repair the city approved: photos of a try that was sent back are not shown to residents.
    private async Task<string?> FixPhotoAsync(int reportId) =>
        (await workPhotos.ListAsync(p => p.WorkOrder.ReportId == reportId && p.WorkOrder.Status == Statuses.WorkOrderStatus.Approved && p.Kind == Statuses.WorkPhotoKind.After))
            .OrderByDescending(p => p.WorkOrderId).ThenByDescending(p => p.TakenAt).FirstOrDefault()?.Url;

    private static CommentEntry ToEntry(Comment c, AppUser? author, bool staff) =>
        new(staff ? "RoadNa team" : FirstNameAndInitial(author?.FullName ?? ""), staff, c.Body, c.CreatedAt);

    // Neighbours see "Amira K.", never a full name.
    private static string FirstNameAndInitial(string full)
    {
        var parts = (full ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "Neighbour" : parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
    }
}
