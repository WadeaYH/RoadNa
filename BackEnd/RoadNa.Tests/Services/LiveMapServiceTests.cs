using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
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
        await ChangeAsync(db =>
        {
            db.AppUsers.Single(u => u.Id == w.Leader.Id).FullName = "Lina Leader";
            db.TeamMembers.Add(new TeamMember { TeamId = w.Team.Id, UserId = w.Leader.Id });   // the leader has a member row too
        });
        var (firstReport, firstOrder) = await AssignedJobAsync(w, title: "Deep pothole on Al-Nuzha street");
        var (secondReport, _) = await AssignedJobAsync(w, lat: 32.5571m, title: "Second pothole near the school");
        Assert.True((await Get<IWorkOrderService>().OnMyWayAsync(firstOrder, w.Leader.Id)).Succeeded);

        var map = await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id);

        var crew = Assert.Single(map.Crews, c => c.Id == w.Team.Id);
        var refs = map.Reports.Where(r => r.Id == firstReport || r.Id == secondReport).ToDictionary(r => r.Id, r => r.Ref);
        Assert.Equal([refs[firstReport], refs[secondReport]], crew.Plan);   // the job it is on the way to comes first
        Assert.Equal(Statuses.WorkOrderStatus.OnWay, crew.Doing);
        Assert.Equal("Lina Leader", crew.Leader);
        Assert.Equal([w.Member.FullName], crew.Members);   // the leader is named once, on their own
        Assert.All(map.Reports.Where(r => r.Id == firstReport || r.Id == secondReport), r => Assert.Equal("progress", r.Status));
    }

    [Fact]
    public async Task A_crew_shows_only_a_vehicle_the_city_really_has()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).VehicleId = null);

        Assert.Null((await CrewAsync(w)).Vehicle);   // no invented truck
        Assert.NotNull((await CrewAsync(w)).VehicleNote);

        await ChangeAsync(db =>
        {
            var team = db.Teams.Single(t => t.Id == w.Team.Id);
            team.Vehicle = new Vehicle { DepartmentId = team.DepartmentId, Plate = $"LM-{w.Team.Id}", Kind = Statuses.VehicleKind.Jetter };
        });
        var crew = await CrewAsync(w);
        Assert.Equal((Statuses.VehicleKind.Jetter, $"LM-{w.Team.Id}", null), (crew.Vehicle, crew.Plate, crew.VehicleNote));
    }

    private async Task<MapCrew> CrewAsync(World w) =>
        Assert.Single((await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Crews, c => c.Id == w.Team.Id);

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

    [Fact]
    public async Task A_pin_is_late_after_its_deadline_or_when_no_crew_has_it_in_time()
    {
        var w = await SetUpWorldAsync(fixHours: 48, respondHours: 4);
        var (job, _) = await AssignedJobAsync(w);
        var waiting = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Waiting, createdAt: Clock.GetUtcNow().UtcDateTime);

        Assert.Equal((false, false), await LateAsync(job, waiting.Id));
        Clock.Advance(TimeSpan.FromHours(5));
        Assert.Equal((false, true), await LateAsync(job, waiting.Id));   // a crew has the job, so its own deadline counts
        Clock.Advance(TimeSpan.FromHours(48));
        Assert.Equal((true, true), await LateAsync(job, waiting.Id));
    }

    private async Task<(bool Job, bool Waiting)> LateAsync(int job, int waiting)
    {
        var late = (await Get<ILiveMapService>().ListPinsAsync()).Items.ToDictionary(p => p.Id, p => p.Late);
        return (late[job], late[waiting]);
    }

    [Fact]
    public async Task A_repair_counts_as_fixed_today_only_on_the_day_it_was_approved()
    {
        var w = await SetUpWorldAsync();
        var (report, order) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, order);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id)).Succeeded);

        var pin = Assert.Single((await Get<ILiveMapService>().ListPinsAsync()).Items, p => p.Id == report);
        Assert.Equal(("fixed", true, false), (pin.Status, pin.FixedToday, pin.Late));
        Clock.Advance(TimeSpan.FromDays(1));
        Assert.False(Assert.Single((await Get<ILiveMapService>().ListPinsAsync()).Items, p => p.Id == report).FixedToday);
    }

    [Fact]
    public async Task Pins_belong_to_the_city_of_the_person_who_looks()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var mine = await AddReportAsync(w.City, w.Resident, w.Category);
        var theirs = await AddReportAsync(other.City, other.Resident, other.Category);
        await using var db = As(new FakeCurrentUser(w.City.Id, Statuses.AppUserRole.Supervisor, w.Supervisor.Id));

        var (pins, _, _) = await new LiveMapRepository(db).ListPinsAsync(Clock.GetUtcNow().UtcDateTime.AddDays(-7), 500);

        Assert.Contains(pins, p => p.Id == mine.Id);
        Assert.DoesNotContain(pins, p => p.Id == theirs.Id);
    }

    [Theory]
    [InlineData("Roads & Potholes", "i-report-road")]
    [InlineData("Lights & Signals", "i-report-lamp")]
    [InlineData("Rubbish & Debris", "i-report-bag")]
    [InlineData("Parks & Trees", "i-report-tree")]
    [InlineData("Water & Drains", "i-report-drain")]
    [InlineData("Sidewalks & Signs", "i-report-sign")]
    [InlineData("Something new", "i-report-road")]
    public void Every_kind_of_problem_has_its_own_picture(string category, string icon) => Assert.Equal(icon, CategoryLook.Icon(category));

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
