using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Adding and changing vehicles, taking them out of work, and who sees them.</summary>
public class VehicleServiceTests : ServiceTest
{
    private IVehicleAdminService Vehicles => Get<IVehicleAdminService>();
    private IVehicleBoardService Board => Get<IVehicleBoardService>();

    private Task<int> VersionAsync(int vehicleId) => Get<ICrewAdminRepository>().VehicleVersionAsync(vehicleId);

    private async Task<int> AddAsync(World w, string plate, string kind = Statuses.VehicleKind.Patch, int? departmentId = null)
    {
        var added = await Vehicles.CreateAsync(w.Manager.Id, plate, kind, departmentId ?? w.Department.Id, TestPhoto.Files());
        Assert.True(added.Succeeded, added.Error);
        return added.Value;
    }

    private async Task<Result> GiveAsync(World w, int? vehicleId, int? teamId = null)
    {
        var team = teamId ?? w.Team.Id;
        return await Get<ICrewAdminService>().SetVehicleAsync(w.Manager.Id, team, (await Get<ICrewAdminRepository>().VersionsAsync([team]))[team], vehicleId);
    }

    private async Task<Result> BreakAsync(World w, int vehicleId, string reason = "The gearbox is broken") =>
        await Vehicles.SetOutOfWorkAsync(w.Manager.Id, vehicleId, await VersionAsync(vehicleId), reason);

    private Task<Vehicle> RowAsync(int id) => Fresh().Vehicles.SingleAsync(v => v.Id == id);

    private Task<List<string>> HistoryAsync(int vehicleId) =>
        Fresh().CrewHistory.Where(h => h.VehicleId == vehicleId).OrderBy(h => h.Id).Select(h => h.What).ToListAsync();

    [Fact]
    public async Task Only_the_manager_changes_vehicles()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w, "24-90001");
        var version = await VersionAsync(id);

        foreach (var person in new[] { w.Supervisor, w.Reviewer, w.Leader, w.Member })
        {
            Assert.False((await Vehicles.CreateAsync(person.Id, "24-90002", Statuses.VehicleKind.Van, w.Department.Id, TestPhoto.Files())).Succeeded);
            Assert.False((await Vehicles.EditAsync(person.Id, id, version, "24-90003", Statuses.VehicleKind.Van, w.Department.Id)).Succeeded);
            Assert.False((await Vehicles.SetOutOfWorkAsync(person.Id, id, version, "It is broken")).Succeeded);
            Assert.False((await Vehicles.SetFixedAsync(person.Id, id, version)).Succeeded);
        }
        Assert.Equal("24-90001", (await RowAsync(id)).Plate);
        Assert.Equal([Statuses.CrewChange.VehicleAdded], await HistoryAsync(id));
    }

    [Fact]
    public async Task A_plate_is_unique_in_the_whole_country_and_a_change_is_written()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var id = await AddAsync(w, "24-90001");
        await AddAsync(other, "24-90002");
        async Task<Result> EditAsync(string plate, string kind, int? department = null) =>
            await Vehicles.EditAsync(w.Manager.Id, id, await VersionAsync(id), plate, kind, department ?? w.Department.Id);

        Assert.Equal(CrewChanges.PlateTaken, (await EditAsync("24-90002", Statuses.VehicleKind.Patch)).Error);
        Assert.Equal(CrewChanges.PlateTaken, (await EditAsync("2490002", Statuses.VehicleKind.Patch)).Error);      // dashes and spaces do not make another plate
        Assert.Equal(CrewChanges.PlateTaken, (await EditAsync("24 900-02", Statuses.VehicleKind.Patch)).Error);
        Assert.False((await EditAsync("24", Statuses.VehicleKind.Patch)).Succeeded);
        Assert.False((await EditAsync("24-90001", "rocket")).Succeeded);
        Assert.False((await EditAsync("24-90001", Statuses.VehicleKind.Patch, other.Department.Id)).Succeeded);   // another city's department
        Assert.False((await Vehicles.EditAsync(other.Manager.Id, id, await VersionAsync(id), "24-90009", Statuses.VehicleKind.Patch, other.Department.Id)).Succeeded);

        Assert.True((await EditAsync("24-90001", Statuses.VehicleKind.Patch)).Succeeded);                          // nothing changed, nothing written
        Assert.True((await EditAsync(" 24-90003 ", Statuses.VehicleKind.Van)).Succeeded);

        Assert.Equal(("24-90003", Statuses.VehicleKind.Van), ((await RowAsync(id)).Plate, (await RowAsync(id)).Kind));
        Assert.Equal([Statuses.CrewChange.VehicleAdded, Statuses.CrewChange.PlateChanged, Statuses.CrewChange.KindChanged], await HistoryAsync(id));

        Assert.True((await EditAsync("2490003", Statuses.VehicleKind.Van)).Succeeded);   // its own plate, saved the way it is written now
        Assert.Equal("2490003", (await RowAsync(id)).Plate);
    }

    [Fact]
    public async Task A_vehicle_with_a_crew_cannot_change_department()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        var id = await AddAsync(w, "24-90001");
        Assert.True((await GiveAsync(w, id)).Succeeded);
        async Task<Result> MoveAsync() => await Vehicles.EditAsync(w.Manager.Id, id, await VersionAsync(id), "24-90001", Statuses.VehicleKind.Patch, parks.Id);

        var refused = await MoveAsync();
        Assert.Contains(w.Team.Name, refused.Error);
        Assert.Equal(w.Department.Id, (await RowAsync(id)).DepartmentId);

        Assert.True((await GiveAsync(w, null)).Succeeded);
        Assert.True((await MoveAsync()).Succeeded);
        Assert.Equal(parks.Id, (await RowAsync(id)).DepartmentId);
        Assert.False((await GiveAsync(w, id)).Succeeded);   // it belongs to the other department now
    }

    [Fact]
    public async Task Out_of_work_needs_a_reason_and_the_vehicle_stays_with_its_crew()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w, "24-90001");
        await GiveAsync(w, id);

        Assert.False((await BreakAsync(w, id, "  ")).Succeeded);
        Assert.False((await BreakAsync(w, id, new string('x', 201))).Succeeded);
        Assert.False((await Vehicles.SetFixedAsync(w.Manager.Id, id, await VersionAsync(id))).Succeeded);   // it works
        Assert.True((await BreakAsync(w, id)).Succeeded);
        Assert.False((await BreakAsync(w, id)).Succeeded);                                                  // already out of work

        var row = await RowAsync(id);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime, row.OutOfWorkAt);
        Assert.Equal("The gearbox is broken", row.OutOfWorkReason);
        Assert.Equal(id, (await Fresh().Teams.SingleAsync(t => t.Id == w.Team.Id)).VehicleId);
        foreach (var person in new[] { w.Member, w.Leader, w.Supervisor })
            Assert.Equal(1, await Fresh().Notifications.CountAsync(n => n.UserId == person.Id && n.Body.Contains("out of work: The gearbox is broken")));

        Assert.True((await Vehicles.SetFixedAsync(w.Manager.Id, id, await VersionAsync(id))).Succeeded);
        row = await RowAsync(id);
        Assert.Null(row.OutOfWorkAt);
        Assert.Null(row.OutOfWorkReason);
        Assert.Equal([Statuses.CrewChange.VehicleAdded, Statuses.CrewChange.VehicleGiven, Statuses.CrewChange.OutOfWork, Statuses.CrewChange.Fixed], await HistoryAsync(id));
    }

    [Fact]
    public async Task Another_vehicle_replaces_a_broken_one_which_is_free_once_it_is_fixed()
    {
        var w = await SetUpWorldAsync();
        var broken = await AddAsync(w, "24-90001");
        var spare = await AddAsync(w, "24-90002");
        await GiveAsync(w, broken);
        await BreakAsync(w, broken);

        var waiting = Assert.Single((await Board.GetVehicleAsync(w.Manager.Id, spare, 1))!.Crews);
        Assert.True(waiting.HasBrokenVehicle);
        Assert.True((await GiveAsync(w, spare)).Succeeded);

        Assert.NotNull((await RowAsync(broken)).OutOfWorkAt);                                       // it left the crew, and is still broken
        Assert.Null((await Board.GetVehicleAsync(w.Manager.Id, broken, 1))!.Vehicle.TeamId);
        Assert.Empty((await Board.GetVehicleAsync(w.Manager.Id, broken, 1))!.Crews);
        Assert.False((await GiveAsync(w, broken)).Succeeded);

        Assert.True((await Vehicles.SetFixedAsync(w.Manager.Id, broken, await VersionAsync(broken))).Succeeded);
        Assert.True((await GiveAsync(w, broken)).Succeeded);
    }

    [Fact]
    public async Task The_second_of_two_people_who_save_at_once_is_told()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w, "24-90001");
        var seen = await VersionAsync(id);

        Assert.True((await Vehicles.SetOutOfWorkAsync(w.Manager.Id, id, seen, "The gearbox is broken")).Succeeded);
        Assert.Equal(CrewChanges.Stale, (await Vehicles.EditAsync(w.Manager.Id, id, seen, "24-90009", Statuses.VehicleKind.Van, w.Department.Id)).Error);
        Assert.Equal("24-90001", (await RowAsync(id)).Plate);

        // A vehicle that breaks while a crew page is open: that page is old too.
        var other = await AddAsync(w, "24-90002");
        await GiveAsync(w, other);
        var crewSeen = (await Get<ICrewAdminRepository>().VersionsAsync([w.Team.Id]))[w.Team.Id];
        await BreakAsync(w, other);
        Assert.Equal(CrewChanges.Stale, (await Get<ICrewAdminService>().SetVehicleAsync(w.Manager.Id, w.Team.Id, crewSeen, null)).Error);
    }

    [Fact]
    public async Task A_supervisor_looks_at_their_departments_vehicles_and_a_reviewer_at_none()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        var roads = await AddAsync(w, "24-90001");
        var garden = await AddAsync(w, "24-90002", Statuses.VehicleKind.Van, parks.Id);

        Assert.Equal(2, (await Board.GetListAsync(w.Manager.Id, null, null, 1))!.Total);
        var mine = (await Board.GetListAsync(w.Supervisor.Id, null, null, 1))!;
        Assert.False(mine.Everything);
        Assert.Equal([roads], mine.Vehicles.Items.Select(v => v.Id));
        Assert.NotNull(await Board.GetVehicleAsync(w.Supervisor.Id, roads, 1));
        Assert.Null(await Board.GetVehicleAsync(w.Supervisor.Id, garden, 1));
        Assert.Null(await Board.GetNewAsync(w.Supervisor.Id));
        Assert.Null(await Board.GetListAsync(w.Reviewer.Id, null, null, 1));
        Assert.Null(await Board.GetVehicleAsync(w.Reviewer.Id, roads, 1));
    }

    [Fact]
    public async Task The_list_is_searched_by_plate_kind_and_crew_and_filtered_by_state()
    {
        var w = await SetUpWorldAsync();
        var patch = await AddAsync(w, "24-90001");
        var van = await AddAsync(w, "24-90002", Statuses.VehicleKind.Van);
        await GiveAsync(w, patch);
        await BreakAsync(w, van);
        async Task<int[]> FindAsync(string? words, bool? works = null) => (await Board.GetListAsync(w.Manager.Id, words, works, 1))!.Vehicles.Items.Select(v => v.Id).ToArray();

        Assert.Equal([van, patch], await FindAsync(null));      // the broken one first
        Assert.Equal([patch], await FindAsync("2490001"));
        Assert.Equal([van], await FindAsync("van"));
        Assert.Equal([patch], await FindAsync(w.Team.Name));
        Assert.Equal([patch], await FindAsync(null, true));
        Assert.Equal([van], await FindAsync(null, false));
        var board = (await Board.GetListAsync(w.Manager.Id, null, null, 1))!;
        Assert.Equal(1, board.OutOfWork);
        Assert.Equal([(Statuses.VehicleKind.Patch, 1, 1), (Statuses.VehicleKind.Van, 1, 0)], board.Kinds.Select(k => (k.Kind, k.Total, k.Working)).Order());
    }

    [Fact]
    public async Task A_crew_sees_its_vehicle_and_since_when_only_if_the_history_knows()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w, "24-90001");
        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).VehicleId = id);   // as the old data has it: no history row

        var mine = await Board.GetMineAsync(w.Member.Id, Statuses.AppUserRole.TeamMember);
        Assert.Equal("24-90001", mine.Crew!.VehiclePlate);
        Assert.Null(mine.Since);

        await GiveAsync(w, null);
        await GiveAsync(w, id);
        mine = await Board.GetMineAsync(w.Member.Id, Statuses.AppUserRole.TeamMember);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime, mine.Since);

        await BreakAsync(w, id);
        mine = await Board.GetMineAsync(w.Leader.Id, Statuses.AppUserRole.TeamLeader);
        Assert.Equal("The gearbox is broken", mine.Crew!.OutOfWorkReason);
        var free = await AddUserAsync(w.City, Statuses.AppUserRole.TeamMember);
        Assert.Null((await Board.GetMineAsync(free.Id, Statuses.AppUserRole.TeamMember)).Crew);
        Assert.Null((await Board.GetMineAsync(w.Manager.Id, Statuses.AppUserRole.Manager)).Crew);
    }

    [Fact]
    public async Task A_crew_without_a_working_vehicle_is_marked_but_still_gets_jobs()
    {
        var w = await SetUpWorldAsync();
        async Task<(bool Review, string? Map)> NoteAsync() => (
            (await Get<IReviewBoardService>().GetAsync()).Teams.Single(t => t.Id == w.Team.Id).HasWorkingVehicle,
            (await Get<ILiveMapService>().GetAsync(w.Manager.Id, w.City.Id)).Crews.Single(c => c.Id == w.Team.Id).VehicleNote);

        Assert.Equal((false, CrewRules.NoVehicleLabel), await NoteAsync());
        var id = await AddAsync(w, "24-90001");
        await GiveAsync(w, id);
        Assert.Equal((true, null), await NoteAsync());
        await BreakAsync(w, id);
        Assert.Equal((false, CrewRules.NoVehicleLabel), await NoteAsync());

        var (_, order) = await AssignedJobAsync(w);
        Assert.Equal(w.Team.Id, (await Fresh().WorkOrders.SingleAsync(o => o.Id == order)).TeamId);
    }
}
