using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>A crew with a critical job it has not set out for yet is not free: nobody can offer it or pick it for another job.</summary>
public class EmergencyCrewTests : ServiceTest
{
    private async Task<int> NewReportAsync(World w, string title, decimal lat) =>
        (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "It needs a crew.", lat, 35.8469m, w.Category.Id))).Value.Id;

    private async Task<(World World, int Order)> CrewWithEmergencyAsync()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.SlaTargets.Add(new() { MunicipalityId = w.City.Id, Priority = Statuses.ReportPriority.Critical, FixHours = 8, RespondHours = 1 }));
        var id = await NewReportAsync(w, "Traffic light fell on the road", 32.61m);
        var assigned = await Get<IReviewService>().AssignAsync(id, w.Reviewer.Id, priority: Statuses.ReportPriority.Critical);
        Assert.True(assigned.Succeeded, assigned.Error);
        return (w, assigned.Value.Order!.Id);
    }

    [Theory]
    [InlineData(Statuses.ReportPriority.Medium)]
    [InlineData(Statuses.ReportPriority.Critical)]
    public async Task The_server_does_not_pick_it_for_another_job(string priority)
    {
        var (w, _) = await CrewWithEmergencyAsync();
        var other = await NewReportAsync(w, "Second hole near the school", 32.6m);

        var result = await Get<IReviewService>().AssignAsync(other, w.Reviewer.Id, priority: priority);

        Assert.Equal(AssignOutcome.Waiting, result.Value.Outcome);
        Assert.Null(result.Value.PausedOrder);
    }

    [Fact]
    public async Task The_server_refuses_it_when_the_reviewer_names_it()
    {
        var (w, _) = await CrewWithEmergencyAsync();
        var other = await NewReportAsync(w, "Second hole near the school", 32.6m);

        var result = await Get<IReviewService>().AssignAsync(other, w.Reviewer.Id, teamId: w.Team.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("emergency", result.Error);
        await using var db = Fresh();
        Assert.False(await db.WorkOrders.AnyAsync(o => o.ReportId == other));
    }

    [Fact]
    public async Task The_review_page_the_maps_and_the_dashboard_say_where_it_is_going()
    {
        var (w, order) = await CrewWithEmergencyAsync();
        await using var db = Fresh();
        var reference = await db.WorkOrders.Where(o => o.Id == order).Select(o => o.Report.Reference).SingleAsync();

        var team = Assert.Single((await Get<IReviewBoardService>().GetAsync()).Teams);
        Assert.False(team.IsFree);
        Assert.False(team.CanBePulled);
        Assert.Equal((CrewRules.EmergencyLabel, reference), (team.BusyLabel, team.BusyWith));
        Assert.Equal(reference, Assert.Single((await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Crews).Emergency);
        var figures = await Get<IDashboardService>().GetFiguresAsync();
        Assert.Equal((0, 1), (figures.TeamsFree, figures.TeamsBusy));
        Assert.Equal(1, Assert.Single(await Get<IOverviewRepository>().ListDepartmentLoadAsync()).Busy);
    }

    [Fact]
    public async Task Its_leader_can_still_start_the_emergency_and_is_free_again_when_it_is_done()
    {
        var (w, order) = await CrewWithEmergencyAsync();
        var work = Get<IWorkOrderService>();

        var left = await work.OnMyWayAsync(order, w.Leader.Id);

        Assert.True(left.Succeeded, left.Error);
        Assert.Equal("On the way", Assert.Single((await Get<IReviewBoardService>().GetAsync()).Teams).BusyLabel);
        Assert.Null(Assert.Single((await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Crews).Emergency);
        await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order).Status = Statuses.WorkOrderStatus.Approved);
        Assert.True(Assert.Single((await Get<IReviewBoardService>().GetAsync()).Teams).IsFree);
    }

    [Fact]
    public async Task A_crew_pulled_for_an_emergency_is_not_free_and_goes_there_first()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.SlaTargets.Add(new() { MunicipalityId = w.City.Id, Priority = Statuses.ReportPriority.Critical, FixHours = 8, RespondHours = 1 }));
        var (_, first) = await AssignedJobAsync(w);
        var work = Get<IWorkOrderService>();
        Assert.True((await work.OnMyWayAsync(first, w.Leader.Id)).Succeeded);
        var urgent = await NewReportAsync(w, "Traffic light fell on the road", 32.61m);
        var pulled = (await Get<IReviewService>().AssignAsync(urgent, w.Reviewer.Id, priority: Statuses.ReportPriority.Critical)).Value;
        Assert.Equal(first, pulled.PausedOrder!.Id);

        Assert.Equal(CrewRules.EmergencyLabel, Assert.Single((await Get<IReviewBoardService>().GetAsync()).Teams).BusyLabel);
        Assert.Empty(await Get<ITeamRepository>().ListFreeForDepartmentAsync(w.Department.Id));
        Assert.True((await work.OnMyWayAsync(pulled.Order!.Id, w.Leader.Id)).Succeeded);
    }

    [Fact]
    public async Task The_dashboard_names_the_emergency_even_behind_an_older_job()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.SlaTargets.Add(new() { MunicipalityId = w.City.Id, Priority = Statuses.ReportPriority.Critical, FixHours = 8, RespondHours = 1 }));
        await AssignedJobAsync(w);
        var urgent = await NewReportAsync(w, "Traffic light fell on the road", 32.61m);
        await Get<IReviewService>().AssignAsync(urgent, w.Reviewer.Id, priority: Statuses.ReportPriority.Critical);

        var crew = Assert.Single((await Get<ITrendService>().GetAsync()).Crews);

        Assert.True(crew.Emergency);
        Assert.Equal("Traffic light fell on the road", crew.Title);
    }
}
