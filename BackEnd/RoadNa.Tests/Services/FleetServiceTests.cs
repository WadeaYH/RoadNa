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
        var fleet = Get<IVehicleAdminService>();

        Assert.False((await fleet.CreateAsync(w.Reviewer.Id, "12-3456", Statuses.VehicleKind.Patch, w.Department.Id, TestPhoto.Files())).Succeeded);
        Assert.False((await fleet.CreateAsync(other.Manager.Id, "12-3456", Statuses.VehicleKind.Patch, w.Department.Id, TestPhoto.Files())).Succeeded); // not their city
        Assert.False((await fleet.CreateAsync(w.Manager.Id, "12-3456", "rocket", w.Department.Id, TestPhoto.Files())).Succeeded);
        var added = await fleet.CreateAsync(w.Manager.Id, " 12-3456 ", Statuses.VehicleKind.Patch, w.Department.Id, TestPhoto.Files());

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal("12-3456", (await Get<IVehicleRepository>().FindAsync(added.Value))!.Plate);
        Assert.False((await fleet.CreateAsync(other.Manager.Id, "12-3456", Statuses.VehicleKind.Van, other.Department.Id, TestPhoto.Files())).Succeeded); // the plate is unique everywhere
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
        var truck = (await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "11-1111", Statuses.VehicleKind.Bucket, w.Department.Id, TestPhoto.Files())).Value;
        var parkTruck = (await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "22-2222", Statuses.VehicleKind.Van, parks.Id, TestPhoto.Files())).Value;

        Assert.False((await GiveAsync(w.Reviewer.Id, w.Team.Id, truck)).Succeeded);
        Assert.False((await GiveAsync(w.Manager.Id, w.Team.Id, parkTruck)).Succeeded); // another department's vehicle
        Assert.True((await GiveAsync(w.Manager.Id, w.Team.Id, truck)).Succeeded);
        Assert.False((await GiveAsync(w.Manager.Id, team2.Id, truck)).Succeeded);       // already with the first crew
        Assert.True((await GiveAsync(w.Manager.Id, w.Team.Id, null)).Succeeded);
        Assert.True((await GiveAsync(w.Manager.Id, team2.Id, truck)).Succeeded);        // free again
    }

    [Fact]
    public async Task Only_the_crew_of_a_vehicle_sends_its_position_and_the_live_map_shows_the_latest()
    {
        var w = await SetUpWorldAsync();
        var fleet = Get<IFleetService>();
        var truck = (await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "11-1111", Statuses.VehicleKind.Patch, w.Department.Id, TestPhoto.Files())).Value;
        var parked = (await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "33-3333", Statuses.VehicleKind.Van, w.Department.Id, TestPhoto.Files())).Value;
        await GiveAsync(w.Manager.Id, w.Team.Id, truck);

        Assert.False((await fleet.RecordPositionAsync(w.Resident.Id, truck, 32.55m, 35.85m)).Succeeded);   // not in the crew
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, parked, 32.55m, 35.85m)).Succeeded);    // not the crew's vehicle
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, truck, 48.0m, 2.3m)).Succeeded);        // not in Jordan
        Assert.False((await fleet.RecordPositionAsync(w.Member.Id, truck, 32.55m, 35.85m, heading: 400)).Succeeded);
        Assert.True((await fleet.RecordPositionAsync(w.Member.Id, truck, 32.5500m, 35.8500m, heading: 90, speedKmh: 30)).Succeeded);
        Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True((await fleet.RecordPositionAsync(w.Leader.Id, truck, 32.5600m, 35.8600m, heading: 95, speedKmh: 35)).Succeeded);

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
        var truck = (await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "11-1111", Statuses.VehicleKind.Patch, w.Department.Id, TestPhoto.Files())).Value;
        await GiveAsync(w.Manager.Id, w.Team.Id, truck);
        await fleet.RecordPositionAsync(w.Member.Id, truck, 32.55m, 35.85m);
        Clock.Advance(TimeSpan.FromMinutes(5));
        await fleet.RecordPositionAsync(w.Member.Id, truck, 32.56m, 35.86m);
        Clock.Advance(TimeSpan.FromDays(1));
        await fleet.RecordPositionAsync(w.Member.Id, truck, 32.57m, 35.87m);

        var day = await fleet.GetTrailAsync(truck, new DateOnly(2098, 3, 10));

        Assert.Equal([32.55m, 32.56m], day.Select(p => p.Lat));
        Assert.Single(await fleet.GetTrailAsync(truck, new DateOnly(2098, 3, 11)));
    }
}
