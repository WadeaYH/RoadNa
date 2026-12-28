using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Reports;

/// <summary>What neighbours do around a report: upvote it, comment on it, follow it for updates.</summary>
public interface IReportActivityService
{
    Task<Result> UpvoteAsync(int reportId, int userId);
    Task<Result> RemoveUpvoteAsync(int reportId, int userId);
    Task<int> CountUpvotesAsync(int reportId);
    Task<Result> AddCommentAsync(int reportId, int userId, string body);
    Task<List<Comment>> ListCommentsAsync(int reportId);
    Task<Result> FollowAsync(int reportId, int userId);
    Task<Result> UnfollowAsync(int reportId, int userId);
}

public sealed class ReportActivityService(
    IReportRepository reports,
    IRepository<AppUser> users,
    IRepository<ReportVote> votes,
    IRepository<Comment> comments,
    IRepository<ReportFollow> follows,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IReportActivityService
{
    public async Task<Result> UpvoteAsync(int reportId, int userId)
    {
        var (report, _, error) = await LoadAsync(reportId, userId);
        if (report is null) return Result.Fail(error);
        if (report.ReporterId == userId) return Result.Fail("You cannot upvote your own report.");
        if (!Statuses.OpenReportStages.Contains(report.Stage)) return Result.Fail("This report is not open any more.");
        if (await votes.AnyAsync(v => v.ReportId == reportId && v.UserId == userId)) return Result.Fail("You already upvoted this report.");

        votes.Add(new ReportVote { ReportId = reportId, UserId = userId, CreatedAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RemoveUpvoteAsync(int reportId, int userId)
    {
        var vote = await votes.FirstOrDefaultAsync(v => v.ReportId == reportId && v.UserId == userId);
        if (vote is null) return Result.Fail("You have not upvoted this report.");
        votes.Remove(vote);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public Task<int> CountUpvotesAsync(int reportId) => votes.CountAsync(v => v.ReportId == reportId);

    public async Task<Result> AddCommentAsync(int reportId, int userId, string body)
    {
        var (report, _, error) = await LoadAsync(reportId, userId);
        if (report is null) return Result.Fail(error);
        body = body.Trim();
        if (body.Length is 0 or > 1000) return Result.Fail("A comment is 1 to 1000 characters.");

        comments.Add(new Comment { ReportId = reportId, UserId = userId, Body = body, CreatedAt = clock.GetUtcNow().UtcDateTime });
        if (report.ReporterId != userId)
            notifications.Send(report.ReporterId, report, NotificationKinds.Comment, $"New comment on {report.Reference}: {body}", "on the report page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<List<Comment>> ListCommentsAsync(int reportId) =>
        (await comments.ListAsync(c => c.ReportId == reportId)).OrderBy(c => c.CreatedAt).ToList();

    public async Task<Result> FollowAsync(int reportId, int userId)
    {
        var (report, _, error) = await LoadAsync(reportId, userId);
        if (report is null) return Result.Fail(error);
        // The reporter always gets the updates, so following your own report or twice changes nothing.
        if (report.ReporterId == userId || await follows.AnyAsync(f => f.ReportId == reportId && f.UserId == userId)) return Result.Ok();

        follows.Add(new ReportFollow { ReportId = reportId, UserId = userId, CreatedAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> UnfollowAsync(int reportId, int userId)
    {
        var follow = await follows.FirstOrDefaultAsync(f => f.ReportId == reportId && f.UserId == userId);
        if (follow is null) return Result.Ok();
        follows.Remove(follow);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // The report and the person must belong to the same city, unless it is the person's own report (the report load is already filtered for a signed-in person).
    private async Task<(Report? Report, AppUser? User, string Error)> LoadAsync(int reportId, int userId)
    {
        var report = await reports.FindAsync(reportId);
        var user = await users.FindAsync(userId);
        if (report is null || user is null || (user.MunicipalityId != report.MunicipalityId && report.ReporterId != userId)) return (null, null, "Report not found.");
        return (report, user, "");
    }
}
