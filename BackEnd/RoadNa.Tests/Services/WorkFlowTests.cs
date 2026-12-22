using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The whole main flow, from the resident's report to the closed report, with the real services.</summary>
public class WorkFlowTests : ServiceTest
{
    // a resident reports and a reviewer assigns: returns the new report id and its work order id
    private async Task<(int ReportId, int OrderId)> AssignedJobAsync(World w)
    {
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id))).Value;
        var order = (await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Value.Order!;
        return (report.Id, order.Id);
    }

    private async Task GoOnSiteAsync(World w, int orderId)
    {
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(orderId, w.Leader.Id)).Succeeded);
        var early = await work.StartWorkAsync(orderId, w.Leader.Id);
        Assert.False(early.Succeeded);                                      // no work before the before photo, on the server too
        Assert.Equal("Take the before photo first.", early.Error);
        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
    }

    private async Task PhotosAsync(World w, int orderId, bool before = true, bool after = true)
    {
        var work = Get<IWorkOrderService>();
        if (before) Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(30));
        if (after) Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.After, $"/uploads/after-{Clock.GetUtcNow():HHmm}.jpg")).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(5));
    }

    private async Task<(Report Report, WorkOrder Order)> ReloadAsync(int reportId, int orderId)
    {
        await using var db = Fresh();
        return (await db.Reports.AsNoTracking().SingleAsync(r => r.Id == reportId), await db.WorkOrders.AsNoTracking().SingleAsync(o => o.Id == orderId));
    }

    [Fact]
    public async Task The_happy_path_from_report_to_closed()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();

        Assert.Equal([orderId], (await work.ListMyTasksAsync(w.Member.Id)).Select(o => o.Id)); // step 5: the crew sees the task

        await GoOnSiteAsync(w, orderId);                                                       // steps 6 to 8
        Assert.True((await work.AddNoteAsync(orderId, w.Member.Id, "Cleaned and filled the hole.")).Succeeded);
        await PhotosAsync(w, orderId);                                                         // step 9
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);                 // step 10
        Assert.Equal([orderId], (await Get<IWorkCheckService>().ListToCheckAsync(w.Supervisor.Id)).Select(o => o.Id));

        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded); // steps 11 and 12

        var (report, order) = await ReloadAsync(reportId, orderId);
        Assert.Equal(Statuses.ReportStage.Closed, report.Stage);
        Assert.Equal(Statuses.WorkOrderStatus.Approved, order.Status);
        await using var db = Fresh();
        Assert.Equal(
            [Statuses.ReportEventEventType.Received, Statuses.ReportEventEventType.Assigned, Statuses.ReportEventEventType.InProgress,
             Statuses.ReportEventEventType.Checking, Statuses.ReportEventEventType.Closed],
            await db.ReportEvents.Where(e => e.ReportId == reportId).OrderBy(e => e.Id).Select(e => e.EventType).ToListAsync());
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.Fixed);
        Assert.Empty(await Get<IWorkOrderService>().ListMyTasksAsync(w.Member.Id)); // the task is gone from the crew's list
    }

    [Fact]
    public async Task The_steps_must_come_in_order()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();

        Assert.False((await work.ArrivedAsync(orderId, w.Leader.Id)).Succeeded);   // not on the way yet
        Assert.False((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded); // not arrived yet
        Assert.False((await work.AddNoteAsync(orderId, w.Member.Id, "Too early")).Succeeded);
        Assert.False((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
    }

    [Fact]
    public async Task Only_the_crew_of_the_job_can_work_on_it()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var outsider = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);

        Assert.False((await Get<IWorkOrderService>().OnMyWayAsync(orderId, outsider.Id)).Succeeded);
        Assert.False((await Get<IWorkOrderService>().OnMyWayAsync(orderId, w.Resident.Id)).Succeeded);
    }

    [Fact]
    public async Task Only_the_leader_moves_the_job_and_a_member_still_adds_photos_and_notes()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();

        var refused = await work.OnMyWayAsync(orderId, w.Member.Id);
        Assert.False(refused.Succeeded);
        Assert.Contains("team leader", refused.Error);
        Assert.True((await work.OnMyWayAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.False((await work.ArrivedAsync(orderId, w.Member.Id)).Succeeded);
        Assert.True((await work.ArrivedAsync(orderId, w.Leader.Id)).Succeeded);

        Assert.True((await work.AddPhotoAsync(orderId, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg")).Succeeded);
        Assert.True((await work.AddNoteAsync(orderId, w.Member.Id, "Cones placed.")).Succeeded);
        Assert.False((await work.StartWorkAsync(orderId, w.Member.Id)).Succeeded);
        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
    }

    [Fact]
    public async Task Only_the_leader_submits_and_only_with_both_photos()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        await GoOnSiteAsync(w, orderId);

        Assert.False((await work.SubmitAsync(orderId, w.Member.Id)).Succeeded);       // a member is not the leader
        var noAfter = await work.SubmitAsync(orderId, w.Leader.Id);
        Assert.False(noAfter.Succeeded);
        Assert.Contains("after", noAfter.Error);

        Assert.False((await work.AddPhotoAsync(orderId, w.Member.Id, "during", "/x.jpg")).Succeeded);
        await PhotosAsync(w, orderId, before: false);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
    }

    [Fact]
    public async Task A_crew_can_only_be_on_one_job_at_a_time()
    {
        var w = await SetUpWorldAsync();
        var (_, first) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(first, w.Leader.Id)).Succeeded);

        // a second job is queued for the same crew (the reviewer picks the team by hand)
        var second = (await Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Another pothole nearby", "Second hole.", 32.5600m, 35.8500m, w.Category.Id))).Value;
        await using (var db = Fresh())
        {
            db.WorkOrders.Add(new WorkOrder { Code = "WO-2098-9999", ReportId = second.Id, TeamId = w.Team.Id, AssignedById = w.Reviewer.Id, Status = Statuses.WorkOrderStatus.Assigned, QueuePosition = 2, DueAt = Clock.GetUtcNow().UtcDateTime.AddDays(1) });
            await db.SaveChangesAsync();
        }
        var queued = await Fresh().WorkOrders.SingleAsync(o => o.Code == "WO-2098-9999");

        var blocked = await work.OnMyWayAsync(queued.Id, w.Leader.Id);

        Assert.False(blocked.Succeeded);
        Assert.Contains("Finish the job", blocked.Error);
    }

    [Fact]
    public async Task Sent_back_work_is_redone_on_the_same_job_and_needs_a_new_after_photo()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        await GoOnSiteAsync(w, orderId);
        await PhotosAsync(w, orderId);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);

        Assert.False((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "bad")).Succeeded); // reason too short
        Assert.False((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Member.Id, "The edges are still broken.")).Succeeded); // not the supervisor
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(orderId, w.Supervisor.Id, "The edges are still broken.", "AI: edge cracks visible in the after photo.")).Succeeded);

        var (report, order) = await ReloadAsync(reportId, orderId);
        Assert.Equal(Statuses.WorkOrderStatus.SentBack, order.Status);
        Assert.Equal(Statuses.ReportStage.InProgress, report.Stage);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Leader.Id && n.Kind == NotificationKinds.WorkSentBack);

        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
        var oldPhoto = await work.SubmitAsync(orderId, w.Leader.Id);
        Assert.False(oldPhoto.Succeeded);                                   // the supervisor already saw that "after" photo
        await PhotosAsync(w, orderId, before: false);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.Equal(0, await Fresh().Escalations.CountAsync()); // one send-back is not enough to escalate
    }

    [Fact]
    public async Task A_second_send_back_escalates_to_the_manager()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        var check = Get<IWorkCheckService>();
        await GoOnSiteAsync(w, orderId);
        await PhotosAsync(w, orderId);

        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await check.SendBackAsync(orderId, w.Supervisor.Id, "First problem: edges.")).Succeeded);
        Assert.Equal(0, await Fresh().Escalations.CountAsync());

        Assert.True((await work.StartWorkAsync(orderId, w.Leader.Id)).Succeeded);
        await PhotosAsync(w, orderId, before: false);
        Assert.True((await work.SubmitAsync(orderId, w.Leader.Id)).Succeeded);
        Assert.True((await check.SendBackAsync(orderId, w.Supervisor.Id, "Second problem: the hole is too shallow.")).Succeeded);

        await using var db = Fresh();
        var escalation = await db.Escalations.SingleAsync();
        Assert.Equal(w.Manager.Id, escalation.SentToId);
        Assert.Equal(w.Supervisor.Id, escalation.RaisedById);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Manager.Id && n.Kind == NotificationKinds.Escalated);
        Assert.Equal(Statuses.WorkOrderStatus.SentBack, (await db.WorkOrders.SingleAsync(o => o.Id == orderId)).Status); // the send-back itself was kept
    }

    [Fact]
    public async Task A_returned_job_sends_the_report_back_to_the_waiting_list_and_the_next_job_is_its_rework()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();

        Assert.False((await work.ReturnJobAsync(orderId, w.Member.Id, "We have no asphalt left.")).Succeeded); // leader only
        Assert.False((await work.ReturnJobAsync(orderId, w.Leader.Id, "no")).Succeeded);
        Assert.True((await work.ReturnJobAsync(orderId, w.Leader.Id, "We have no asphalt left.")).Succeeded);

        var (report, order) = await ReloadAsync(reportId, orderId);
        Assert.Equal(Statuses.WorkOrderStatus.Returned, order.Status);
        Assert.Equal(Statuses.ReportStage.Waiting, report.Stage);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Reviewer.Id && n.Kind == NotificationKinds.JobReturned);

        var again = await Get<IReviewService>().AssignAsync(reportId, w.Reviewer.Id);
        Assert.Equal(AssignOutcome.Assigned, again.Value.Outcome);
        Assert.Equal(orderId, again.Value.Order!.ReworkOfId);
    }

    [Fact]
    public async Task A_resident_can_reopen_a_fixed_report_and_the_supervisor_checks_it_again()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await GoOnSiteAsync(w, orderId);
        await PhotosAsync(w, orderId);
        await Get<IWorkOrderService>().SubmitAsync(orderId, w.Leader.Id);
        await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id);
        var reports = Get<IReportService>();

        Assert.False((await reports.ReopenAsync(reportId, w.Resident.Id, "no")).Succeeded);
        Assert.False((await reports.ReopenAsync(reportId, w.Reviewer.Id, "The hole is back again.")).Succeeded); // not the reporter
        Assert.True((await reports.ReopenAsync(reportId, w.Resident.Id, "The hole is back again.")).Succeeded);

        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == reportId);
        var reopened = await db.WorkOrders.SingleAsync(o => o.ReworkOfId == orderId);
        Assert.Equal(Statuses.ReportStage.Checking, report.Stage);
        Assert.Equal(Statuses.WorkOrderStatus.Checking, reopened.Status);
        Assert.Equal(w.Team.Id, reopened.TeamId);
        Assert.Equal(reopened.Id, (await db.ReopenRequests.SingleAsync()).WorkOrderId);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == w.Supervisor.Id && n.Kind == NotificationKinds.Reopened);
        Assert.Equal([reopened.Id], (await Get<IWorkCheckService>().ListToCheckAsync(w.Supervisor.Id)).Select(o => o.Id));

        Assert.True((await Get<IWorkCheckService>().ApproveAsync(reopened.Id, w.Supervisor.Id)).Succeeded);
        Assert.Equal(Statuses.ReportStage.Closed, (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Stage);
    }

    [Fact]
    public async Task Followers_get_the_same_updates_as_the_reporter()
    {
        var w = await SetUpWorldAsync();
        var neighbour = await AddUserAsync(w.City);
        var (reportId, orderId) = await AssignedJobAsync(w);
        await using (var db = Fresh())
        {
            db.ReportFollows.Add(new ReportFollow { ReportId = reportId, UserId = neighbour.Id });
            await db.SaveChangesAsync();
        }
        await GoOnSiteAsync(w, orderId);
        await PhotosAsync(w, orderId);
        await Get<IWorkOrderService>().SubmitAsync(orderId, w.Leader.Id);

        await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id);

        await using var check = Fresh();
        Assert.Equal(1, await check.Notifications.CountAsync(n => n.UserId == neighbour.Id && n.Kind == NotificationKinds.Fixed));
        Assert.Equal(1, await check.Notifications.CountAsync(n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.Fixed));
    }
}
