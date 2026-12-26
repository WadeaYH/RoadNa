using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The job page: who writes and reads its messages, one more hour, and taking a job back before the crew sets out.</summary>
public class JobMessageTests : ServiceTest
{
    private IJobMessageService Talk => Get<IJobMessageService>();
    private Task<List<Notification>> BellAsync(int userId) =>
        Fresh().Notifications.Where(n => n.UserId == userId && n.Kind == NotificationKinds.JobMessage).ToListAsync();

    [Fact]
    public async Task The_crew_their_supervisor_and_the_reviewer_write_and_read()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        foreach (var person in new[] { w.Leader, w.Member, w.Supervisor, w.Reviewer })
            Assert.True((await Talk.SendAsync(id, person.Id, $"From {person.Id}")).Succeeded);

        foreach (var person in new[] { w.Leader, w.Member, w.Supervisor, w.Reviewer })
        {
            // Through the city filter too, as on the site
            var talk = await SignedIn(person).GetRequiredService<IJobMessageService>().GetAsync(id, person.Id);
            Assert.Equal(4, talk!.Lines.Count);
            Assert.Equal($"From {person.Id}", Assert.Single(talk.Lines, l => l.Mine).Body);
            Assert.Equal(3, talk.NewCount);
            Assert.True(talk.CanWrite);
        }
    }

    [Fact]
    public async Task Nobody_else_reads_writes_or_marks_them()
    {
        var w = await SetUpWorldAsync("SA");
        var other = await SetUpWorldAsync("SB");
        var (_, id) = await AssignedJobAsync(w);
        var secondSupervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        var otherLeader = await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader);
        await AddTeamAsync(w.Department, otherLeader, secondSupervisor);
        var admin = await AddUserAsync(w.City, Statuses.AppUserRole.Admin);
        await Talk.SendAsync(id, w.Leader.Id, "The street is closed");
        var message = await Fresh().JobMessages.SingleAsync(m => m.WorkOrderId == id);

        foreach (var person in new[] { w.Resident, w.Manager, admin, secondSupervisor, otherLeader, other.Reviewer, other.Supervisor, other.Leader })
        {
            Assert.Null(await Talk.GetAsync(id, person.Id));
            Assert.False((await Talk.SendAsync(id, person.Id, "Hello there")).Succeeded);
            Assert.False((await Talk.MarkReadAsync(id, person.Id, message.Id)).Succeeded);
        }
        Assert.Equal(1, await Fresh().JobMessages.CountAsync(m => m.WorkOrderId == id));
        Assert.Empty(await BellAsync(w.Resident.Id));
        Assert.Empty(await BellAsync(w.Manager.Id));
    }

    [Fact]
    public async Task The_table_itself_hides_another_citys_messages_and_those_of_a_visitors_own_report()
    {
        var here = await SetUpWorldAsync("SA");
        var there = await SetUpWorldAsync("SB");
        var (_, id) = await AssignedJobAsync(there);
        await Talk.SendAsync(id, there.Leader.Id, "We need cones");
        var visitor = await AddUserAsync(here.City);
        await ChangeAsync(db => db.Reports.Single(r => db.WorkOrders.Any(o => o.Id == id && o.ReportId == r.Id)).ReporterId = visitor.Id);

        Assert.Equal(1, await As(new FakeCurrentUser(there.City.Id, there.Reviewer.Role, there.Reviewer.Id)).JobMessages.CountAsync(m => m.WorkOrderId == id));
        Assert.Equal(0, await As(new FakeCurrentUser(here.City.Id, here.Reviewer.Role, here.Reviewer.Id)).JobMessages.CountAsync(m => m.WorkOrderId == id));
        Assert.Equal(0, await As(new FakeCurrentUser(here.City.Id, visitor.Role, visitor.Id)).JobMessages.CountAsync(m => m.WorkOrderId == id));
    }

    [Fact]
    public async Task A_message_needs_words_or_a_photo_and_a_closed_job_is_only_read()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        Assert.False((await Talk.SendAsync(id, w.Leader.Id, "   ")).Succeeded);
        Assert.False((await Talk.SendAsync(id, w.Leader.Id, new string('a', 501))).Succeeded);
        Assert.True((await Talk.SendAsync(id, w.Leader.Id, null, "/uploads/a.jpg")).Succeeded);

        await SubmitJobAsync(w, id);
        Assert.True((await Talk.SendAsync(id, w.Supervisor.Id, "Looks good")).Succeeded);   // the check is still part of the job
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(id, w.Supervisor.Id)).Succeeded);
        Assert.False((await Talk.SendAsync(id, w.Leader.Id, "One more thing")).Succeeded);
        var talk = await Talk.GetAsync(id, w.Leader.Id);
        Assert.False(talk!.CanWrite);
        Assert.Equal(2, talk.Lines.Count);
        Assert.Equal("/uploads/a.jpg", talk.Lines[0].PhotoUrl);
    }

    [Fact]
    public async Task Not_read_yet_until_someone_else_opens_them()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Supervisor.Id, "Send me a photo");
        var first = (await Talk.GetAsync(id, w.Supervisor.Id))!.LastId;
        await Talk.SendAsync(id, w.Supervisor.Id, "How long still?");
        var second = (await Talk.GetAsync(id, w.Supervisor.Id))!.LastId;

        // My own reading does not count as "read"
        await Talk.MarkReadAsync(id, w.Supervisor.Id, second);
        Assert.All((await Talk.GetAsync(id, w.Supervisor.Id))!.Lines, l => Assert.Empty(l.ReadBy));

        Assert.True((await Talk.MarkReadAsync(id, w.Leader.Id, first)).Succeeded);
        var lines = (await Talk.GetAsync(id, w.Supervisor.Id))!.Lines;
        Assert.Single(lines[0].ReadBy);
        Assert.Empty(lines[1].ReadBy);
        Assert.Equal(1, (await Talk.GetAsync(id, w.Leader.Id))!.NewCount);

        await Talk.MarkReadAsync(id, w.Leader.Id, second);
        await Talk.MarkReadAsync(id, w.Leader.Id, first);   // an older page does not take it back
        Assert.Equal(0, (await Talk.GetAsync(id, w.Leader.Id))!.NewCount);
        Assert.False((await Talk.MarkReadAsync(id, w.Leader.Id, int.MaxValue)).Succeeded);
    }

    [Fact]
    public async Task One_notification_for_each_job_until_it_is_read()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Leader.Id, "We need cones");
        await Talk.SendAsync(id, w.Leader.Id, "And a second team");

        foreach (var person in new[] { w.Member, w.Supervisor, w.Reviewer })
            Assert.EndsWith("And a second team", Assert.Single(await BellAsync(person.Id)).Body);
        Assert.Empty(await BellAsync(w.Leader.Id));

        var ids = await Fresh().JobMessages.Where(m => m.WorkOrderId == id).OrderBy(m => m.Id).Select(m => m.Id).ToListAsync();
        await Talk.MarkReadAsync(id, w.Supervisor.Id, ids[0]);   // a newer one still waits
        Assert.False((await BellAsync(w.Supervisor.Id)).Single().IsRead);
        await Talk.MarkReadAsync(id, w.Supervisor.Id, ids[1]);
        Assert.True((await BellAsync(w.Supervisor.Id)).Single().IsRead);

        await Talk.SendAsync(id, w.Leader.Id, "Thank you");
        Assert.Equal(2, (await BellAsync(w.Supervisor.Id)).Count);
        Assert.Single(await BellAsync(w.Reviewer.Id));
    }

    [Fact]
    public async Task A_message_opens_the_job_on_the_page_of_each_role()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        await Talk.SendAsync(id, w.Member.Id, "We are on it");
        foreach (var (person, page) in new[] { (w.Supervisor, $"/admin/job/{id}#messages"), (w.Reviewer, $"/admin/job/{id}#messages"), (w.Leader, $"/team/task/{id}#messages") })
        {
            var note = Assert.Single(await BellAsync(person.Id));
            Assert.Equal(page, await SignedIn(person).GetRequiredService<INotificationOpenService>().OpenAsync(note.Id));
        }
    }

    [Fact]
    public async Task One_more_hour_counts_from_the_deadline_or_from_now_and_residents_hear_nothing()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (reportId, id) = await AssignedJobAsync(w);
        var due = (await Fresh().WorkOrders.SingleAsync(o => o.Id == id)).DueAt;
        var before = await Fresh().Notifications.CountAsync(n => n.UserId == w.Resident.Id);
        var service = Get<IEscalationService>();

        Assert.True((await service.GiveHourAsync(id, w.Supervisor.Id)).Succeeded);
        var page = await Get<ITaskBoardService>().GetTaskAsync(id, w.Leader.Id, allCrews: false);
        Assert.Equal(due.AddHours(1), page!.DueAt);   // the crew sees the new deadline
        Assert.Equal(due.AddHours(1), Assert.Single((await Get<ITaskBoardService>().GetTasksAsync(w.Leader.Id, false)).Todo).DueAt);

        Clock.Advance(TimeSpan.FromHours(60));
        var now = Clock.GetUtcNow().UtcDateTime;
        Assert.Equal(1, (await Get<ITaskBoardService>().GetStaffTasksAsync(null, 1, 1)).Late);
        Assert.True((await service.GiveHourAsync(id, w.Manager.Id)).Succeeded);
        Assert.Equal(now.AddHours(1), (await Get<ITaskBoardService>().GetTaskAsync(id, w.Leader.Id, false))!.DueAt);
        Assert.Equal(0, (await Get<ITaskBoardService>().GetStaffTasksAsync(null, 1, 1)).Late);

        foreach (var person in new[] { w.Reviewer, w.Leader, w.Resident }) Assert.False((await service.GiveHourAsync(id, person.Id)).Succeeded);
        Assert.Equal(before, await Fresh().Notifications.CountAsync(n => n.UserId == w.Resident.Id));
        Assert.All(await Fresh().DeadlineExtensions.Where(e => e.WorkOrderId == id).ToListAsync(), e => Assert.False(e.ResidentsTold));
        Assert.NotEqual(0, reportId);
    }

    [Fact]
    public async Task The_supervisor_takes_a_job_back_and_the_reviewer_picks_another_crew()
    {
        var w = await SetUpWorldAsync();
        var (reportId, id) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.False((await work.TakeBackAsync(id, w.Supervisor.Id, "no")).Succeeded);
        foreach (var person in new[] { w.Reviewer, w.Manager, w.Leader, await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor) })
            Assert.False((await work.TakeBackAsync(id, person.Id, "The truck is broken")).Succeeded);

        Assert.True((await work.TakeBackAsync(id, w.Supervisor.Id, "The truck is broken")).Succeeded);
        Assert.Equal(Statuses.WorkOrderStatus.Returned, (await Fresh().WorkOrders.SingleAsync(o => o.Id == id)).Status);
        Assert.Equal(Statuses.ReportStage.Waiting, (await Fresh().Reports.SingleAsync(r => r.Id == reportId)).Stage);
        var told = await Fresh().Notifications.Where(n => n.Kind == NotificationKinds.JobTakenBack).Select(n => n.UserId).ToListAsync();
        Assert.Equivalent(new[] { w.Reviewer.Id, w.Leader.Id }, told, strict: true);
        Assert.False((await work.TakeBackAsync(id, w.Supervisor.Id, "The truck is broken")).Succeeded);
        Assert.False((await Talk.SendAsync(id, w.Leader.Id, "Why?")).Succeeded);

        var next = await Get<IReviewService>().AssignAsync(reportId, w.Reviewer.Id);
        Assert.True(next.Succeeded);
        Assert.Equal(id, next.Value.Order!.ReworkOfId);
        Assert.Empty((await Talk.GetAsync(next.Value.Order!.Id, w.Leader.Id))!.Lines);   // the new job starts its own messages
    }

    [Fact]
    public async Task A_crew_that_has_set_out_keeps_its_job()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(id, w.Leader.Id)).Succeeded);
        Assert.False((await Get<IWorkOrderService>().TakeBackAsync(id, w.Supervisor.Id, "The truck is broken")).Succeeded);
        Assert.False((await Get<IJobPageService>().GetAsync(id, w.Supervisor.Id, w.Supervisor.Role))!.CanTakeBack);
    }

    [Fact]
    public async Task The_page_gives_each_role_its_own_buttons_and_the_manager_no_messages()
    {
        var w = await SetUpWorldAsync();
        var (_, id) = await AssignedJobAsync(w);
        async Task<JobSheet> Page(AppUser p) => (await SignedIn(p).GetRequiredService<IJobPageService>().GetAsync(id, p.Id, p.Role))!;

        var supervisor = await Page(w.Supervisor);
        Assert.True(supervisor is { CanGiveHour: true, CanTakeBack: true, Talk: not null });
        Assert.Equal(2, supervisor.Crew!.People.Count);
        Assert.True(await Page(w.Reviewer) is { CanGiveHour: false, CanTakeBack: false, Talk: not null });
        Assert.True(await Page(w.Manager) is { CanGiveHour: true, CanTakeBack: false, Talk: null });

        var other = await SetUpWorldAsync("SB");
        Assert.Null(await SignedIn(other.Supervisor).GetRequiredService<IJobPageService>().GetAsync(id, other.Supervisor.Id, other.Supervisor.Role));
    }
}
