using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Fleet;

/// <summary>How many vehicles of one kind there are, and how many of them work.</summary>
public sealed record KindCount(string Kind, int Total, int Working);

/// <summary>One page of the vehicles this person may see. The counts are of all of them, whatever the search shows.</summary>
public sealed record VehiclesBoard(Paged<VehicleData> Vehicles, bool Everything, int Total, int OutOfWork, IReadOnlyList<KindCount> Kinds);

/// <summary>A crew that could take the vehicle: it has none, or its own is out of work.</summary>
public sealed record CrewChoice(int Id, string Name, int Version, bool HasBrokenVehicle);

public sealed record VehicleSheet(
    VehicleData Vehicle, bool Everything, bool CanOpenCrew, int Version, DateTime? WithCrewSince, Paged<CrewHistoryLine> History,
    IReadOnlyList<DepartmentChoice> Departments, IReadOnlyList<CrewChoice> Crews, IReadOnlyList<VehiclePicture> Pictures);

/// <summary>A crew without a working vehicle. <see cref="Kind"/>: the kind of vehicle its department uses.</summary>
public sealed record CrewInNeed(string Name, string Department, string Kind, bool HasBrokenVehicle);

/// <summary>What the form for a new vehicle knows: where it can go, and which crews wait for one ("Who needs it").</summary>
public sealed record NewVehicle(IReadOnlyList<DepartmentChoice> Departments, IReadOnlyList<CrewInNeed> Waiting);

/// <summary>The vehicle of the signed-in person's crew. No crew: only <see cref="Crew"/> is null. <see cref="Since"/> is
/// null when the history does not know when the crew got it.</summary>
public sealed record MyVehicle(CrewView? Crew, DateTime? Since, IReadOnlyList<VehiclePicture> Pictures);

/// <summary>What the vehicle pages show. The city manager and the super admin see the whole city's, a supervisor only their
/// department's, a reviewer none; a crew sees its own vehicle on "My vehicle".</summary>
public interface IVehicleBoardService
{
    /// <param name="words">Looked for in the plate, the kind, the crew and the department.</param>
    /// <param name="works">Only the working ones, only the ones out of work, or (null) all.</param>
    Task<VehiclesBoard?> GetListAsync(int actorId, string? words, bool? works, int page);
    /// <summary>Null when there is no such vehicle for this person.</summary>
    Task<VehicleSheet?> GetVehicleAsync(int actorId, int vehicleId, int historyPage);
    /// <summary>Null for someone who may not add a vehicle.</summary>
    Task<NewVehicle?> GetNewAsync(int actorId);
    Task<MyVehicle> GetMineAsync(int userId, string? role);
}

public sealed class VehicleBoardService(
    IVehicleRepository vehicles,
    ICrewAdminRepository data,
    IRepository<Department> departments,
    ICrewChanges changes,
    ICrewService crews) : IVehicleBoardService
{
    private const int HistoryRows = 10;

    public async Task<VehiclesBoard?> GetListAsync(int actorId, string? words, bool? works, int page)
    {
        if (await changes.WhoAsync(actorId) is not { } me) return null;
        var all = await vehicles.ListForCityAsync(me.CityId);
        if (!me.Everything)
        {
            var mine = await vehicles.DepartmentsOfSupervisorAsync(me.Id);
            all = all.Where(v => mine.Contains(v.DepartmentId)).ToList();
        }
        var found = all.Where(v => works is null || v.OutOfWorkAt is null == works)
            // "2461873" finds 24-61873 too, as in the search at the top
            .Where(v => words is null || NameSearch.Matches(words, v.Plate, v.Plate.Replace("-", ""), CrewText.Vehicle(v.Kind).Name, v.Team, v.Department)).ToList();
        var kinds = all.GroupBy(v => v.Kind).Select(g => new KindCount(g.Key, g.Count(), g.Count(v => v.OutOfWorkAt is null)))
            .OrderBy(k => Array.IndexOf(Statuses.VehicleKind.All, k.Kind)).ToList();
        return new VehiclesBoard(Paging.Of(found, page, Paging.Cards), me.Everything, all.Count, all.Count(v => v.OutOfWorkAt is not null), kinds);
    }

    public async Task<VehicleSheet?> GetVehicleAsync(int actorId, int vehicleId, int historyPage)
    {
        if (await changes.WhoAsync(actorId) is not { } me) return null;
        if (await vehicles.FindInCityAsync(me.CityId, vehicleId) is not { } vehicle || !await SeesAsync(me, vehicle.DepartmentId)) return null;
        var canGive = me.Everything && vehicle.TeamId is null && vehicle.OutOfWorkAt is null;
        return new VehicleSheet(
            vehicle, me.Everything, me.Everything || vehicle.SupervisorId == me.Id, await data.VehicleVersionAsync(vehicleId),
            vehicle.TeamId is int team ? await data.VehicleGivenAtAsync(team, vehicleId) : null,
            await data.PageVehicleHistoryAsync(vehicleId, historyPage, HistoryRows),
            me.Everything ? await DepartmentsAsync(me.CityId) : [],
            canGive ? await WaitingCrewsAsync(me.CityId, vehicle.DepartmentId) : [],
            await vehicles.ListPicturesAsync(vehicleId));
    }

    public async Task<NewVehicle?> GetNewAsync(int actorId)
    {
        if (await changes.WhoAsync(actorId) is not { Everything: true } me) return null;
        var departments = await DepartmentsAsync(me.CityId);
        var names = departments.ToDictionary(d => d.Id, d => d.Name);
        var waiting = (await data.ListAsync(me.CityId)).Where(c => !c.HasWorkingVehicle && names.ContainsKey(c.DepartmentId))
            .Select(c => new CrewInNeed(c.Name, names[c.DepartmentId], LiveMapService.DefaultVehicle(LiveMapService.KindOf(names[c.DepartmentId])), c.VehicleId is not null));
        return new NewVehicle(departments, waiting.OrderBy(c => c.Name).ToList());
    }

    public async Task<MyVehicle> GetMineAsync(int userId, string? role)
    {
        var crew = CrewService.IsCrew(role) ? (await crews.GetCrewsAsync(userId, role, null)).FirstOrDefault() : null;
        return new MyVehicle(crew, crew?.VehicleId is int vehicle ? await data.VehicleGivenAtAsync(crew.TeamId, vehicle) : null,
            crew?.VehicleId is int mine ? await vehicles.ListPicturesAsync(mine) : []);
    }

    private async Task<bool> SeesAsync(CrewActor me, int departmentId) =>
        me.Everything || (await vehicles.DepartmentsOfSupervisorAsync(me.Id)).Contains(departmentId);

    private async Task<List<DepartmentChoice>> DepartmentsAsync(int cityId) =>
        (await departments.ListAsync(d => d.MunicipalityId == cityId)).OrderBy(d => d.Name).Select(d => new DepartmentChoice(d.Id, d.Name)).ToList();

    private async Task<List<CrewChoice>> WaitingCrewsAsync(int cityId, int departmentId)
    {
        var waiting = (await data.ListAsync(cityId)).Where(c => c.DepartmentId == departmentId && !c.HasWorkingVehicle).ToList();
        var versions = await data.VersionsAsync(waiting.Select(c => c.Id).ToList());
        return waiting.Select(c => new CrewChoice(c.Id, c.Name, versions[c.Id], c.VehicleId is not null)).ToList();
    }
}
