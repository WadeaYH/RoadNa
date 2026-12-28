using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>"On time by priority" on Deadlines and "What happened to reports" on the Archive. The clock stands on Monday 10 March 2098, 11 am in Jordan.</summary>
public class ChartTests : ServiceTest
{
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private static readonly DateOnly March = new(2098, 3, 1);
    private static readonly DateTime MarchStart = new(2098, 2, 28, 21, 0, 0);       // 1 March, 12:00 am in Jordan

    private async Task FinishedAsync(World w, string priority, bool onTime, DateTime? at = null)
    {
        var when = at ?? Now;
        var report = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: when.AddDays(-1));
        var order = await AddWorkOrderAsync(report, w.Team, w.Reviewer, Statuses.WorkOrderStatus.Approved);
        await ChangeAsync(db =>
        {
            db.Reports.Single(r => r.Id == report.Id).Priority = priority;
            db.WorkOrders.Single(o => o.Id == order.Id).DueAt = when.AddMinutes(onTime ? 10 : -10);
            db.WorkChecks.Add(new WorkCheck { WorkOrderId = order.Id, SupervisorId = w.Supervisor.Id, Decision = Statuses.WorkCheckDecision.Approved, CheckedAt = when });
        });
    }

    private Task<Report> SentAsync(World w, string stage, DateTime? at = null) => AddReportAsync(w.City, w.Resident, w.Category, stage, createdAt: at ?? Now);
    private IOverviewService For(AppUser who) => SignedIn(who).GetRequiredService<IOverviewService>();

    // ---- On time by priority ----

    [Fact]
    public async Task The_four_priorities_add_up_to_the_six_months_beside_them()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        for (var i = 0; i < 8; i++) await FinishedAsync(w, "critical", onTime: i < 6);
        for (var i = 0; i < 4; i++) await FinishedAsync(w, "high", onTime: i < 3, Now.AddDays(-100));
        await FinishedAsync(w, "medium", onTime: true, AmmanTime.MonthStart(Now, 5));                      // the first moment that counts
        await FinishedAsync(w, "medium", onTime: true, AmmanTime.MonthStart(Now, 5).AddMinutes(-1));       // too old
        await FinishedAsync(other, "low", onTime: true);                                                  // another city

        var (months, priorities) = await SignedIn(w.Manager).GetRequiredService<IDashboardService>().GetOnTimeAsync();

        Assert.Equal(["critical", "high", "medium", "low"], priorities.Select(p => p.Priority));
        Assert.Equal([(6, 8, 75), (3, 4, null), (1, 1, null), (0, 0, null)], priorities.Select(p => (p.Jobs.Part, p.Jobs.Total, p.Jobs.Percent)));
        Assert.Equal((13, 10), (months.Sum(m => m.Total), months.Sum(m => m.OnTime)));
        Assert.Equal((13, 10), (priorities.Sum(p => p.Jobs.Total), priorities.Sum(p => p.Jobs.Part)));
    }

    // ---- What happened to reports ----

    [Fact]
    public void Every_stage_stands_in_exactly_one_group() =>
        Assert.Equal(Statuses.ReportStage.All.Order(), SentGroup.All.SelectMany(g => g.Stages).Order());

    [Fact]
    public async Task The_groups_add_up_to_the_reports_sent_in_that_month_in_jordan()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        foreach (var stage in Statuses.ReportStage.All) await SentAsync(w, stage);
        await SentAsync(w, Statuses.ReportStage.Closed, MarchStart);
        await SentAsync(w, Statuses.ReportStage.Withdrawn, MarchStart.AddMinutes(-1));                     // the last minute of February
        await SentAsync(other, Statuses.ReportStage.Closed);

        var march = await For(w.Manager).GetSentAsync(null);
        Assert.True(march.IsThisMonth);
        Assert.Equal((March, 10), (march.Month, march.Total));
        Assert.Equal([("Fixed", 2), ("In work", 4), ("Waiting for review", 1), ("Same as another", 1), ("Turned down", 1), ("Taken back by the resident", 1)],
            march.Groups.Select(g => (g.Name, g.Reports)));

        var february = await For(w.Manager).GetSentAsync(March.AddMonths(-1));
        Assert.False(february.IsThisMonth);
        Assert.Equal(("Taken back by the resident", 1), (Assert.Single(february.Groups).Name, february.Total));   // the empty groups are left out

        var empty = await For(w.Manager).GetSentAsync(March.AddMonths(-2));
        Assert.Equal(0, empty.Total);
        Assert.Empty(new SentChart(empty, null, false).Flow.Bands);

        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        Assert.Equal(1, (await SignedInTo(admin, other.City.Id).GetRequiredService<IOverviewService>().GetSentAsync(null)).Total);   // only the working city
    }

    [Fact]
    public async Task A_pressed_group_finds_as_many_reports_as_the_chart_says()
    {
        var w = await SetUpWorldAsync();
        foreach (var stage in Statuses.ReportStage.All)
        {
            await SentAsync(w, stage);
            await SentAsync(w, stage, MarchStart.AddMinutes(-1));
        }
        await SentAsync(w, Statuses.ReportStage.Closed);

        var overview = For(w.Manager);
        var chart = new SentChart(await overview.GetSentAsync(null), null, false);
        foreach (var group in chart.Data.Groups.Where(g => g.Outcome is not null))
        {
            Assert.Equal($"/admin/archive?outcome={group.Outcome}&month=2098-03&sent=1", chart.Link(group));
            Assert.Equal(group.Reports, (await overview.PageArchiveAsync(new ArchiveFilter(Outcome: group.Outcome, SentIn: March), 1)).Total);
        }
        Assert.Equal(["In work", "Waiting for review"], chart.Data.Groups.Where(g => chart.Link(g) is null).Select(g => g.Name));   // the Archive has no open reports
    }

    [Theory]
    [InlineData("2098-02", 2098, 2)]
    [InlineData("2020-01", 2020, 1)]
    [InlineData("2098-04", 2098, 3)]      // a coming month
    [InlineData("2019-12", 2098, 3)]      // too old
    [InlineData("0001-01", 2098, 3)]
    [InlineData("2098-13", 2098, 3)]
    [InlineData("abc", 2098, 3)]
    [InlineData(null, 2098, 3)]
    public void A_month_that_cannot_be_shown_is_this_month(string? asked, int year, int month) =>
        Assert.Equal(new DateOnly(year, month, 1), SentMonth.Of(SentChart.Read(asked), Now));

    [Fact]
    public void The_arrows_stop_at_this_month_and_another_year_is_named()
    {
        SentChart Chart(DateOnly month) => new(SentMonth.From(month, Now, new Dictionary<string, int>()), null, false);
        Assert.Equal(("2098-02", null), (Chart(March).Before, Chart(March).After));
        Assert.Equal(("2097-11", "2098-01"), (Chart(new(2097, 12, 1)).Before, Chart(new(2097, 12, 1)).After));
        Assert.Null(Chart(SentMonth.Earliest).Before);
        Assert.Equal(("March", "December 2097"), (SentChart.Name(March, Now), SentChart.Name(new(2097, 12, 1), Now)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(560)]
    [InlineData(7, 7, 7, 7, 7, 7)]
    [InlineData(455, 67, 1, 71, 47, 1)]
    [InlineData(1, 1, 1, 1, 1, 5000)]
    [InlineData(1, 0, 3)]
    public void The_flow_fills_its_height_and_every_row_has_room_for_its_words(params int[] groups)
    {
        var flow = new SentFlow(groups);
        Assert.Equal(groups.Length, flow.Bands.Count);
        Assert.Equal(flow.Height, flow.Bands.Sum(b => b.Row), 6);
        Assert.All(flow.Bands, b => Assert.InRange(b.Row, 29.999, flow.Height));
        Assert.All(flow.Bands, b => Assert.InRange(b.BarShare, 0.1, 100));
        Assert.InRange(flow.Top + flow.Tall, 1, 100);
    }
}
