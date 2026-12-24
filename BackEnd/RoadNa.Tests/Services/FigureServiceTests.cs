using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

public class FigureServiceTests : ServiceTest
{
    [Fact]
    public async Task An_empty_city_has_zeros_and_no_percentages()
    {
        var w = await SetUpWorldAsync();

        var figures = await Get<IDashboardService>().GetFiguresAsync();

        Assert.Equal(0, figures.ToReview);
        Assert.Equal(0, figures.OverdueJobs);
        Assert.Null(figures.OnTimePercent);
        Assert.Null(figures.AverageFixHours);
        Assert.Equal(1, figures.TeamsFree);
        Assert.Equal(0, figures.TeamsBusy);
    }

    [Fact]
    public async Task The_figures_follow_a_report_through_the_flow()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var dashboard = Get<IDashboardService>();
        var (_, first) = await AssignedJobAsync(w, title: "Pothole near the school");
        await AssignedJobAsync(w, 32.57m, "Broken kerb on 5th street"); // queued behind the first job of the same crew

        var queued = await dashboard.GetFiguresAsync();
        Assert.Equal(2, queued.InProgress);   // both reports are assigned
        Assert.Equal(1, queued.TeamsFree);    // a queued job does not make the crew busy

        await Get<IWorkOrderService>().OnMyWayAsync(first, w.Leader.Id);
        var onTheRoad = await dashboard.GetFiguresAsync();
        Assert.Equal(1, onTheRoad.TeamsBusy);
        Assert.Equal(0, onTheRoad.TeamsFree);
    }

    [Fact]
    public async Task A_job_past_its_deadline_is_overdue_until_the_deadline_is_moved()
    {
        var w = await SetUpWorldAsync(fixHours: 24);
        var (_, orderId) = await AssignedJobAsync(w);
        var dashboard = Get<IDashboardService>();
        Assert.Empty(await dashboard.ListOverdueAsync());

        Clock.Advance(TimeSpan.FromHours(30));
        var overdue = await dashboard.ListOverdueAsync();
        Assert.Equal([orderId], overdue.Select(o => o.WorkOrderId));
        Assert.Equal(1, (await dashboard.GetFiguresAsync()).OverdueJobs);

        var newDue = Clock.GetUtcNow().UtcDateTime.AddDays(1);
        Assert.True((await Get<IEscalationService>().ExtendDeadlineAsync(orderId, w.Supervisor.Id, newDue, Statuses.DeadlineExtensionReason.Weather)).Succeeded);
        Assert.Empty(await dashboard.ListOverdueAsync());
    }

    [Fact]
    public async Task On_time_percent_and_average_fix_time_come_from_closed_jobs()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var dashboard = Get<IDashboardService>();

        var (_, onTime) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, onTime, hoursOnSite: 5);                                          // finished 5 h after it was reported
        await Get<IWorkCheckService>().ApproveAsync(onTime, w.Supervisor.Id);

        var (_, late) = await AssignedJobAsync(w, 32.58m, "Broken kerb on 5th street");
        Clock.Advance(TimeSpan.FromHours(60));                                                     // past the 48 h promise
        await SubmitJobAsync(w, late, hoursOnSite: 1);
        await Get<IWorkCheckService>().ApproveAsync(late, w.Supervisor.Id);

        var figures = await dashboard.GetFiguresAsync();

        Assert.Equal(2, figures.ClosedLast30Days);
        Assert.Equal(50.0, figures.OnTimePercent);
        Assert.NotNull(figures.AverageFixHours);
        Assert.InRange(figures.AverageFixHours!.Value, 5, 70);
    }

    [Fact]
    public async Task A_report_closed_before_it_was_created_is_not_counted_in_the_fix_time()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId, hoursOnSite: 5);
        await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id);
        // Bad data, as a hand-written test row can leave it: created two days after it was closed.
        await ChangeAsync(db => db.Reports.Single(r => r.Id == reportId).CreatedAt = Clock.GetUtcNow().UtcDateTime.AddDays(2));

        var alone = await Get<IDashboardService>().GetFiguresAsync();
        Assert.Null(alone.AverageFixHours);

        var (_, good) = await AssignedJobAsync(w, 32.58m, "Broken kerb on 5th street");
        await SubmitJobAsync(w, good, hoursOnSite: 5);
        await Get<IWorkCheckService>().ApproveAsync(good, w.Supervisor.Id);

        var figures = await Get<IDashboardService>().GetFiguresAsync();
        Assert.Equal(5.0, figures.AverageFixHours!.Value, 1);
    }

    [Fact]
    public async Task The_heatmap_and_category_mix_count_reports_by_area_and_category()
    {
        var w = await SetUpWorldAsync();
        var area = new RoadNa.Web.Data.Entities.Area { MunicipalityId = w.City.Id, Name = "Al-Nuzha", CenterLat = 32.55m, CenterLng = 35.85m };
        await ChangeAsync(db => db.Areas.Add(area));
        await ChangeAsync(db =>
        {
            db.Reports.Add(new RoadNa.Web.Data.Entities.Report { Reference = "RN-1999-0001", MunicipalityId = w.City.Id, ReporterId = w.Resident.Id, CategoryId = w.Category.Id, AreaId = area.Id, Title = "Pothole", Description = "Hole", Lat = 32.55m, Lng = 35.85m, Priority = "low", Stage = "review", Source = "resident", CreatedAt = Clock.GetUtcNow().UtcDateTime });
            db.Reports.Add(new RoadNa.Web.Data.Entities.Report { Reference = "RN-1999-0002", MunicipalityId = w.City.Id, ReporterId = w.Resident.Id, CategoryId = w.Category.Id, AreaId = area.Id, Title = "Pothole 2", Description = "Hole", Lat = 32.55m, Lng = 35.85m, Priority = "low", Stage = "review", Source = "resident", CreatedAt = Clock.GetUtcNow().UtcDateTime });
            db.Reports.Add(new RoadNa.Web.Data.Entities.Report { Reference = "RN-1999-0003", MunicipalityId = w.City.Id, ReporterId = w.Resident.Id, CategoryId = w.Category.Id, Title = "No area", Description = "Hole", Lat = 32.55m, Lng = 35.85m, Priority = "low", Stage = "review", Source = "resident", CreatedAt = Clock.GetUtcNow().UtcDateTime });
            db.Reports.Add(new RoadNa.Web.Data.Entities.Report { Reference = "RN-1999-0004", MunicipalityId = w.City.Id, ReporterId = w.Resident.Id, CategoryId = w.Category.Id, AreaId = area.Id, Title = "Old", Description = "Hole", Lat = 32.55m, Lng = 35.85m, Priority = "low", Stage = "review", Source = "resident", CreatedAt = Clock.GetUtcNow().UtcDateTime.AddDays(-90) });
        });
        var dashboard = Get<IDashboardService>();

        var heat = await dashboard.GetHeatmapAsync(30);
        Assert.Equal(2, heat.Single(h => h.AreaId == area.Id).Reports);
        Assert.Equal("Al-Nuzha", heat.Single(h => h.AreaId == area.Id).AreaName);
        Assert.Equal(1, heat.Single(h => h.AreaId == null).Reports);   // reports with no area still count

        var mix = await dashboard.GetCategoryMixAsync(30);
        Assert.Equal(3, mix.Single(c => c.CategoryId == w.Category.Id).Reports);
    }

    [Fact]
    public async Task A_manager_sets_the_sla_and_new_jobs_use_it()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        var service = Get<ISlaTargetService>();

        Assert.False((await service.SetAsync(w.Reviewer.Id, Statuses.SlaTargetPriority.Medium, 2, 10)).Succeeded);
        Assert.False((await service.SetAsync(w.Manager.Id, "whenever", 2, 10)).Succeeded);
        Assert.False((await service.SetAsync(w.Manager.Id, Statuses.SlaTargetPriority.Medium, 10, 2)).Succeeded); // fixing cannot be faster than answering
        Assert.True((await service.SetAsync(w.Manager.Id, Statuses.SlaTargetPriority.Low, 2, 10)).Succeeded); // a report with no warnings is "low"
        Assert.True((await service.SetAsync(w.Manager.Id, Statuses.SlaTargetPriority.Critical, 1, 4)).Succeeded);

        var list = await service.ListAsync();
        Assert.Equal(Statuses.SlaTargetPriority.Critical, list[0].Priority);                                      // most urgent first
        Assert.Equal((short)10, list.Single(t => t.Priority == Statuses.SlaTargetPriority.Low).FixHours);

        var (_, orderId) = await AssignedJobAsync(w);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime.AddHours(10), (await Fresh().WorkOrders.FindAsync(orderId))!.DueAt);
    }
}
