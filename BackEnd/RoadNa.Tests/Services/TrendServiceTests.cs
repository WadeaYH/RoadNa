using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The five numbers of the dashboard's trends. The clock stands on Monday 10 March 2098, 11 am in Jordan (8:00 UTC).</summary>
public class TrendServiceTests : ServiceTest
{
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private Task<CityTrends> TrendsAsync() => Get<ITrendService>().GetAsync();

    /// <summary>The trends as a person of one city gets them: the same service, on a context with that city's filter.</summary>
    private Task<CityTrends> TrendsOfAsync(Municipality city) => new TrendService(new TrendRepository(AsCity(city.Id)), new CrewOrderService(new CrewOrderRepository(AsCity(city.Id)), Clock), Clock).GetAsync();

    private async Task CloseAsync(Report report, DateTime at) => await ChangeAsync(db => db.ReportEvents.Add(new ReportEvent { ReportId = report.Id, EventType = Statuses.ReportEventEventType.Closed, CreatedAt = at }));

    private Task RateAsync(Report report, byte stars, DateTime at) => ChangeAsync(db => db.Ratings.Add(new Rating { ReportId = report.Id, Stars = stars, CreatedAt = at }));

    private Task CheckAsync(World w, WorkOrder order, string decision, DateTime at) =>
        ChangeAsync(db => db.WorkChecks.Add(new WorkCheck { WorkOrderId = order.Id, SupervisorId = w.Supervisor.Id, Decision = decision, Reason = "Not flat.", CheckedAt = at }));

    [Fact]
    public async Task A_city_with_no_reports_has_empty_trends_and_no_made_up_numbers()
    {
        var w = await SetUpWorldAsync();

        var t = await TrendsOfAsync(w.City);

        Assert.Equal(new WeekChange(0, 0), t.Received);
        Assert.Null(t.Received.Percent);
        Assert.Equal(0, t.CameBack.Week.ThisWeek);
        Assert.Equal(0, t.CameBack.Checks);
        Assert.Null(t.Ratings.Average);
        Assert.False(t.Ratings.Enough);
        Assert.Equal(7 * 12, t.Times.Slots.Count);
        Assert.Null(t.Times.Busiest);
        var crew = Assert.Single(t.Crews);
        Assert.Null(crew.Status);
        Assert.Equal((0, 0), (crew.Done, crew.Left));
    }

    [Fact]
    public async Task This_week_is_compared_with_the_same_part_of_last_week()
    {
        var w = await SetUpWorldAsync();
        async Task At(DateTime when) => await AddReportAsync(w.City, w.Resident, w.Category, createdAt: when);
        await At(Now.AddHours(-1));
        await At(AmmanTime.DayStart(Now, daysBack: 6));                      // the first minute of this week
        await At(AmmanTime.DayStart(Now, daysBack: 6).AddMinutes(-1));       // last Monday, 11:59 pm: later than now was a week ago
        await At(Now.AddDays(-7).AddMinutes(-1));                            // last Monday morning: last week
        await At(AmmanTime.DayStart(Now, daysBack: 13).AddMinutes(-1));      // too old
        var closed = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: Now.AddDays(-40));
        await CloseAsync(closed, Now.AddDays(-2));

        var t = await TrendsOfAsync(w.City);

        Assert.Equal(new WeekChange(2, 1), t.Received);
        Assert.Equal(new WeekChange(1, 0), t.Fixed);
    }

    [Theory]
    [InlineData(12, 9, null)]     // too few last week for a percentage
    [InlineData(12, 10, 20)]
    [InlineData(23, 25, -8)]
    [InlineData(0, 0, null)]
    public void A_percentage_needs_enough_reports_last_week(int now, int before, int? percent) => Assert.Equal(percent, new WeekChange(now, before).Percent);

    [Fact]
    public async Task Work_that_came_back_counts_each_repair_once_and_says_how()
    {
        var w = await SetUpWorldAsync();
        var twice = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Checking, createdAt: Now.AddDays(-9));
        var order = await AddWorkOrderAsync(twice, w.Team, w.Reviewer, Statuses.WorkOrderStatus.SentBack);
        await CheckAsync(w, order, Statuses.WorkCheckDecision.SentBack, Now.AddDays(-8));     // last week
        await CheckAsync(w, order, Statuses.WorkCheckDecision.SentBack, Now.AddDays(-2));
        await CheckAsync(w, order, Statuses.WorkCheckDecision.SentBack, Now.AddDays(-1));
        var fine = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: Now.AddDays(-9));
        await CheckAsync(w, await AddWorkOrderAsync(fine, w.Team, w.Reviewer, Statuses.WorkOrderStatus.Approved), Statuses.WorkCheckDecision.Approved, Now.AddDays(-1));
        await ChangeAsync(db => db.ReopenRequests.Add(new ReopenRequest { ReportId = fine.Id, RequestedById = w.Resident.Id, Reason = "It broke again.", CreatedAt = Now.AddHours(-3) }));

        var back = (await TrendsOfAsync(w.City)).CameBack;

        Assert.Equal(new WeekChange(2, 1), back.Week);
        Assert.Equal(4, back.Checks);
        Assert.Equal([fine.Id, twice.Id], back.Jobs.Select(j => j.ReportId));                // the newest first
        Assert.True(back.Jobs[0].Reopened);
        Assert.Equal(0, back.Jobs[0].SentBack);
        Assert.Equal(2, back.Jobs[1].SentBack);
        Assert.False(back.Jobs[1].Reopened);
    }

    [Fact]
    public async Task Ratings_are_spread_over_the_stars_and_few_ratings_are_not_enough()
    {
        var w = await SetUpWorldAsync();
        byte[] stars = [5, 5, 4, 1];
        foreach (var s in stars) await RateAsync(await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed), s, Now.AddDays(-3));
        await RateAsync(await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed), 1, Now.AddDays(-31));   // too old

        var few = (await TrendsOfAsync(w.City)).Ratings;
        Assert.Equal([1, 0, 0, 1, 2], few.PerStar.OrderBy(s => s.Key).Select(s => s.Value));
        Assert.Equal(3.75, few.Average);
        Assert.False(few.Enough);

        await RateAsync(await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed), 5, Now);
        Assert.True((await TrendsOfAsync(w.City)).Ratings.Enough);
    }

    [Fact]
    public async Task Report_times_use_the_clock_in_Jordan_and_name_a_busiest_time_only_with_enough_reports()
    {
        var w = await SetUpWorldAsync();
        // Saturday 8 March, 22:30 UTC is already Sunday 1:30 am in Jordan.
        for (var i = 0; i < 12; i++) await AddReportAsync(w.City, w.Resident, w.Category, createdAt: new DateTime(2098, 3, 8, 22, 30, 0, DateTimeKind.Utc));

        var few = (await TrendsOfAsync(w.City)).Times;
        Assert.Equal(12, few.Slots.Single(s => s.Reports > 0).Reports);
        Assert.Equal((new DateTime(2098, 3, 9).DayOfWeek, 0), (few.Slots.Single(s => s.Reports > 0).Day, few.Slots.Single(s => s.Reports > 0).FromHour));
        Assert.Null(few.Busiest);

        for (var i = 0; i < 8; i++) await AddReportAsync(w.City, w.Resident, w.Category, createdAt: new DateTime(2098, 3, 6, 6, 0, 0, DateTimeKind.Utc));
        Assert.Equal(12, (await TrendsOfAsync(w.City)).Times.Busiest!.Reports);

        for (var i = 0; i < 4; i++) await AddReportAsync(w.City, w.Resident, w.Category, createdAt: new DateTime(2098, 3, 6, 6, 0, 0, DateTimeKind.Utc));
        Assert.Null((await TrendsOfAsync(w.City)).Times.Busiest);                            // two boxes share the top
    }

    [Fact]
    public async Task Crews_today_follow_the_job_from_the_queue_to_done()
    {
        var w = await SetUpWorldAsync();
        var (_, first) = await AssignedJobAsync(w, title: "Pothole near the school");
        await AssignedJobAsync(w, 32.57m, "Broken kerb on 5th street");
        async Task<CrewToday> Crew() => Assert.Single((await TrendsAsync()).Crews, c => c.TeamId == w.Team.Id);

        var queued = await Crew();
        Assert.Null(queued.Status);                                                          // jobs in the queue do not make a crew busy
        Assert.Equal(("Pothole near the school", 0, 2), (queued.Title, queued.Done, queued.Left));

        await Get<IWorkOrderService>().OnMyWayAsync(first, w.Leader.Id);
        Assert.Equal(Statuses.WorkOrderStatus.OnWay, (await Crew()).Status);
        await Get<IWorkOrderService>().ArrivedAsync(first, w.Leader.Id);
        await Get<IWorkOrderService>().AddPhotoAsync(first, w.Member.Id, Statuses.WorkPhotoKind.Before, "/uploads/b.jpg");
        await Get<IWorkOrderService>().StartWorkAsync(first, w.Leader.Id);
        await Get<IWorkOrderService>().AddPhotoAsync(first, w.Member.Id, Statuses.WorkPhotoKind.After, "/uploads/a.jpg");
        Assert.True((await Get<IWorkOrderService>().SubmitAsync(first, w.Leader.Id)).Succeeded);

        var handedIn = await Crew();
        Assert.Equal(("Broken kerb on 5th street", 1, 1, 1), (handedIn.Title, handedIn.Done, handedIn.Left, handedIn.Checking));

        await Get<IWorkCheckService>().ApproveAsync(first, w.Supervisor.Id);
        Assert.Equal((1, 0), ((await Crew()).Done, (await Crew()).Checking));                // approved today is still done today

        Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(0, (await Crew()).Done);                                                // a new day starts at zero
        Assert.True((await Get<IReportService>().ReopenAsync((await Fresh().WorkOrders.FindAsync(first))!.ReportId, w.Resident.Id, "The hole is back again.")).Succeeded);
        Assert.Equal((0, 1), ((await Crew()).Done, (await Crew()).Checking));                // reopened by a resident is not work the crew did
    }

    [Fact]
    public async Task Nobody_sees_another_citys_numbers()
    {
        var mine = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var report = await AddReportAsync(other.City, other.Resident, other.Category, Statuses.ReportStage.Closed, createdAt: Now.AddHours(-2));
        await CloseAsync(report, Now.AddHours(-1));
        await RateAsync(report, 1, Now);
        await CheckAsync(other, await AddWorkOrderAsync(report, other.Team, other.Reviewer, Statuses.WorkOrderStatus.InProgress), Statuses.WorkCheckDecision.SentBack, Now.AddHours(-1));
        await ChangeAsync(db => db.ReopenRequests.Add(new ReopenRequest { ReportId = report.Id, RequestedById = other.Resident.Id, Reason = "It broke again.", CreatedAt = Now }));

        var t = await TrendsOfAsync(mine.City);
        Assert.Equal((0, 0, 0, 0, 0), (t.Received.ThisWeek, t.Fixed.ThisWeek, t.CameBack.Week.ThisWeek, t.CameBack.Checks, t.Ratings.Count));
        Assert.Equal(0, t.Times.Total);
        Assert.Equal([mine.Team.Id], t.Crews.Select(c => c.TeamId));

        var theirs = await TrendsOfAsync(other.City);
        Assert.Equal((1, 1, 1, 1, 1), (theirs.Received.ThisWeek, theirs.Fixed.ThisWeek, theirs.CameBack.Week.ThisWeek, theirs.CameBack.Checks, theirs.Ratings.Count));
        Assert.Equal(Statuses.WorkOrderStatus.InProgress, Assert.Single(theirs.Crews).Status);
    }
}
