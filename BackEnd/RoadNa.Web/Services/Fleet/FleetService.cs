using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Fleet;

/// <summary>The GPS points of the crew vehicles, for the live map and for Replay. Vehicles are changed in IVehicleAdminService, and which crew has one in ICrewAdminService.</summary>
public interface IFleetService
{
    /// <summary>A crew member sends the position of the crew's own vehicle.</summary>
    Task<Result> RecordPositionAsync(int personId, int vehicleId, decimal lat, decimal lng, int? heading = null, int? speedKmh = null);
    Task<List<LiveVehicle>> GetLiveAsync();
    /// <summary>A vehicle's day, from midnight to midnight (UTC).</summary>
    Task<List<VehiclePosition>> GetTrailAsync(int vehicleId, DateOnly day);
}

public sealed class FleetService(
    IVehicleRepository vehicles,
    ITeamRepository teams,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IFleetService
{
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
