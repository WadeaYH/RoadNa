using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

public class ReportActivityServiceTests : ServiceTest
{
    [Fact]
    public async Task A_neighbour_upvotes_once_but_not_their_own_report()
    {
        var w = await SetUpWorldAsync();
        var neighbour = await AddUserAsync(w.City);
        var report = await AddReportAsync(w.City, w.Resident, w.Category);
        var service = Get<IReportActivityService>();

        Assert.False((await service.UpvoteAsync(report.Id, w.Resident.Id)).Succeeded);
        Assert.True((await service.UpvoteAsync(report.Id, neighbour.Id)).Succeeded);
        Assert.False((await service.UpvoteAsync(report.Id, neighbour.Id)).Succeeded);
        Assert.Equal(1, await service.CountUpvotesAsync(report.Id));

        Assert.True((await service.RemoveUpvoteAsync(report.Id, neighbour.Id)).Succeeded);
        Assert.Equal(0, await service.CountUpvotesAsync(report.Id));
        Assert.False((await service.RemoveUpvoteAsync(report.Id, neighbour.Id)).Succeeded);
    }

    [Fact]
    public async Task People_of_another_city_and_closed_reports_cannot_be_upvoted()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var neighbour = await AddUserAsync(w.City);
        var open = await AddReportAsync(w.City, w.Resident, w.Category);
        var closed = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed);
        var service = Get<IReportActivityService>();

        Assert.False((await service.UpvoteAsync(open.Id, other.Resident.Id)).Succeeded);
        Assert.False((await service.UpvoteAsync(closed.Id, neighbour.Id)).Succeeded);
    }

    [Fact]
    public async Task A_comment_is_saved_in_order_and_tells_the_reporter()
    {
        var w = await SetUpWorldAsync();
        var neighbour = await AddUserAsync(w.City);
        var report = await AddReportAsync(w.City, w.Resident, w.Category);
        var service = Get<IReportActivityService>();

        Assert.False((await service.AddCommentAsync(report.Id, neighbour.Id, "   ")).Succeeded);
        Assert.True((await service.AddCommentAsync(report.Id, neighbour.Id, "It is also blocking the bus stop.")).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await service.AddCommentAsync(report.Id, w.Resident.Id, "Thank you for adding that.")).Succeeded);

        Assert.Equal(["It is also blocking the bus stop.", "Thank you for adding that."], (await service.ListCommentsAsync(report.Id)).Select(c => c.Body));
        var messages = await Fresh().Notifications.Where(n => n.Kind == NotificationKinds.Comment).ToListAsync();
        Assert.Single(messages); // only the neighbour's comment tells the reporter, not the reporter's own
        Assert.Equal(w.Resident.Id, messages[0].UserId);
    }

    [Fact]
    public async Task A_follower_gets_the_updates_and_can_stop()
    {
        var w = await SetUpWorldAsync();
        var neighbour = await AddUserAsync(w.City);
        var report = await AddReportAsync(w.City, w.Resident, w.Category);
        var service = Get<IReportActivityService>();

        Assert.True((await service.FollowAsync(report.Id, neighbour.Id)).Succeeded);
        Assert.True((await service.FollowAsync(report.Id, neighbour.Id)).Succeeded);   // twice changes nothing
        Assert.True((await service.FollowAsync(report.Id, w.Resident.Id)).Succeeded);  // the reporter already gets updates
        Assert.Equal(1, await Fresh().ReportFollows.CountAsync(f => f.ReportId == report.Id));

        await Get<IReviewService>().RejectAsync(report.Id, w.Reviewer.Id, "This road belongs to the ministry.");
        Assert.Equal(1, await Fresh().Notifications.CountAsync(n => n.UserId == neighbour.Id && n.Kind == NotificationKinds.Rejected));

        Assert.True((await service.UnfollowAsync(report.Id, neighbour.Id)).Succeeded);
        Assert.Equal(0, await Fresh().ReportFollows.CountAsync(f => f.ReportId == report.Id));
    }
}
