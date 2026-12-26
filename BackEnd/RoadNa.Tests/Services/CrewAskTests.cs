using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Reports without a crew on Deadlines, and "Ask for a crew": who may, how often, who is told and when the question is over.</summary>
public class CrewAskTests : ServiceTest
{
    /// <summary>The only crew is on its way to a job, so the next report waits.</summary>
    private async Task<int> WaitingAsync(World w, string title = "Broken curb by the clinic", decimal lat = 32.60m)
    {
        if (!await Fresh().WorkOrders.AnyAsync(o => o.TeamId == w.Team.Id))
            Assert.True((await Get<IWorkOrderService>().OnMyWayAsync((await AssignedJobAsync(w)).OrderId, w.Leader.Id)).Succeeded);
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "It is loose.", lat, 35.90m, w.Category.Id))).Value;
        Assert.Equal(AssignOutcome.Waiting, (await Get<IReviewService>().AssignAsync(report.Id, w.Reviewer.Id)).Value.Outcome);
        return report.Id;
    }

    private Task<List<Notification>> AsksAsync(int reportId) =>
        Fresh().Notifications.Where(n => n.ReportId == reportId && n.Kind == NotificationKinds.CrewAsked).ToListAsync();

    private async Task<WaitingLine> LineAsync(IServiceProvider services, int reportId)
    {
        var page = await services.GetRequiredService<IOverviewService>().PageWaitingAsync(null, 1);
        return WaitingLine.From(page.Items.Single(r => r.ReportId == reportId), Clock.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task Every_active_reviewer_is_told_the_resident_is_not_and_everybody_sees_who_asked()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        var off = await AddUserAsync(w.City, Statuses.AppUserRole.Reviewer);
        await ChangeAsync(db => db.AppUsers.Single(u => u.Id == off.Id).IsActive = false);
        var report = await WaitingAsync(w);
        var toResident = await Fresh().Notifications.CountAsync(n => n.UserId == w.Resident.Id);

        Assert.True((await LineAsync(SignedIn(w.Supervisor), report)).CanAsk);
        Assert.True((await SignedIn(w.Manager).GetRequiredService<ICrewAskService>().AskAsync(report, w.Manager.Id)).Succeeded);

        Assert.Equal(new[] { w.Reviewer.Id, second.Id }.Order(), (await AsksAsync(report)).Select(n => n.UserId).Order());
        Assert.Equal(toResident, await Fresh().Notifications.CountAsync(n => n.UserId == w.Resident.Id));
        var line = await LineAsync(SignedIn(w.Supervisor), report);   // another person, another request
        Assert.Equal((w.Manager.FullName, false), (line.AskedBy, line.CanAsk));
        Assert.StartsWith("today, ", line.AskedAt);
    }

    [Fact]
    public async Task The_same_report_can_be_asked_for_again_only_after_four_hours()
    {
        var w = await SetUpWorldAsync();
        var report = await WaitingAsync(w);
        var asks = Get<ICrewAskService>();
        Assert.True((await asks.AskAsync(report, w.Manager.Id)).Succeeded);

        Clock.Advance(TimeSpan.FromMinutes(239));
        var early = await asks.AskAsync(report, w.Supervisor.Id);
        Assert.False(early.Succeeded);
        Assert.StartsWith($"{w.Manager.FullName} already asked", early.Error);
        Assert.Single(await AsksAsync(report));

        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await LineAsync(SignedIn(w.Manager), report)).CanAsk);
        Assert.True((await asks.AskAsync(report, w.Supervisor.Id)).Succeeded);
        Assert.Equal(w.Supervisor.FullName, (await LineAsync(SignedIn(w.Manager), report)).AskedBy);   // the newest one
    }

    [Fact]
    public async Task Only_a_manager_or_supervisor_of_the_city_and_the_super_admin_working_in_it_may_ask()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var report = await WaitingAsync(w);

        foreach (var person in new[] { w.Reviewer, w.Leader, w.Member, w.Resident })
            Assert.False((await SignedIn(person).GetRequiredService<ICrewAskService>().AskAsync(report, person.Id)).Succeeded);
        foreach (var person in new[] { other.Manager, other.Supervisor })
        {
            Assert.False((await SignedIn(person).GetRequiredService<ICrewAskService>().AskAsync(report, person.Id)).Succeeded);
            Assert.False((await Get<ICrewAskService>().AskAsync(report, person.Id)).Succeeded);   // also when the city filter does not hide the report
        }
        Assert.False((await SignedInTo(admin, other.City.Id).GetRequiredService<ICrewAskService>().AskAsync(report, admin.Id)).Succeeded);
        Assert.Empty(await AsksAsync(report));

        Assert.True((await SignedInTo(admin, w.City.Id).GetRequiredService<ICrewAskService>().AskAsync(report, admin.Id)).Succeeded);
        Assert.Equal(admin.FullName, (await LineAsync(SignedIn(w.Manager), report)).AskedBy);
    }

    [Fact]
    public async Task A_city_without_an_active_reviewer_gets_an_answer_and_no_message()
    {
        var w = await SetUpWorldAsync();
        var report = await WaitingAsync(w);
        Assert.True(await SignedIn(w.Manager).GetRequiredService<ICrewAskService>().HasReviewerAsync());
        await ChangeAsync(db => db.AppUsers.Single(u => u.Id == w.Reviewer.Id).IsActive = false);

        var asks = SignedIn(w.Manager).GetRequiredService<ICrewAskService>();
        Assert.False(await asks.HasReviewerAsync());
        Assert.Equal(CrewAskService.NoReviewer, (await asks.AskAsync(report, w.Manager.Id)).Error);
        Assert.Empty(await AsksAsync(report));
    }

    [Fact]
    public async Task A_report_that_does_not_wait_cannot_be_asked_for()
    {
        var w = await SetUpWorldAsync();
        var (given, _) = await AssignedJobAsync(w);
        var unread = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Loose tile", "Near the shop.", 32.61m, 35.91m, w.Category.Id))).Value;

        Assert.False((await Get<ICrewAskService>().AskAsync(given, w.Manager.Id)).Succeeded);
        Assert.False((await Get<ICrewAskService>().AskAsync(unread.Id, w.Manager.Id)).Succeeded);   // not accepted yet
        Assert.False((await Get<ICrewAskService>().AskAsync(-1, w.Manager.Id)).Succeeded);
    }

    [Theory]
    [InlineData(Statuses.ReportStage.Assigned)]
    [InlineData(Statuses.ReportStage.Rejected)]
    [InlineData(Statuses.ReportStage.Merged)]
    [InlineData(Statuses.ReportStage.Withdrawn)]
    public async Task The_question_needs_the_reviewer_until_the_report_is_decided(string stage)
    {
        var w = await SetUpWorldAsync();
        var report = await WaitingAsync(w);
        await Get<ICrewAskService>().AskAsync(report, w.Manager.Id);
        var ask = Assert.Single(await AsksAsync(report));
        async Task<bool> NeedsThemAsync() => (await SignedIn(w.Reviewer).GetRequiredService<INotificationService>().StaffPageAsync(w.Reviewer.Id, 1)).Asking.Contains(ask.Id);

        Assert.True(await NeedsThemAsync());
        var reference = (await Fresh().Reports.SingleAsync(r => r.Id == report)).Reference;
        Assert.Equal($"/admin/review-assign?q={reference}", await SignedIn(w.Reviewer).GetRequiredService<INotificationOpenService>().OpenAsync(ask.Id));
        Assert.True(await NeedsThemAsync());   // opening it does not settle it

        await ChangeAsync(db => db.Reports.Single(r => r.Id == report).Stage = stage);
        Assert.False(await NeedsThemAsync());
    }

    [Fact]
    public async Task The_list_has_the_longest_waiting_first_and_counts_the_ones_that_wait_too_long()
    {
        var w = await SetUpWorldAsync(respondHours: 4);
        var other = await SetUpWorldAsync("TB");
        await WaitingAsync(other);
        var old = await WaitingAsync(w, "Broken curb by the clinic");
        Clock.Advance(TimeSpan.FromHours(5));
        var young = await WaitingAsync(w, "Dark street lamp", 32.62m);
        var overview = SignedIn(w.Manager).GetRequiredService<IOverviewService>();

        Assert.Equal([old, young], (await overview.PageWaitingAsync(null, 1)).Items.Select(r => r.ReportId));
        Assert.Equal(new WaitingCounts(2, 1), await overview.CountWaitingAsync());
        Assert.Equal(young, Assert.Single((await overview.PageWaitingAsync("lamp", 1)).Items).ReportId);
        Assert.Empty((await overview.PageWaitingAsync("nothing like it", 1)).Items);
        Assert.Equal(("breach", "1 h too long"), (await LineAsync(SignedIn(w.Manager), old)) is var late ? (late.Level, late.LeftText) : default);
        Assert.Equal(("ok", "4 h left to answer"), (await LineAsync(SignedIn(w.Manager), young)) is var fine ? (fine.Level, fine.LeftText) : default);
    }

    [Fact]
    public async Task The_number_is_the_same_as_on_the_map()
    {
        var w = await SetUpWorldAsync(respondHours: 4);
        await WaitingAsync(w);
        Clock.Advance(TimeSpan.FromHours(5));
        await WaitingAsync(w, "Dark street lamp", 32.62m);
        var services = SignedIn(w.Manager);

        var pins = (await services.GetRequiredService<ILiveMapService>().ListPinsAsync()).Items.Where(p => p.Status == "waiting").ToList();
        Assert.Equal(new WaitingCounts(pins.Count, pins.Count(p => p.Late)), await services.GetRequiredService<IOverviewService>().CountWaitingAsync());
    }

    [Fact]
    public void The_name_is_read_back_from_the_message()
    {
        var report = new Report { Reference = "RN-2026-0009", Title = "Broken curb asks for a crew for years" };
        Assert.Equal("Eng. Sami Al-Zoubi", CrewAsk.Asker(CrewAsk.Body("Eng. Sami Al-Zoubi", report)));
    }
}
