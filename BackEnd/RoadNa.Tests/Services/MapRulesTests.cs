using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Tests.Services;

/// <summary>The maps follow one set of rules: the same reports, fixed ones for 30 days, and no report dropped without a word.</summary>
public class MapRulesTests : ServiceTest
{
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;

    private async Task CloseAsync(int reportId, int daysAgo)
    {
        await using var db = As();
        db.ReportEvents.Add(new ReportEvent { ReportId = reportId, EventType = "closed", CreatedAt = Now.AddDays(-daysAgo) });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_staff_maps_and_the_public_map_show_the_same_reports()
    {
        var w = await SetUpWorldAsync();
        var waiting = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Waiting, createdAt: Now.AddDays(-200));
        var outside = await AddReportAsync(w.City, w.Resident, w.Category, lat: 31.0m, lng: 36.5m, createdAt: Now.AddDays(-1));
        var fixedLately = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: Now.AddDays(-40));
        var fixedLongAgo = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: Now.AddDays(-60));
        var rejected = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Rejected, createdAt: Now.AddDays(-1));
        await CloseAsync(fixedLately.Id, daysAgo: 20);
        await CloseAsync(fixedLongAgo.Id, daysAgo: 31);

        var staff = (await Get<IOverviewService>().GetOpsMapAsync()).Pins;
        var everywhere = (await Get<IPublicPageService>().GetMapAsync(w.City.Id)).Reports.Select(r => r.Id).Order().ToList();

        var expected = new[] { waiting.Id, outside.Id, fixedLately.Id }.Order().ToList();
        Assert.Equal(expected, staff.Items.Where(p => p.MunicipalityId == w.City.Id).Select(p => p.Id).Order().ToList());
        Assert.Equal(expected, everywhere);
        Assert.Equal(Now.AddDays(-20), staff.Items.Single(p => p.Id == fixedLately.Id).ClosedAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Null(staff.Items.Single(p => p.Id == waiting.Id).ClosedAt);
        Assert.DoesNotContain(staff.Items, p => p.Id == rejected.Id || p.Id == fixedLongAgo.Id);
    }

    [Fact]
    public async Task A_full_map_says_how_many_there_are_and_keeps_the_crews_jobs_then_the_open_ones()
    {
        var w = await SetUpWorldAsync();
        var onCrew = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Assigned, createdAt: Now.AddDays(-9));
        await AddWorkOrderAsync(onCrew, w.Team, w.Manager, Statuses.WorkOrderStatus.Assigned);
        var open = await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Now.AddDays(-5));
        var done = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: Now.AddDays(-1));
        await CloseAsync(done.Id, daysAgo: 0);
        var other = await AddCategoryAsync();
        var another = await AddReportAsync(w.City, w.Resident, other, createdAt: Now.AddDays(-2));
        await using var db = AsCity(w.City.Id);
        var map = new LiveMapRepository(db);

        var (two, total, _) = await map.ListPinsAsync(Now.AddDays(-30), 2);
        var (ofOtherKind, narrowed, _) = await map.ListPinsAsync(Now.AddDays(-30), 500, other.Id);

        Assert.Equal(4, total);
        Assert.Equal(new[] { onCrew.Id, another.Id }, two.Select(p => p.Id));   // the crew's job first, then the newest open one
        Assert.Equal(2, narrowed);
        Assert.Equal(new[] { onCrew.Id, another.Id }, ofOtherKind.Select(p => p.Id));   // the crew's job stays
        Assert.DoesNotContain(ofOtherKind, p => p.Id == open.Id);

        var publicPins = await new PublicRepository(db).ListReportsAsync(w.City.Id, Now.AddDays(-30), 3);
        Assert.DoesNotContain(publicPins, p => p.Id == done.Id);   // the fixed one drops out first, although it is the newest
    }

    [Theory]
    [InlineData(500, 604, 480, 480, false, "All 480 open reports are shown. 104 fixed ones are not.")]
    [InlineData(500, 501, 500, 500, false, "All 500 open reports are shown. 1 fixed one is not.")]
    [InlineData(500, 604, 480, 480, true, "All 480 open reports of this kind, and the jobs crews have now, are shown. 104 fixed ones are not.")]
    [InlineData(500, 624, 560, 500, false, null)]   // open ones are missing too
    [InlineData(500, 624, 0, 0, false, null)]       // nothing is open
    [InlineData(64, 64, 58, 58, false, null)]       // nothing is left out
    public void A_full_map_that_only_left_out_fixed_reports_says_so(int shown, int total, int open, int openShown, bool oneKind, string? expected) =>
        Assert.Equal(expected, MapRules.OnlyFixedLeftOut(shown, total, open, openShown, oneKind));

    [Fact]
    public async Task The_heat_map_and_the_areas_leave_out_rejected_repeated_and_withdrawn_reports()
    {
        var w = await SetUpWorldAsync();
        var sent = Now.AddDays(-3);
        var open = await AddReportAsync(w.City, w.Resident, w.Category, createdAt: sent);
        var fixedOne = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: sent);
        foreach (var stage in MapRules.NotCounted) await AddReportAsync(w.City, w.Resident, w.Category, stage, createdAt: sent);
        var old = await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Now.AddDays(-120));

        var heat = await Get<IOverviewService>().GetHeatmapAsync();
        var byArea = await Get<IDashboardService>().GetHeatmapAsync();
        var byKind = await Get<IDashboardService>().GetCategoryMixAsync();
        var trends = await Get<ITrendService>().GetAsync();

        Assert.Equal(new[] { open.Id, fixedOne.Id }.Order(), heat.Points.Where(p => p.CategoryId == w.Category.Id).Select(p => p.Id).Order());
        Assert.Contains(heat.OpenOlder, o => o.CategoryId == w.Category.Id && o.CreatedAt < Now.AddDays(-90));
        Assert.Equal(2, byArea.Sum(a => a.Reports));
        Assert.Equal(2, byKind.Sum(k => k.Reports));
        Assert.Equal(2, trends.Times.Total);
        Assert.NotEqual(0, old.Id);
    }
}
