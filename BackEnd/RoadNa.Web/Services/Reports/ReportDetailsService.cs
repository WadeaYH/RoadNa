using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Web.Services.Reports;

public sealed record TimelineEntry(string EventType, string? Note, DateTime At);
public sealed record CommentEntry(string Author, bool IsStaff, string Body, DateTime At);

/// <summary>Everything the resident's report page shows, gathered once. <c>Is...</c> and <c>Can...</c> flags are already worked out for the viewer.</summary>
public sealed record ReportDetails(
    Report Report, IReadOnlyList<string> PhotoUrls, IReadOnlyList<string> Flags, IReadOnlyList<TimelineEntry> Timeline,
    IReadOnlyList<CommentEntry> Comments, int Votes, int Followers, bool IsMine, bool HasVoted, bool IsFollowing,
    int? MyStars, bool CanRate, bool CanReopen, bool CanChange, int VolunteersHelped);

public interface IReportDetailsService
{
    /// <summary>The report as seen by one resident, or null when it does not exist (or belongs to another city).</summary>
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
    IRepository<AppUser> users,
    IReportActivityService activity,
    IReportHelpService help,
    TimeProvider clock) : IReportDetailsService
{
    private const int ReopenDays = 30;

    public async Task<ReportDetails?> GetAsync(int reportId, int viewerId)
    {
        var report = await reports.GetWithDetailsAsync(reportId);
        if (report is null) return null;

        var photoList = (await photos.ListAsync(p => p.ReportId == reportId)).OrderBy(p => p.Id).Select(p => p.Url).ToList();
        var flagList = (await flags.ListAsync(f => f.ReportId == reportId)).Select(f => f.Flag).ToList();
        var eventList = (await events.ListAsync(e => e.ReportId == reportId)).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToList();
        var commentRows = await activity.ListCommentsAsync(reportId);
        var authorIds = commentRows.Select(c => c.UserId).Distinct().ToList();
        var authors = (await users.ListAsync(u => authorIds.Contains(u.Id))).ToDictionary(u => u.Id);
        var comments = commentRows.Select(c => ToEntry(c, authors.GetValueOrDefault(c.UserId))).ToList();
        var rating = await ratings.FirstOrDefaultAsync(r => r.ReportId == reportId);

        var isMine = report.ReporterId == viewerId;
        var closedAt = eventList.LastOrDefault(e => e.EventType == Statuses.ReportEventEventType.Closed)?.CreatedAt;
        var closed = report.Stage == Statuses.ReportStage.Closed;
        var withinReopen = closedAt is not null && (clock.GetUtcNow().UtcDateTime - closedAt.Value).TotalDays <= ReopenDays;

        return new ReportDetails(
            report, photoList, flagList,
            eventList.Select(e => new TimelineEntry(e.EventType, e.Note, e.CreatedAt)).ToList(), comments,
            Votes: await activity.CountUpvotesAsync(reportId),
            Followers: await follows.CountAsync(f => f.ReportId == reportId),
            IsMine: isMine,
            HasVoted: await votes.AnyAsync(v => v.ReportId == reportId && v.UserId == viewerId),
            IsFollowing: await follows.AnyAsync(f => f.ReportId == reportId && f.UserId == viewerId),
            MyStars: rating?.Stars,
            CanRate: isMine && closed && rating is null,
            CanReopen: isMine && closed && withinReopen,
            CanChange: isMine && report.Stage == Statuses.ReportStage.Review,
            VolunteersHelped: await help.CountHelpedAsync(reportId));
    }

    private static CommentEntry ToEntry(Comment c, AppUser? author)
    {
        var staff = author is not null && author.Role != Statuses.AppUserRole.Resident;
        return new(staff ? "RoadNa team" : FirstNameAndInitial(author?.FullName ?? ""), staff, c.Body, c.CreatedAt);
    }

    // Neighbours see "Amira K.", never a full name.
    private static string FirstNameAndInitial(string full)
    {
        var parts = (full ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "Neighbour" : parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
    }
}
