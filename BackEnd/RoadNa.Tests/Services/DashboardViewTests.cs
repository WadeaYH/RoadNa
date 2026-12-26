using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Fleet;

namespace RoadNa.Tests.Services;

/// <summary>Only the city's manager answers a supervisor, so only the manager gets the Decide button.</summary>
public class DashboardViewTests : ServiceTest
{
    private async Task<DashboardView> ViewAsync(int personId, string role)
    {
        var page = await Get<IOverviewService>().GetDashboardAsync(personId, 7);
        return new DashboardView(page, await Get<ITrendService>().GetAsync(), "Irbid", "", Clock.GetUtcNow().UtcDateTime, role,
            await Get<IVehicleBoardService>().GetListAsync(personId, null, null, 1),
            new DashboardMap(await Get<ILiveMapService>().ListPinsAsync(), page.Figures, role));
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Manager, true)]
    [InlineData(Statuses.AppUserRole.Admin, false)]
    [InlineData(Statuses.AppUserRole.Supervisor, false)]
    public async Task Only_the_manager_may_decide(string role, bool decides)
    {
        var w = await SetUpWorldAsync();
        var view = await ViewAsync(w.Manager.Id, role);

        Assert.Equal(decides, view.CanDecide);
        Assert.Equal(decides, view.DecisionsLine.Length > 0);
        Assert.Equal(role == Statuses.AppUserRole.Admin, view.WhoDecidesNote.Contains("only the manager answers"));
    }

    [Theory]
    [InlineData(-10, 13)]    // late: before the "Now" line
    [InlineData(1, 41)]      // due in a minute: next to the line, not on it
    [InlineData(13, 41)]
    [InlineData(120, 56)]    // on the "+2 h" line
    [InlineData(240, 78)]    // on the "+4 h" line
    [InlineData(360, 100)]
    public async Task A_due_dot_never_sits_on_the_now_line(int minutes, double place)
    {
        var w = await SetUpWorldAsync();
        var now = Clock.GetUtcNow().UtcDateTime;
        var view = await ViewAsync(w.Manager.Id, Statuses.AppUserRole.Manager);

        Assert.Equal(place, double.Parse(view.DuePlace(now.AddMinutes(minutes)), System.Globalization.CultureInfo.InvariantCulture), 1);
    }

    private static MapPin Pin(int id, string status, bool late = false) =>
        new(id, $"RN-{id}", 1, "Pothole", "Downtown", "Roads", 32.55m, 35.85m, status, "high", "Roads", "i-report-road", late, false, DateTime.UtcNow, null, null);

    private static DashboardMap MapOf(string role, int busy, params MapPin[] pins) =>
        new(new MapPins(pins, pins.Length, pins.Length, null, []), new CityFigures(0, 0, 0, 0, 0, 0, null, null, 0, busy), role);

    [Fact]
    public void The_small_map_shows_only_what_needs_eyes()
    {
        var map = MapOf(Statuses.AppUserRole.Manager, 5,
            Pin(1, "review"), Pin(2, "review", late: true), Pin(3, "waiting", late: true), Pin(4, "waiting"),
            Pin(5, "progress", late: true), Pin(6, "progress"), Pin(7, "check"), Pin(8, "check", late: true), Pin(9, "fixed"));

        Assert.Equal([3, 4, 5, 6, 8], map.Dots.Select(d => d.Id).Order());
        Assert.Equal([false, false, true, true, true], map.Dots.Select(d => d.Late));   // the late ones lie on top
        Assert.Equal((1, 1), (map.LateChecks, map.TooLong));
        Assert.Equal("5 crews out", map.CrewsOut);
    }

    [Fact]
    public void Nothing_to_look_at_is_an_empty_map()
    {
        Assert.True(MapOf(Statuses.AppUserRole.Manager, 0, Pin(1, "review", late: true), Pin(2, "check"), Pin(3, "fixed")).Empty);
        Assert.Equal("No crew is out", MapOf(Statuses.AppUserRole.Manager, 0).CrewsOut);
        Assert.Equal("1 crew out", MapOf(Statuses.AppUserRole.Manager, 1).CrewsOut);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Manager, "/admin/live-map")]
    [InlineData(Statuses.AppUserRole.Admin, "/admin/live-map")]
    [InlineData(Statuses.AppUserRole.Supervisor, "/admin/ops-map")]   // a supervisor may not open the Live map
    public void The_small_map_opens_a_map_this_person_may_open(string role, string address) => Assert.Equal(address, MapOf(role, 0).Full.Href);

    [Fact]
    public async Task The_numbers_under_the_small_map_are_the_dots_on_it()
    {
        var w = await SetUpWorldAsync(fixHours: 48, respondHours: 4);
        await AssignedJobAsync(w);
        await AssignedJobAsync(w, lat: 32.5571m, title: "Second pothole near the school");
        Clock.Advance(TimeSpan.FromHours(49));

        var map = (await ViewAsync(w.Manager.Id, Statuses.AppUserRole.Manager)).Map;

        Assert.True(map.Figures.InProgress >= 2 && map.Figures.OverdueJobs >= 2);
        Assert.Equal(map.Figures.Waiting, map.Dots.Count(d => d.Status == "waiting"));
        Assert.Equal(0, map.NotDrawn);
        Assert.Equal(1, (map with { Figures = map.Figures with { Waiting = map.Figures.Waiting + 1 } }).NotDrawn);
        Assert.Equal(map.Figures.InProgress, map.Dots.Count(d => d.Status == "progress"));
        Assert.Equal(map.Figures.OverdueJobs, map.Dots.Count(d => d.Late && d.Status != "waiting"));
    }

    [Fact]
    public async Task A_supervisor_gets_only_the_vehicles_of_their_department()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db =>
        {
            var other = new Department { MunicipalityId = w.City.Id, Name = "Parks of the test" };
            db.Vehicles.Add(new Vehicle { DepartmentId = w.Department.Id, Plate = $"DV-{w.City.Id}-1", Kind = Statuses.VehicleKind.Patch });
            db.Vehicles.Add(new Vehicle { Department = other, Plate = $"DV-{w.City.Id}-2", Kind = Statuses.VehicleKind.Van, OutOfWorkAt = Clock.GetUtcNow().UtcDateTime, OutOfWorkReason = "Broken gearbox" });
        });

        var manager = (await ViewAsync(w.Manager.Id, Statuses.AppUserRole.Manager)).Vehicles!;
        var supervisor = (await ViewAsync(w.Supervisor.Id, Statuses.AppUserRole.Supervisor)).Vehicles!;

        Assert.Equal($"DV-{w.City.Id}-2", manager.Vehicles.Items[0].Plate);   // the one out of work comes first
        Assert.Equal(1, manager.OutOfWork);
        Assert.Equal(manager.Total - 1, supervisor.Total);
        Assert.Equal(0, supervisor.OutOfWork);
    }
}
