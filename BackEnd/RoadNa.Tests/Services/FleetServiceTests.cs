using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.Work;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Services;

public class FleetServiceTests : ServiceTest
{
    [Fact]
    public async Task A_vehicle_is_added_by_the_manager_with_a_clean_unique_plate()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var fleet = Get<IFleetService>();

        Assert.False((await fleet.AddVehicleAsync(w.Reviewer.Id, w.Department.Id, "12-3456", Statuses.VehicleKind.Patch)).Succeeded);
        Assert.False((await fleet.AddVehicleAsync(other.Manager.Id, w.Department.Id, "12-3456", Statuses.VehicleKind.Patch)).Succeeded); // not their city
        Assert.False((await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, "12-3456", "rocket")).Succeeded);
        var added = await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, " 12-3456 ", Statuses.VehicleKind.Patch);

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal("12-3456", added.Value.Plate);
        Assert.False((await fleet.AddVehicleAsync(other.Manager.Id, other.Department.Id, "12-3456", Statuses.VehicleKind.Van)).Succeeded); // the plate is unique everywhere
    }

    // The crew page sends the number of the crew's newest change with every save.
    private async Task<Result> GiveAsync(int actorId, int teamId, int? vehicleId) =>
        await Get<ICrewAdminService>().SetVehicleAsync(actorId, teamId, (await Get<ICrewAdminRepository>().VersionsAsync([teamId]))[teamId], vehicleId);

    [Fact]
    public async Task A_vehicle_belongs_to_one_crew_of_its_own_department()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        var leader2 = await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader);
        var team2 = await AddTeamAsync(w.Department, leader2, w.Supervisor, "Second crew");
        var fleet = Get<IFleetService>();
        var truck = (await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, "11-1111", Statuses.VehicleKind.Bucket)).Value;
        var parkTruck = (await fleet.AddVehicleAsync(w.Manager.Id, parks.Id, "22-2222", Statuses.VehicleKind.Van)).Value;

        Assert.False((await GiveAsync(w.Reviewer.Id, w.Team.Id, truck.Id)).Succeeded);
        Assert.False((await GiveAsync(w.Manager.Id, w.Team.Id, parkTruck.Id)).Succeeded); // another department's vehicle
        Assert.True((await GiveAsync(w.Manager.Id, w.Team.Id, truck.Id)).Succeeded);
        Assert.False((await GiveAsync(w.Manager.Id, team2.Id, truck.Id)).Succeeded);       // already with the first crew
        Assert.True((await GiveAsync(w.Manager.Id, w.Team.Id, null)).Succeeded);
        Assert.True((await GiveAsync(w.Manager.Id, team2.Id, truck.Id)).Succeeded);        // free again
    }

    [Fact]
    public async Task Only_the_crew_of_a_vehicle_sends_its_position_and_the_live_map_shows_the_latest()
    {
        var w = await SetUpWorldAsync();
        var fleet = Get<IFleetService>();
        var truck = (await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, "11-1111", Statuses.VehicleKind.Patch)).Value;
        var parked = (await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, "33-3333", Statuses.VehicleKind.Van)).Value;
        await GiveAsync(w.Manager.Id, w.Team.Id, truck.Id);

        Assert.False((await fleet.RecordPositionAsync(w.Resident.Id, truck.Id, 32.55m, 35.85m)).Succeeded);   // not in the crew
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, parked.Id, 32.55m, 35.85m)).Succeeded);    // not the crew's vehicle
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 48.0m, 2.3m)).Succeeded);        // not in Jordan
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 32.55m, 35.85m, heading: 400)).Succeeded);
        Assert.True((await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 32.5500m, 35.8500m, heading: 90, speedKmh: 30)).Succeeded);
        Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True((await fleet.RecordPositionAsync(w.Leader.Id, truck.Id, 32.5600m, 35.8600m, heading: 95, speedKmh: 35)).Succeeded);

        var live = await fleet.GetLiveAsync();

        var onTheMap = Assert.Single(live);                    // the parked truck has no point yet
        Assert.Equal("11-1111", onTheMap.Plate);
        Assert.Equal(32.56m, onTheMap.Lat);
        Assert.Equal(w.Team.Id, onTheMap.TeamId);
        Assert.Equal((short)35, onTheMap.SpeedKmh);
    }

    [Fact]
    public async Task The_trail_of_a_day_lists_its_points_in_order()
    {
        var w = await SetUpWorldAsync();
        var fleet = Get<IFleetService>();
        var truck = (await fleet.AddVehicleAsync(w.Manager.Id, w.Department.Id, "11-1111", Statuses.VehicleKind.Patch)).Value;
        await GiveAsync(w.Manager.Id, w.Team.Id, truck.Id);
        await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 32.55m, 35.85m);
        Clock.Advance(TimeSpan.FromMinutes(5));
        await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 32.56m, 35.86m);
        Clock.Advance(TimeSpan.FromDays(1));
        await fleet.RecordPositionAsync(w.Member.Id, truck.Id, 32.57m, 35.87m);

        var day = await fleet.GetTrailAsync(truck.Id, new DateOnly(2098, 3, 10));

        Assert.Equal([32.55m, 32.56m], day.Select(p => p.Lat));
        Assert.Single(await fleet.GetTrailAsync(truck.Id, new DateOnly(2098, 3, 11)));
    }
}
