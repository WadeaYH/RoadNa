using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Fleet;

/// <summary>
/// Every change to a vehicle itself: adding it, its plate, kind and department, and whether it works. Which crew has it is
/// changed in ICrewAdminService. Only the city manager and the super admin may do any of it. The rules are checked here
/// again, under the same lock as the crew changes, and every change is written to crew_history.
/// </summary>
public interface IVehicleAdminService
{
    Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId);
    /// <summary>The version is the one the page showed (see ICrewAdminRepository.VehicleVersionAsync).</summary>
    Task<Result> EditAsync(int actorId, int vehicleId, int version, string plate, string kind, int departmentId);
    /// <summary>The vehicle stays with its crew, but does not count as working until it is fixed.</summary>
    Task<Result> SetOutOfWorkAsync(int actorId, int vehicleId, int version, string reason);
    Task<Result> SetFixedAsync(int actorId, int vehicleId, int version);
}

public sealed class VehicleAdminService(
    IVehicleRepository vehicles,
    ICrewAdminRepository data,
    IRepository<TeamMember> teamMembers,
    IRepository<Department> departments,
    ICrewChanges changes,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVehicleAdminService
{
    public const int MaxReason = 200;

    public Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId) => changes.InCityAsync(actorId, Result<int>.Fail, async actor =>
    {
        if (!actor.Everything) return Result<int>.Fail(CrewChanges.ManagerOnly);
        plate = Clean(plate);
        if (await CheckAsync(actor, plate, kind, departmentId, null) is string error) return Result<int>.Fail(error);

        var vehicle = new Vehicle { DepartmentId = departmentId, Plate = plate, Kind = kind };
        vehicles.Add(vehicle);
        await unitOfWork.SaveChangesAsync();   // the history row needs the vehicle's number; the transaction keeps the two saves together
        changes.Write(actor, Statuses.CrewChange.VehicleAdded, vehicleId: vehicle.Id, newValue: plate);
        await unitOfWork.SaveChangesAsync();
        return Result<int>.Ok(vehicle.Id);
    });

    public Task<Result> EditAsync(int actorId, int vehicleId, int version, string plate, string kind, int departmentId) => ChangeAsync(actorId, vehicleId, version, async (actor, seen, vehicle) =>
    {
        plate = Clean(plate);
        if (await CheckAsync(actor, plate, kind, departmentId, vehicle.Id) is string error) return Result.Fail(error);
        if (departmentId != vehicle.DepartmentId && seen.Team is not null)
            return Result.Fail($"{seen.Team} has this vehicle. Take it off the crew first, then change its department.");

        var (oldPlate, oldName) = (vehicle.Plate, Name(vehicle));
        if (plate != vehicle.Plate)
        {
            changes.Write(actor, Statuses.CrewChange.PlateChanged, seen.TeamId, vehicleId: vehicle.Id, oldValue: vehicle.Plate, newValue: plate);
            vehicle.Plate = plate;
        }
        if (kind != vehicle.Kind)
        {
            changes.Write(actor, Statuses.CrewChange.KindChanged, seen.TeamId, vehicleId: vehicle.Id, oldValue: CrewText.Vehicle(vehicle.Kind).Name, newValue: CrewText.Vehicle(kind).Name);
            vehicle.Kind = kind;
        }
        if (departmentId != vehicle.DepartmentId)
        {
            changes.Write(actor, Statuses.CrewChange.DepartmentChanged, vehicleId: vehicle.Id, oldValue: seen.Department, newValue: (await departments.FindAsync(departmentId))!.Name);
            vehicle.DepartmentId = departmentId;
        }
        if (oldPlate != vehicle.Plate || oldName != Name(vehicle)) await TellCrewAsync(actor, seen, $"The vehicle of {seen.Team} is now the {Name(vehicle)} {vehicle.Plate}.");
        return Result.Ok();
    });

    public Task<Result> SetOutOfWorkAsync(int actorId, int vehicleId, int version, string reason) => ChangeAsync(actorId, vehicleId, version, async (actor, seen, vehicle) =>
    {
        if (vehicle.OutOfWorkAt is not null) return Result.Fail("This vehicle is already out of work.");
        reason = (reason ?? "").Trim();
        if (reason.Length is < 3 or > MaxReason) return Result.Fail($"Write why it cannot work (3 to {MaxReason} characters).");

        vehicle.OutOfWorkAt = clock.GetUtcNow().UtcDateTime;
        vehicle.OutOfWorkReason = reason;
        changes.Write(actor, Statuses.CrewChange.OutOfWork, seen.TeamId, vehicleId: vehicle.Id, newValue: reason);
        await TellCrewAsync(actor, seen, $"The {Name(vehicle)} {vehicle.Plate} of {seen.Team} is out of work: {reason}");
        return Result.Ok();
    });

    public Task<Result> SetFixedAsync(int actorId, int vehicleId, int version) => ChangeAsync(actorId, vehicleId, version, async (actor, seen, vehicle) =>
    {
        if (vehicle.OutOfWorkAt is null) return Result.Fail("This vehicle works already.");
        changes.Write(actor, Statuses.CrewChange.Fixed, seen.TeamId, vehicleId: vehicle.Id, oldValue: vehicle.OutOfWorkReason);
        vehicle.OutOfWorkAt = null;
        vehicle.OutOfWorkReason = null;
        await TellCrewAsync(actor, seen, $"The {Name(vehicle)} {vehicle.Plate} of {seen.Team} works again.");
        return Result.Ok();
    });

    // What every change to an existing vehicle starts and ends with.
    private Task<Result> ChangeAsync(int actorId, int vehicleId, int version, Func<CrewActor, VehicleData, Vehicle, Task<Result>> change) => changes.InCityAsync(actorId, Result.Fail, async actor =>
    {
        if (!actor.Everything) return Result.Fail(CrewChanges.ManagerOnly);
        if (await vehicles.FindInCityAsync(actor.CityId, vehicleId) is not { } seen || await vehicles.FindAsync(vehicleId) is not { } vehicle) return Result.Fail("Vehicle not found.");
        if (await data.VehicleVersionAsync(vehicleId) != version) return Result.Fail(CrewChanges.Stale);
        var result = await change(actor, seen, vehicle);
        if (result.Succeeded) await unitOfWork.SaveChangesAsync();
        return result;
    });

    private async Task<string?> CheckAsync(CrewActor actor, string plate, string kind, int departmentId, int? vehicleId)
    {
        if (!Statuses.VehicleKind.All.Contains(kind)) return "Choose what kind of vehicle it is.";
        if (plate.Length is < 3 or > 20) return "The plate is 3 to 20 characters.";
        if ((await departments.FindAsync(departmentId))?.MunicipalityId != actor.CityId) return "Choose a department of this city.";
        // Unique in the whole country, so every city is looked at (the filter would hide other cities' vehicles).
        return await vehicles.AnyPlateAsync(plate, vehicleId) ? CrewChanges.PlateTaken : null;
    }

    private static string Clean(string? plate) => (plate ?? "").Trim().ToUpperInvariant();

    private static string Name(Vehicle vehicle) => CrewText.Vehicle(vehicle.Kind).Name.ToLowerInvariant();

    // The crew that has it, its leader and its supervisor. A free vehicle touches nobody.
    private async Task TellCrewAsync(CrewActor actor, VehicleData seen, string body)
    {
        if (seen is not { TeamId: int team, LeaderId: int leader, SupervisorId: int supervisor }) return;
        var members = await teamMembers.ListAsync(m => m.TeamId == team);
        changes.Tell(actor, body, members.Select(m => m.UserId).Append(leader).Append(supervisor));
    }
}
