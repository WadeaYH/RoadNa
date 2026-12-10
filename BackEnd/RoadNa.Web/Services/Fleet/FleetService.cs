using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Fleet;

/// <summary>Crew vehicles and their GPS points, for the live map and for Replay.</summary>
public interface IFleetService
{
    Task<Result<Vehicle>> AddVehicleAsync(int managerId, int departmentId, string plate, string kind);
    /// <summary>Gives a vehicle to a crew of the same department, or takes it away (vehicleId = null).</summary>
    Task<Result> AssignToTeamAsync(int managerId, int teamId, int? vehicleId);
    /// <summary>A crew member sends the position of the crew's own vehicle.</summary>
    Task<Result> RecordPositionAsync(int personId, int vehicleId, decimal lat, decimal lng, int? heading = null, int? speedKmh = null);
    Task<List<LiveVehicle>> GetLiveAsync();
    /// <summary>A vehicle's day, from midnight to midnight (UTC).</summary>
    Task<List<VehiclePosition>> GetTrailAsync(int vehicleId, DateOnly day);
}

public sealed class FleetService(
    IVehicleRepository vehicles,
    ITeamRepository teams,
    IDepartmentRepository departments,
    IRepository<AppUser> users,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IFleetService
{
    public async Task<Result<Vehicle>> AddVehicleAsync(int managerId, int departmentId, string plate, string kind)
    {
        var manager = await users.FindAsync(managerId);
        var department = await departments.FindAsync(departmentId);
        if (department is null) return Result<Vehicle>.Fail("Department not found.");
        if (manager is not { Role: Statuses.AppUserRole.Manager } || manager.MunicipalityId != department.MunicipalityId) return Result<Vehicle>.Fail("Only the manager of this city can add a vehicle.");
        plate = plate.Trim().ToUpperInvariant();
        if (plate.Length is < 3 or > 20) return Result<Vehicle>.Fail("The plate must be 3 to 20 characters.");
        if (!Statuses.VehicleKind.All.Contains(kind)) return Result<Vehicle>.Fail("Unknown vehicle kind.");
        // The plate is unique in the whole country, so look at every city (the filter would hide other cities' vehicles).
        if (await vehicles.AnyPlateAsync(plate)) return Result<Vehicle>.Fail("A vehicle with this plate already exists.");

        var vehicle = new Vehicle { DepartmentId = departmentId, Plate = plate, Kind = kind };
        vehicles.Add(vehicle);
        await unitOfWork.SaveChangesAsync();
        return Result<Vehicle>.Ok(vehicle);
    }

    public async Task<Result> AssignToTeamAsync(int managerId, int teamId, int? vehicleId)
    {
        var team = await teams.FindAsync(teamId);
        var manager = await users.FindAsync(managerId);
        var department = team is null ? null : await departments.FindAsync(team.DepartmentId);
        if (team is null || department is null) return Result.Fail("Team not found.");
        if (manager is not { Role: Statuses.AppUserRole.Manager } || manager.MunicipalityId != department.MunicipalityId) return Result.Fail("Only the manager of this city can do this.");

        if (vehicleId is int id)
        {
            var vehicle = await vehicles.FindAsync(id);
            if (vehicle is null || vehicle.DepartmentId != team.DepartmentId) return Result.Fail("Choose a vehicle of the crew's department.");
            if ((await teams.ListAsync(t => t.VehicleId == id && t.Id != teamId)).Count > 0) return Result.Fail("Another crew already has this vehicle.");
        }
        team.VehicleId = vehicleId;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RecordPositionAsync(int personId, int vehicleId, decimal lat, decimal lng, int? heading = null, int? speedKmh = null)
    {
        var team = await teams.FindForMemberAsync(personId);
        if (team?.VehicleId != vehicleId) return Result.Fail("This is not your crew's vehicle.");
        if (lat is < 29.0m or > 33.5m || lng is < 34.8m or > 39.4m) return Result.Fail("The position must be inside Jordan.");
        if (heading is < 0 or > 359) return Result.Fail("The heading is 0 to 359 degrees.");
        if (speedKmh is < 0 or > 200) return Result.Fail("The speed is 0 to 200 km/h.");

        vehicles.AddPosition(new VehiclePosition
        {
            VehicleId = vehicleId, Lat = lat, Lng = lng, Heading = (short?)heading, SpeedKmh = (short?)speedKmh, RecordedAt = clock.GetUtcNow().UtcDateTime,
        });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public Task<List<LiveVehicle>> GetLiveAsync() => vehicles.ListLatestAsync();

    public Task<List<VehiclePosition>> GetTrailAsync(int vehicleId, DateOnly day)
    {
        var from = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        return vehicles.ListTrailAsync(vehicleId, from, from.AddDays(1));
    }
}
