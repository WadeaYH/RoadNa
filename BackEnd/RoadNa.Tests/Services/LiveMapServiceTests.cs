using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The Live map and City mode read the city's real crews, jobs, reports and escalations.</summary>
public class LiveMapServiceTests : ServiceTest
{
    [Fact]
    public async Task A_crew_carries_its_open_jobs_in_order_and_what_it_is_doing_now()
    {
        var w = await SetUpWorldAsync();
        var (firstReport, firstOrder) = await AssignedJobAsync(w, title: "Deep pothole on Al-Nuzha street");
        var (secondReport, _) = await AssignedJobAsync(w, lat: 32.5571m, title: "Second pothole near the school");
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(firstOrder, w.Leader.Id)).Succeeded);

        var map = await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id);

        var crew = Assert.Single(map.Crews, c => c.Id == w.Team.Id);
        var refs = map.Reports.Where(r => r.Id == firstReport || r.Id == secondReport).ToDictionary(r => r.Id, r => r.Ref);
        Assert.Equal([refs[firstReport], refs[secondReport]], crew.Plan);   // the job it is on the way to comes first
        Assert.Equal(Statuses.WorkOrderStatus.OnWay, crew.Doing);
        Assert.Equal(w.Leader.FullName, crew.Leader);
        Assert.Contains(w.Member.FullName, crew.Members);
        Assert.All(map.Reports.Where(r => r.Id == firstReport || r.Id == secondReport), r => Assert.Equal("progress", r.Status));
    }

    [Fact]
    public async Task An_escalation_shows_on_its_report_pin_with_the_job_deadline()
    {
        var w = await SetUpWorldAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        Assert.True((await Get<IEscalationService>().RaiseAsync(orderId, w.Supervisor.Id, "The crew is on another job and this one is flooding the road.")).Succeeded);

        var pin = Assert.Single((await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Reports, r => r.Id == reportId);

        Assert.NotNull(pin.Escalation);
        Assert.Equal(w.Supervisor.FullName, pin.Escalation!.By);
        Assert.True(pin.Escalation.DueAt > Clock.GetUtcNow().UtcDateTime);
    }

    [Theory]
    [InlineData("Street Lighting", "lighting", "bucket")]
    [InlineData("Sanitation and Waste", "sanitation", "compactor")]
    [InlineData("Parks and Trees", "parks", "compactor")]
    [InlineData("Storm Water and Drains", "drainage", "jetter")]
    [InlineData("Roads Department", "roads", "patch")]
    public void A_department_name_gives_the_crew_kind_and_its_usual_vehicle(string department, string kind, string vehicle)
    {
        Assert.Equal(kind, LiveMapService.KindOf(department));
        Assert.Equal(vehicle, LiveMapService.DefaultVehicle(kind));
    }

    [Fact]
    public async Task A_manager_can_extend_a_job_deadline_from_city_mode()
    {
        var w = await SetUpWorldAsync();
        var (_, orderId) = await AssignedJobAsync(w);
        var later = Clock.GetUtcNow().UtcDateTime.AddDays(5);

        var moved = await Get<IEscalationService>().ExtendDeadlineAsync(orderId, w.Manager.Id, later, Statuses.DeadlineExtensionReason.Materials);
        var again = await Get<IEscalationService>().ExtendDeadlineAsync(orderId, w.Manager.Id, later, Statuses.DeadlineExtensionReason.Materials);

        Assert.True(moved.Succeeded, moved.Error);
        Assert.False(again.Succeeded);   // the new date must be later than the current deadline
    }
}
