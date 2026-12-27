using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Fleet;

/// <summary>The names of photo files that were just saved: 1 to 4 of the vehicle and one of the plate.</summary>
public sealed record VehicleFiles(IReadOnlyList<string> Photos, string? Plate);

/// <summary>
/// Every change to a vehicle itself: adding it, its plate, kind, department and photos, and whether it works. Which crew has it is
/// changed in ICrewAdminService. Only the city manager and the super admin may do any of it. The rules are checked here
/// again, under the same lock as the crew changes, and every change is written to crew_history.
/// </summary>
public interface IVehicleAdminService
{
    /// <summary>A new vehicle needs both kinds of photo.</summary>
    Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId, VehicleFiles files);
    /// <summary>The version is the one the page showed (see ICrewAdminRepository.VehicleVersionAsync).</summary>
    Task<Result> EditAsync(int actorId, int vehicleId, int version, string plate, string kind, int departmentId);
    /// <summary>The vehicle stays with its crew, but does not count as working until it is fixed.</summary>
    Task<Result> SetOutOfWorkAsync(int actorId, int vehicleId, int version, string reason);
    Task<Result> SetFixedAsync(int actorId, int vehicleId, int version);
    Task<Result> AddPhotosAsync(int actorId, int vehicleId, int version, IReadOnlyList<string> files);
    /// <summary>Answers with the file that was the plate's photo before, or null.</summary>
    Task<Result<string?>> SetPlatePhotoAsync(int actorId, int vehicleId, int version, string file);
    /// <summary>Takes away one photo of the vehicle, never its last one. Answers with its file.</summary>
    Task<Result<string?>> RemovePhotoAsync(int actorId, int vehicleId, int version, int photoId);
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
    public const int MaxPhotos = 4;
    public static readonly string TooMany = $"A vehicle has 1 to {MaxPhotos} photos. Remove one first.";

    /// <summary>What a new vehicle needs, in words for the form, or null when it is all there.</summary>
    public static string? CheckCount(int photos, bool plate) =>
        photos == 0 ? "Add a photo of the vehicle." : photos > MaxPhotos ? $"Add up to {MaxPhotos} photos of the vehicle." : plate ? null : "Add a photo of the plate.";

    public Task<Result<int>> CreateAsync(int actorId, string plate, string kind, int departmentId, VehicleFiles files) => changes.InCityAsync(actorId, Result<int>.Fail, async actor =>
    {
        if (!actor.Everything) return Result<int>.Fail(CrewChanges.ManagerOnly);
        plate = Clean(plate);
        if (await CheckAsync(actor, plate, kind, departmentId, null) is string error) return Result<int>.Fail(error);
        if (CheckCount(files.Photos.Count, files.Plate is not null) is string missing) return Result<int>.Fail(missing);

        var vehicle = new Vehicle { DepartmentId = departmentId, Plate = plate, Kind = kind };
        vehicles.Add(vehicle);
        await unitOfWork.SaveChangesAsync();   // the history row needs the vehicle's number; the transaction keeps the two saves together
        changes.Write(actor, Statuses.CrewChange.VehicleAdded, vehicleId: vehicle.Id, newValue: plate);
        foreach (var file in files.Photos) AddPhoto(actor, vehicle.Id, Statuses.VehiclePhotoKind.Vehicle, file);
        AddPhoto(actor, vehicle.Id, Statuses.VehiclePhotoKind.Plate, files.Plate!);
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

    public Task<Result> AddPhotosAsync(int actorId, int vehicleId, int version, IReadOnlyList<string> files) => ChangeAsync(actorId, vehicleId, version, async (actor, _, vehicle) =>
    {
        var now = (await vehicles.ListPhotosAsync(vehicle.Id)).Count(p => p.Kind == Statuses.VehiclePhotoKind.Vehicle);
        if (files.Count == 0 || now + files.Count > MaxPhotos) return Result.Fail(TooMany);
        foreach (var file in files) AddPhoto(actor, vehicle.Id, Statuses.VehiclePhotoKind.Vehicle, file);
        changes.Write(actor, Statuses.CrewChange.PhotoAdded, vehicleId: vehicle.Id, newValue: files.Count.ToString());
        return Result.Ok();
    });

    public Task<Result<string?>> SetPlatePhotoAsync(int actorId, int vehicleId, int version, string file) => ChangeAsync(actorId, vehicleId, version, Result<string?>.Fail, async (actor, _, vehicle) =>
    {
        var photo = (await vehicles.ListPhotosAsync(vehicle.Id)).FirstOrDefault(p => p.Kind == Statuses.VehiclePhotoKind.Plate);
        var old = photo?.FileKey;
        if (photo is null) AddPhoto(actor, vehicle.Id, Statuses.VehiclePhotoKind.Plate, file);
        else (photo.FileKey, photo.AddedAt, photo.AddedById) = (file, clock.GetUtcNow().UtcDateTime, actor.Id);
        changes.Write(actor, Statuses.CrewChange.PlatePhoto, vehicleId: vehicle.Id, newValue: old is null ? "added" : "changed");
        return Result<string?>.Ok(old);
    });

    public Task<Result<string?>> RemovePhotoAsync(int actorId, int vehicleId, int version, int photoId) => ChangeAsync(actorId, vehicleId, version, Result<string?>.Fail, async (actor, _, vehicle) =>
    {
        var photos = (await vehicles.ListPhotosAsync(vehicle.Id)).Where(p => p.Kind == Statuses.VehiclePhotoKind.Vehicle).ToList();
        if (photos.Find(p => p.Id == photoId) is not { } photo) return Result<string?>.Fail("Photo not found.");
        if (photos.Count == 1) return Result<string?>.Fail("This is the only photo of the vehicle. Add another one first.");
        vehicles.RemovePhoto(photo);
        changes.Write(actor, Statuses.CrewChange.PhotoRemoved, vehicleId: vehicle.Id);
        return Result<string?>.Ok(photo.FileKey);
    });

    private void AddPhoto(CrewActor actor, int vehicleId, string kind, string file) =>
        vehicles.AddPhoto(new VehiclePhoto { VehicleId = vehicleId, Kind = kind, FileKey = file, AddedAt = clock.GetUtcNow().UtcDateTime, AddedById = actor.Id });

    private Task<Result> ChangeAsync(int actorId, int vehicleId, int version, Func<CrewActor, VehicleData, Vehicle, Task<Result>> change) => ChangeAsync(actorId, vehicleId, version, Result.Fail, change);

    // What every change to an existing vehicle starts and ends with.
    private Task<T> ChangeAsync<T>(int actorId, int vehicleId, int version, Func<string, T> fail, Func<CrewActor, VehicleData, Vehicle, Task<T>> change) where T : Result => changes.InCityAsync(actorId, fail, async actor =>
    {
        if (!actor.Everything) return fail(CrewChanges.ManagerOnly);
        if (await vehicles.FindInCityAsync(actor.CityId, vehicleId) is not { } seen || await vehicles.FindAsync(vehicleId) is not { } vehicle) return fail("Vehicle not found.");
        if (await data.VehicleVersionAsync(vehicleId) != version) return fail(CrewChanges.Stale);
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
