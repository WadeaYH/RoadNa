using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

public class EscalationServiceTests : ServiceTest
{
    private async Task<int> AssignedOrderAsync(World w)
    {
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id,
            Spot("Deep pothole on Al-Nuzha street", "The hole is growing.", 32.5568m, 35.8469m, w.Category.Id))).Value;
        return (await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Value.Order!.Id;
    }

    [Fact]
    public async Task The_supervisor_escalates_once_and_the_manager_decides_once()
    {
        var w = await SetUpWorldAsync();
        var orderId = await AssignedOrderAsync(w);
        var service = Get<IEscalationService>();

        Assert.False((await service.RaiseAsync(orderId, w.Leader.Id, "The crew is short of people.")).Succeeded);   // not the supervisor
        Assert.False((await service.RaiseAsync(orderId, w.Supervisor.Id, "no")).Succeeded);
        Assert.True((await service.RaiseAsync(orderId, w.Supervisor.Id, "The crew is short of people.")).Succeeded);
        Assert.False((await service.RaiseAsync(orderId, w.Supervisor.Id, "Raising it a second time.")).Succeeded);

        var open = await service.ListOpenAsync(w.Manager.Id);
        Assert.Single(open);

        Assert.False((await service.DecideAsync(open[0].Id, w.Supervisor.Id, Statuses.EscalationDecisionChoice.CallHelp, "Sending two people.")).Succeeded); // not the manager it was sent to
        Assert.False((await service.DecideAsync(open[0].Id, w.Manager.Id, "ignore", "Sending two people.")).Succeeded);
        Assert.True((await service.DecideAsync(open[0].Id, w.Manager.Id, Statuses.EscalationDecisionChoice.CallHelp, "Sending two people from the Parks crew.")).Succeeded);
        Assert.False((await service.DecideAsync(open[0].Id, w.Manager.Id, Statuses.EscalationDecisionChoice.CallHelp, "Deciding again.")).Succeeded);

        Assert.Empty(await service.ListOpenAsync(w.Manager.Id));
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Supervisor.Id && n.Kind == NotificationKinds.EscalationDecided);
    }

    [Fact]
    public async Task A_city_without_a_manager_cannot_escalate()
    {
        var w = await SetUpWorldAsync();
        await using (var db = Fresh())
        {
            (await db.Users.SingleAsync(u => u.Id == w.Manager.Id)).IsActive = false;
            await db.SaveChangesAsync();
        }
        var orderId = await AssignedOrderAsync(w);

        var result = await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, "The crew is short of people.");

        Assert.False(result.Succeeded);
        Assert.Contains("manager", result.Error);
    }

    [Fact]
    public async Task Extend_decision_moves_the_deadline_and_tells_the_resident()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var orderId = await AssignedOrderAsync(w);
        var service = Get<IEscalationService>();
        await service.RaiseAsync(orderId, w.Supervisor.Id, "Rain stopped the asphalt work.");
        var escalation = (await service.ListOpenAsync(w.Manager.Id)).Single();
        var due = Clock.GetUtcNow().UtcDateTime.AddHours(48);

        Assert.False((await service.DecideAsync(escalation.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.Extend, "Two more days.")).Succeeded); // no date given
        Assert.False((await service.DecideAsync(escalation.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.Extend, "Two more days.", due.AddHours(-1))).Succeeded); // earlier than now
        Assert.True((await service.DecideAsync(escalation.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.Extend, "Two more days.", due.AddDays(2))).Succeeded);

        await using var db = Fresh();
        Assert.Equal(due.AddDays(2), (await db.DeadlineExtensions.SingleAsync()).NewDueAt);
        await AssertNoDateAsync(w);
    }

    [Fact]
    public async Task Extend_deadline_must_be_later_than_the_newest_deadline_and_made_by_the_right_person()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var orderId = await AssignedOrderAsync(w);
        var service = Get<IEscalationService>();
        var due = Clock.GetUtcNow().UtcDateTime.AddHours(48);

        Assert.False((await service.ExtendDeadlineAsync(orderId, w.Leader.Id, due.AddDays(1), Statuses.DeadlineExtensionReason.Weather)).Succeeded);     // a leader cannot
        Assert.False((await service.ExtendDeadlineAsync(orderId, w.Supervisor.Id, due.AddDays(1), "boredom")).Succeeded);
        Assert.True((await service.ExtendDeadlineAsync(orderId, w.Supervisor.Id, due.AddDays(1), Statuses.DeadlineExtensionReason.Weather, residentsTold: false)).Succeeded);
        Assert.False((await service.ExtendDeadlineAsync(orderId, w.Supervisor.Id, due.AddHours(12), Statuses.DeadlineExtensionReason.Weather)).Succeeded); // earlier than the extension
        Assert.True((await service.ExtendDeadlineAsync(orderId, w.Manager.Id, due.AddDays(2), Statuses.DeadlineExtensionReason.Materials)).Succeeded);

        await using var db = Fresh();
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.Kind == NotificationKinds.DeadlineMoved)); // only the second one told the resident
        await AssertNoDateAsync(w);
    }

    [Fact]
    public async Task An_open_escalation_shows_on_the_job_until_the_manager_decides()
    {
        var w = await SetUpWorldAsync();
        var orderId = await AssignedOrderAsync(w);
        var service = Get<IEscalationService>();
        async Task<OrderRow> JobAsync() => (await Get<IOverviewRepository>().ListOpenOrdersAsync()).Single(o => o.WorkOrderId == orderId);

        var job = await JobAsync();
        Assert.Equal((w.Supervisor.Id, false), (job.SupervisorId, job.Escalated));
        await service.RaiseAsync(orderId, w.Supervisor.Id, "The crew is short of people.");
        Assert.True((await JobAsync()).Escalated);
        var open = (await service.ListOpenAsync(w.Manager.Id)).Single();
        await service.DecideAsync(open.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.CallHelp, "Sending two people.");
        Assert.False((await JobAsync()).Escalated);
    }

    [Fact]
    public void An_old_message_that_named_a_date_shows_without_it()
    {
        var note = NoteRow.From(new Notification { Kind = NotificationKinds.DeadlineMoved, Body = "The repair of RN-2026-0005 is now expected by 14 Dec 2026." });

        Assert.Equal(("The repair takes longer", "The repair of RN-2026-0005 needs more time."), (note.Title, note.Body));
    }

    // Residents never see a promised date, only that the repair needs more time.
    private async Task AssertNoDateAsync(World w)
    {
        await using var db = Fresh();
        var note = await db.Notifications.SingleAsync(n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.DeadlineMoved);
        var reference = (await db.Reports.SingleAsync(r => r.Id == note.ReportId)).Reference;
        Assert.Equal($"The repair of {reference} needs more time.", note.Body);
    }
}
