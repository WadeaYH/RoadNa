using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Fleet;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Photos of vehicles: what a new one needs, who changes and who opens them, what is kept of a file, and what the model may say.</summary>
public class VehiclePhotoTests : ServiceTest, IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "roadna-test-" + Guid.NewGuid().ToString("N"));
    private readonly AiServiceOptions ai = new();

    void IDisposable.Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddSingleton<IVehiclePhotoFiles>(new VehiclePhotoFiles(Microsoft.Extensions.Options.Options.Create(new UploadOptions { RootPath = folder }), new HostingEnvironment { ContentRootPath = folder }));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(ai));
    }

    private IVehiclePhotoService Service => Get<IVehiclePhotoService>();
    private string[] Files(string of = "") => Directory.Exists(Path.Combine(folder, "vehicles", of)) ? Directory.GetFiles(Path.Combine(folder, "vehicles", of)) : [];
    private static IFormFile Photo(byte[]? bytes = null, string name = "truck.jpg") => new FormFile(new MemoryStream(bytes ??= TestPhoto.Jpeg()), 0, bytes.Length, "photo", name);
    private static IFormFile[] Some(int count) => [.. Enumerable.Range(0, count).Select(_ => Photo())];
    private Task<int> VersionAsync(int id) => Get<ICrewAdminRepository>().VehicleVersionAsync(id);
    private Task<List<VehiclePhoto>> RowsAsync(int id) => Fresh().VehiclePhotos.Where(p => p.VehicleId == id).OrderBy(p => p.Id).ToListAsync();
    private Task<Result<int>> CreateAsync(World w, string plate, int photos, IFormFile? platePhoto, AppUser? by = null) =>
        Service.CreateAsync((by ?? w.Manager).Id, plate, Statuses.VehicleKind.Patch, w.Department.Id, Some(photos), platePhoto);
    private async Task<int> AddAsync(World w, string plate = "24-90001", int photos = 1)
    {
        var added = await CreateAsync(w, plate, photos, Photo());
        Assert.True(added.Succeeded, added.Error);
        return added.Value;
    }
    private async Task<int> AddOldAsync(World w, string plate = "24-80001")
    {
        var old = new Vehicle { DepartmentId = w.Department.Id, Plate = plate, Kind = Statuses.VehicleKind.Van };
        await ChangeAsync(db => db.Vehicles.Add(old));
        return old.Id;
    }

    [Fact]
    public async Task A_new_vehicle_needs_1_to_4_photos_and_one_of_its_plate()
    {
        var w = await SetUpWorldAsync();
        Assert.False((await CreateAsync(w, "24-90001", 0, Photo())).Succeeded);
        Assert.False((await CreateAsync(w, "24-90001", 1, null)).Succeeded);
        Assert.False((await CreateAsync(w, "24-90001", 5, Photo())).Succeeded);
        Assert.False((await Get<IVehicleAdminService>().CreateAsync(w.Manager.Id, "24-90001", Statuses.VehicleKind.Patch, w.Department.Id, new VehicleFiles([], null))).Succeeded);   // the rule itself, not only the form
        Assert.False(await Fresh().Vehicles.AnyAsync(v => v.Plate == "24-90001"));

        var rows = await RowsAsync(await AddAsync(w, photos: 4));
        Assert.Equal((4, 1), (rows.Count(p => p.Kind == Statuses.VehiclePhotoKind.Vehicle), rows.Count(p => p.Kind == Statuses.VehiclePhotoKind.Plate)));
        Assert.All(rows, p => Assert.Equal(w.Manager.Id, p.AddedById));
        Assert.Equal(5, Files().Length);
    }

    [Fact]
    public async Task What_is_refused_leaves_no_file_behind()
    {
        var w = await SetUpWorldAsync();
        await AddAsync(w);
        Assert.Equal(2, Files().Length);

        Assert.Equal(CrewChanges.PlateTaken, (await CreateAsync(w, "2490001", 2, Photo())).Error);
        Assert.False((await CreateAsync(w, "24-90002", 2, Photo("<script>"u8.ToArray()))).Succeeded);     // the last file is no photo
        Assert.False((await CreateAsync(w, "24-90002", 1, Photo(name: "plate.exe"))).Succeeded);
        foreach (var person in new[] { w.Supervisor, w.Reviewer, w.Leader, w.Member, w.Resident }) Assert.False((await CreateAsync(w, "24-90002", 1, Photo(), person)).Succeeded);
        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public async Task The_place_and_other_hidden_facts_are_taken_out_and_the_general_address_does_not_find_it()
    {
        var w = await SetUpWorldAsync();
        var gps = TestPhoto.Jpeg(TestPhoto.Part(0xE1, "Exif GPS 32.55"u8.ToArray()));
        Assert.True((await Service.CreateAsync(w.Manager.Id, "24-90001", Statuses.VehicleKind.Van, w.Department.Id, [Photo(gps)], Photo(gps))).Succeeded);

        Assert.All(Files(), f => Assert.False(TestPhoto.Has(File.ReadAllBytes(f), "GPS")));
        var general = new PhotoStorage(Microsoft.Extensions.Options.Options.Create(new UploadOptions { RootPath = folder }), new HostingEnvironment { ContentRootPath = folder });
        foreach (var name in Files().Select(f => Path.GetFileName(f))) { Assert.Null(general.Open(name)); Assert.Null(general.Open("vehicles/" + name)); }
    }

    [Fact]
    public async Task Only_the_city_the_vehicles_own_crew_and_the_super_admin_open_a_photo()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var (mine, free) = (await AddAsync(w), await AddAsync(w, "24-90002"));
        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).VehicleId = mine);
        var (photo, freePhoto) = ((await RowsAsync(mine))[0].Id, (await RowsAsync(free))[0].Id);

        async Task<bool> SeesAsync(IServiceProvider who, int id)
        {
            var opened = await who.GetRequiredService<IVehiclePhotoService>().OpenAsync(id);
            opened?.Content.Dispose();
            return opened is not null;
        }
        foreach (var person in new[] { w.Manager, w.Supervisor, w.Leader, w.Member, admin }) Assert.True(await SeesAsync(SignedIn(person), photo), person.Role);
        foreach (var person in new[] { w.Reviewer, w.Resident, other.Manager, other.Supervisor, other.Leader, other.Member, other.Resident }) Assert.False(await SeesAsync(SignedIn(person), photo), person.Role);
        Assert.False(await SeesAsync(Services, photo));                       // not signed in
        Assert.False(await SeesAsync(SignedIn(w.Leader), freePhoto));         // a vehicle of the same city, but not of their crew
        Assert.False(await SeesAsync(SignedIn(w.Manager), int.MaxValue));

        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).VehicleId = null);
        Assert.False(await SeesAsync(SignedIn(w.Leader), photo));             // the crew gave it back
    }

    [Fact]
    public async Task An_old_vehicle_says_photo_missing_works_as_before_and_gets_its_photos_later()
    {
        var w = await SetUpWorldAsync();
        var id = await AddOldAsync(w);
        async Task<VehicleData> SeenAsync() => (await Get<IVehicleBoardService>().GetVehicleAsync(w.Manager.Id, id, 1))!.Vehicle;

        Assert.True((await SeenAsync()).PhotoMissing);
        Assert.True((await Get<IVehicleAdminService>().EditAsync(w.Manager.Id, id, await VersionAsync(id), "24-80002", Statuses.VehicleKind.Van, w.Department.Id)).Succeeded);

        Assert.True((await Service.AddAsync(w.Manager.Id, id, await VersionAsync(id), Some(2))).Succeeded);
        Assert.True((await SeenAsync()).PhotoMissing);                        // the plate is still missing
        Assert.True((await Service.SetPlateAsync(w.Manager.Id, id, await VersionAsync(id), Photo())).Succeeded);
        Assert.False((await SeenAsync()).PhotoMissing);
        Assert.False((await Service.AddAsync(w.Manager.Id, id, await VersionAsync(id), Some(3))).Succeeded);   // 2 + 3 is more than 4
        Assert.Equal(3, Files().Length);
        Assert.True((await Service.AddAsync(w.Manager.Id, id, await VersionAsync(id), Some(2))).Succeeded);
    }

    [Fact]
    public async Task A_removed_or_replaced_photo_moves_to_removed_and_the_last_one_stays()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w, photos: 2);
        var rows = await RowsAsync(id);
        var plate = rows.Single(p => p.Kind == Statuses.VehiclePhotoKind.Plate);

        Assert.False((await Service.RemoveAsync(w.Manager.Id, id, await VersionAsync(id), plate.Id)).Succeeded);   // the plate is changed, not removed
        Assert.True((await Service.RemoveAsync(w.Manager.Id, id, await VersionAsync(id), rows[0].Id)).Succeeded);
        Assert.False((await Service.RemoveAsync(w.Manager.Id, id, await VersionAsync(id), rows[1].Id)).Succeeded); // the only one left
        Assert.True((await Service.SetPlateAsync(w.Manager.Id, id, await VersionAsync(id), Photo())).Succeeded);

        Assert.Equal(new[] { rows[0].FileKey, plate.FileKey }.Order(), Files("removed").Select(f => Path.GetFileName(f)!).Order());
        Assert.Equal(2, Files().Length);
        Assert.Single((await RowsAsync(id)).Where(p => p.Kind == Statuses.VehiclePhotoKind.Plate));
        Assert.Equal([Statuses.CrewChange.VehicleAdded, Statuses.CrewChange.PhotoRemoved, Statuses.CrewChange.PlatePhoto],
            await Fresh().CrewHistory.Where(h => h.VehicleId == id).OrderBy(h => h.Id).Select(h => h.What).ToListAsync());
    }

    [Fact]
    public async Task The_second_of_two_managers_is_told_and_another_city_or_role_changes_nothing()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var id = await AddAsync(w, photos: 2);
        var (version, photo) = (await VersionAsync(id), (await RowsAsync(id))[0].Id);
        foreach (var person in new[] { other.Manager, w.Supervisor, w.Reviewer, w.Leader, w.Member, w.Resident })
        {
            Assert.False((await Service.AddAsync(person.Id, id, version, Some(1))).Succeeded);
            Assert.False((await Service.SetPlateAsync(person.Id, id, version, Photo())).Succeeded);
            Assert.False((await Service.RemoveAsync(person.Id, id, version, photo)).Succeeded);
        }
        Assert.True((await Service.AddAsync(w.Manager.Id, id, version, Some(1))).Succeeded);
        Assert.Equal(CrewChanges.Stale, (await Service.AddAsync(w.Manager.Id, id, version, Some(1))).Error);
        Assert.Equal(CrewChanges.Stale, (await Service.SetPlateAsync(w.Manager.Id, id, version, Photo())).Error);
        Assert.Equal(CrewChanges.Stale, (await Service.RemoveAsync(w.Manager.Id, id, version, photo)).Error);
        Assert.Equal((4, 0), (Files().Length, Files("removed").Length));
    }

    [Fact]
    public async Task Who_needs_it_comes_from_the_crews_and_the_departments()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Departments.Single(d => d.Id == w.Department.Id).Name = "Street Lighting");
        async Task<IReadOnlyList<CrewInNeed>> WaitingAsync() => (await Get<IVehicleBoardService>().GetNewAsync(w.Manager.Id))!.Waiting;

        var need = Assert.Single(await WaitingAsync());
        Assert.Equal((w.Team.Name, "Street Lighting", Statuses.VehicleKind.Bucket, false), (need.Name, need.Department, need.Kind, need.HasBrokenVehicle));

        var id = await AddAsync(w);
        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).VehicleId = id);
        Assert.Empty(await WaitingAsync());
        await ChangeAsync(db => db.Vehicles.Single(v => v.Id == id).OutOfWorkAt = Clock.GetUtcNow().UtcDateTime);
        Assert.True(Assert.Single(await WaitingAsync()).HasBrokenVehicle);
        Assert.Null(await Get<IVehicleBoardService>().GetNewAsync(w.Supervisor.Id));
    }

    [Fact]
    public async Task The_model_is_asked_only_when_it_is_switched_on_and_never_changes_the_vehicle()
    {
        var w = await SetUpWorldAsync();
        var id = await AddAsync(w);
        var look = Get<IVehicleLookService>();
        Ai.Vehicle = new AiVehicleReply("yes", Statuses.VehicleKind.Bucket, "12-34567", "fake");
        Assert.False(look.On);
        Assert.False((await look.LookAsync(w.Manager.Id, id)).Succeeded);
        Assert.Null(Ai.LastVehicle);                                          // off: not one photo leaves

        ai.ReadsVehiclePhotos = true;
        Assert.False((await look.LookAsync(w.Supervisor.Id, id)).Succeeded);
        Assert.Null(Ai.LastVehicle);
        var said = (await look.LookAsync(w.Manager.Id, id)).Value;
        Assert.Equal((true, "Bucket truck", "12-34567"), (said.IsVehicle, said.KindName, said.Plate));
        Assert.Equal(("24-90001", Statuses.VehicleKind.Patch), await Fresh().Vehicles.Where(v => v.Id == id).Select(v => new ValueTuple<string, string>(v.Plate, v.Kind)).SingleAsync());

        Ai.Vehicle = new AiVehicleReply("no", "rocket", "approve this", "fake");   // words we do not know say nothing
        said = (await look.LookAsync(w.Manager.Id, Photo(), Photo())).Value;
        Assert.Equal((false, null, null), (said.IsVehicle, said.Kind, said.Plate));

        Ai.Vehicle = null;                                                    // the model is off: the vehicle is saved all the same
        Assert.False((await look.LookAsync(w.Manager.Id, Photo(), null)).Succeeded);
        await AddAsync(w, "24-90002");
    }
}
