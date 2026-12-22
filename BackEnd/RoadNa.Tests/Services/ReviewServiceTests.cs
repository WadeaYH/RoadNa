using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

public class ReviewServiceTests : ServiceTest
{
    private async Task<int> NewReportAsync(World w)
    {
        var result = await Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id));
        return result.Value.Id;
    }

    [Fact]
    public async Task Assign_gives_the_report_to_the_free_team_with_a_due_date_from_the_sla()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var reportId = await NewReportAsync(w);

        var result = await Get<IReviewService>().AssignAsync(reportId, w.Reviewer.Id);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(AssignOutcome.Assigned, result.Value.Outcome);
        await using var db = Fresh();
        var order = await db.WorkOrders.SingleAsync(o => o.ReportId == reportId);
        Assert.Equal(w.Team.Id, order.TeamId);
        Assert.Equal("WO-2098-0001", order.Code);
        Assert.Equal(Statuses.WorkOrderStatus.Assigned, order.Status);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime.AddHours(48), order.DueAt);
        Assert.Equal(Statuses.ReportStage.Assigned, (await db.Reports.SingleAsync(r => r.Id == reportId)).Stage);
        // the resident hears about it, and so does the team leader
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.InProgress);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Leader.Id && n.Kind == NotificationKinds.NewTask);
    }

    [Fact]
    public async Task With_no_free_team_the_report_waits_and_can_be_assigned_later()
    {
        var w = await SetUpWorldAsync();
        var first = await NewReportAsync(w);
        var second = await NewReportAsync(w);
        var review = Get<IReviewService>();
        var order = (await review.AssignAsync(first, w.Reviewer.Id)).Value.Order!;
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order.Id).Status = Statuses.WorkOrderStatus.OnWay); // the crew is out on the first job

        var waiting = await review.AssignAsync(second, w.Reviewer.Id);

        Assert.True(waiting.Succeeded);
        Assert.Equal(AssignOutcome.Waiting, waiting.Value.Outcome);
        Assert.Equal([second], (await review.GetWaitingAsync()).Select(r => r.Id));

        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order.Id).Status = Statuses.WorkOrderStatus.Approved); // the crew finishes
        var later = await review.AssignAsync(second, w.Reviewer.Id);
        Assert.Equal(AssignOutcome.Assigned, later.Value.Outcome);
        Assert.Empty(await review.GetWaitingAsync());
    }

    [Fact]
    public async Task Assign_refuses_a_team_that_is_busy()
    {
        var w = await SetUpWorldAsync();
        var first = await NewReportAsync(w);
        var second = await NewReportAsync(w);
        var review = Get<IReviewService>();
        var order = (await review.AssignAsync(first, w.Reviewer.Id)).Value.Order!;
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order.Id).Status = Statuses.WorkOrderStatus.InProgress);

        var result = await review.AssignAsync(second, w.Reviewer.Id, teamId: w.Team.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("busy", result.Error);
    }

    [Fact]
    public async Task Assign_refuses_a_category_that_no_department_fixes_in_this_city()
    {
        var w = await SetUpWorldAsync();
        var unmapped = await AddCategoryAsync();
        var report = await AddReportAsync(w.City, w.Resident, unmapped);

        var result = await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("department", result.Error);
    }

    [Fact]
    public async Task Assign_can_change_the_priority_and_refuses_an_unknown_one()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w);
        var review = Get<IReviewService>();

        Assert.False((await review.AssignAsync(id, w.Reviewer.Id, priority: "urgent")).Succeeded);
        Assert.True((await review.AssignAsync(id, w.Reviewer.Id, priority: Statuses.ReportPriority.Critical)).Succeeded);

        await using var db = Fresh();
        Assert.Equal(Statuses.ReportPriority.Critical, (await db.Reports.SingleAsync(r => r.Id == id)).Priority);
    }

    [Fact]
    public async Task Reject_needs_a_reason_and_tells_the_resident_why()
    {
        var w = await SetUpWorldAsync();
        var id = await NewReportAsync(w);
        var review = Get<IReviewService>();

        Assert.False((await review.RejectAsync(id, w.Reviewer.Id, "no")).Succeeded);
        Assert.True((await review.RejectAsync(id, w.Reviewer.Id, "This road belongs to the ministry.")).Succeeded);
        Assert.False((await review.RejectAsync(id, w.Reviewer.Id, "Rejected again for no reason")).Succeeded);

        await using var db = Fresh();
        Assert.Equal(Statuses.ReportStage.Rejected, (await db.Reports.SingleAsync(r => r.Id == id)).Stage);
        Assert.Contains("ministry", (await db.Notifications.SingleAsync(n => n.Kind == NotificationKinds.Rejected)).Body);
    }

    [Fact]
    public async Task Merge_marks_the_duplicate_and_points_to_the_other_report()
    {
        var w = await SetUpWorldAsync();
        var keep = await NewReportAsync(w);
        var duplicate = await NewReportAsync(w);
        var review = Get<IReviewService>();

        Assert.False((await review.MergeAsync(keep, keep, w.Reviewer.Id)).Succeeded);
        Assert.True((await review.MergeAsync(duplicate, keep, w.Reviewer.Id)).Succeeded);

        await using var db = Fresh();
        var merged = await db.Reports.SingleAsync(r => r.Id == duplicate);
        Assert.Equal(Statuses.ReportStage.Merged, merged.Stage);
        Assert.Equal(keep, merged.DuplicateOfId);
    }

    [Fact]
    public async Task Merge_refuses_reports_of_different_cities()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var mine = await NewReportAsync(w);
        var theirs = await NewReportAsync(other);

        Assert.False((await Get<IReviewService>().MergeAsync(mine, theirs, w.Reviewer.Id)).Succeeded);
    }

    [Fact]
    public async Task A_critical_report_pulls_a_crew_that_is_only_on_the_way()
    {
        var w = await SetUpWorldAsync();
        var (_, firstOrder) = await AssignedJobAsync(w);
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(firstOrder, w.Leader.Id)).Succeeded);
        var urgentId = await NewReportAsync(w);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == urgentId).Priority = Statuses.ReportPriority.Critical);

        var result = await Get<IReviewService>().AssignAsync(urgentId, w.Reviewer.Id);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(AssignOutcome.Assigned, result.Value.Outcome);
        Assert.Equal(firstOrder, result.Value.PausedOrder!.Id);
        await using var db = Fresh();
        var paused = await db.WorkOrders.SingleAsync(o => o.Id == firstOrder);
        var urgent = await db.WorkOrders.SingleAsync(o => o.ReportId == urgentId);
        Assert.Equal(Statuses.WorkOrderStatus.Assigned, paused.Status);
        Assert.Equal(1, paused.QueuePosition);
        Assert.Equal(0, urgent.QueuePosition);
        Assert.Equal(w.Team.Id, urgent.TeamId);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Leader.Id && n.Kind == NotificationKinds.TaskPaused);
    }

    [Fact]
    public async Task A_critical_report_does_not_stop_a_crew_that_is_already_working()
    {
        var w = await SetUpWorldAsync();
        var (_, firstOrder) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(firstOrder, w.Leader.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(firstOrder, w.Leader.Id)).Succeeded);
        Assert.True((await work.AddPhotoAsync(firstOrder, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Assert.True((await work.StartWorkAsync(firstOrder, w.Leader.Id)).Succeeded);
        var urgentId = await NewReportAsync(w);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == urgentId).Priority = Statuses.ReportPriority.Critical);

        var result = await Get<IReviewService>().AssignAsync(urgentId, w.Reviewer.Id);

        Assert.Equal(AssignOutcome.Waiting, result.Value.Outcome);
        Assert.Null(result.Value.PausedOrder);
    }
}
