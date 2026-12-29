using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The read-only pages of the staff screens: dashboard, heatmap, archive, operations map, platform and finance overview.</summary>
public class OverviewServiceTests : ServiceTest
{
    [Fact]
    public async Task The_dashboard_counts_open_reports_and_the_ones_received_today()
    {
        var w = await SetUpWorldAsync();
        var now = Clock.GetUtcNow().UtcDateTime;
        await AddReportAsync(w.City, w.Resident, w.Category, createdAt: now.AddHours(-2));
        await AddReportAsync(w.City, w.Resident, w.Category, createdAt: now.AddDays(-3));
        await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: now.AddDays(-3));

        var page = await Get<IOverviewService>().GetDashboardAsync(w.Manager.Id, days: 99);   // 99 is not allowed: 14 days

        Assert.Equal(14, page.Days);
        Assert.True(page.OpenIncidents >= 2);
        Assert.True(page.ReceivedLast24Hours >= 1);
        Assert.Equal(14, page.PerDay.Count);
    }

    [Fact]
    public async Task A_day_on_the_chart_is_a_day_in_Jordan()
    {
        var w = await SetUpWorldAsync();
        // 8 March, 22:30 UTC is 9 March, 1:30 am in Jordan.
        await AddReportAsync(w.City, w.Resident, w.Category, createdAt: new DateTime(2098, 3, 8, 22, 30, 0, DateTimeKind.Utc));

        var days = (await Get<IOverviewService>().GetDashboardAsync(w.Manager.Id, days: 7)).PerDay;

        Assert.Equal(new DateTime(2098, 3, 10), days[^1].Day);
        Assert.Equal(1, days.Single(d => d.Day == new DateTime(2098, 3, 9)).Received);
        Assert.Equal(0, days.Single(d => d.Day == new DateTime(2098, 3, 8)).Received);
    }

    [Fact]
    public async Task The_operations_map_has_open_reports_and_not_old_closed_ones()
    {
        var w = await SetUpWorldAsync();
        var open = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Waiting);
        var closedOld = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed);
        var rejected = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Rejected);

        var map = await Get<IOverviewService>().GetOpsMapAsync();

        Assert.Contains(map.Pins.Items, r => r.Id == open.Id && r.Status == "waiting");
        Assert.DoesNotContain(map.Pins.Items, r => r.Id == closedOld.Id);   // closed without a closing date is not lately fixed
        Assert.DoesNotContain(map.Pins.Items, r => r.Id == rejected.Id);
    }

    [Fact]
    public async Task The_heatmap_lists_the_areas_categories_and_recent_reports()
    {
        var w = await SetUpWorldAsync();
        var report = await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime.AddDays(-5));

        var heat = await Get<IOverviewService>().GetHeatmapAsync();

        Assert.Contains(heat.Points, p => p.Id == report.Id);
        Assert.Contains(heat.Categories, c => c.Id == w.Category.Id);
    }

    [Fact]
    public async Task A_report_history_is_oldest_first_and_unknown_reports_have_none()
    {
        var w = await SetUpWorldAsync();
        var (reportId, _) = await AssignedJobAsync(w);

        var history = await Get<IOverviewService>().GetHistoryAsync(reportId);

        Assert.NotNull(history);
        Assert.NotEmpty(history!);
        Assert.Equal(history.OrderBy(h => h.At), history);
        Assert.Null(await Get<IOverviewService>().GetHistoryAsync(int.MaxValue));
    }

    [Fact]
    public async Task An_archived_report_shows_the_crew_and_its_before_and_after_photos()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        var now = Clock.GetUtcNow().UtcDateTime;
        await ChangeAsync(db =>
        {
            db.WorkPhotos.Add(new WorkPhoto { WorkOrderId = orderId, TakenById = w.Member.Id, Kind = Statuses.WorkPhotoKind.Before, Url = "/uploads/before.jpg", TakenAt = now });
            db.WorkPhotos.Add(new WorkPhoto { WorkOrderId = orderId, TakenById = w.Member.Id, Kind = Statuses.WorkPhotoKind.After, Url = "/uploads/after.jpg", TakenAt = now.AddHours(1) });
            db.Reports.Single(r => r.Id == reportId).Stage = Statuses.ReportStage.Closed;
        });

        var row = Assert.Single((await Get<IOverviewRepository>().PageArchiveAsync(new ArchiveFilter(), 1, 10)).Items, r => r.ReportId == reportId);

        Assert.Equal(w.Team.Name, row.Team);
        Assert.Equal(w.Department.Name, row.Department);
        Assert.Equal(("/uploads/before.jpg", "/uploads/after.jpg"), (row.BeforeUrl, row.AfterUrl));
    }

    [Fact]
    public async Task The_platform_overview_has_a_card_per_city_with_its_manager_and_staff()
    {
        var w = await SetUpWorldAsync();
        await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime);

        var card = Assert.Single(await Get<IPlatformService>().ListMunicipalitiesAsync(), c => c.Id == w.City.Id);

        Assert.Equal(w.Manager.FullName, card.Manager);
        Assert.Equal(5, card.StaffAccounts);   // reviewer, leader, member, supervisor, manager (the resident is not staff)
        Assert.Equal(1, card.Crews);
        Assert.Equal(1, card.ReportsThisMonth);
    }

    [Fact]
    public async Task Each_city_card_counts_only_its_own_open_reports_and_jobs_on_time()
    {
        var w = await SetUpWorldAsync();
        await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime);
        var before = await Get<IPlatformService>().ListMunicipalitiesAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);

        var after = await Get<IPlatformService>().ListMunicipalitiesAsync();

        var (was, now) = (before.Single(c => c.Id == w.City.Id), after.Single(c => c.Id == w.City.Id));
        Assert.Equal((1, 0, null), (was.Open, was.Approved, was.OnTimePercent));   // no finished job yet: no percent, never 0%
        Assert.Equal((1, 1, 100), (now.Open, now.Approved, now.OnTimePercent));
        Assert.Equal(before.Where(c => c.Id != w.City.Id).Select(c => (c.Id, c.Open, c.Approved)), after.Where(c => c.Id != w.City.Id).Select(c => (c.Id, c.Open, c.Approved)));
    }

    [Fact]
    public async Task The_finance_overview_shows_a_city_manager_the_volunteer_offers_waiting()
    {
        var w = await SetUpWorldAsync();

        var overview = await Get<IFinanceService>().GetOverviewAsync(Clock.GetUtcNow().Year, w.City.Id);

        Assert.Equal(Clock.GetUtcNow().Month, overview.MonthsSoFar);
        Assert.Equal(overview.MonthsSoFar, overview.Monthly.Count);
        Assert.Contains(overview.Departments, d => d.Id == w.Department.Id && d.Budget is null);   // also without a budget
        Assert.Equal(0, overview.NewOffers);
    }

    [Fact]
    public async Task The_finance_overview_of_a_past_year_covers_twelve_months_and_a_future_year_none()
    {
        var w = await SetUpWorldAsync();
        var finance = Get<IFinanceService>();

        Assert.Equal(12, (await finance.GetOverviewAsync(Clock.GetUtcNow().Year - 1, w.City.Id)).MonthsSoFar);
        Assert.Equal(0, (await finance.GetOverviewAsync(Clock.GetUtcNow().Year + 1, null)).MonthsSoFar);
    }
}
