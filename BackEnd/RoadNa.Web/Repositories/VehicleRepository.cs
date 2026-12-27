using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A vehicle on the live map: where it was last seen and which crew has it.</summary>
public sealed record LiveVehicle(
    int VehicleId, string Plate, string Kind, int? TeamId, string? TeamName,
    decimal Lat, decimal Lng, short? Heading, short? SpeedKmh, DateTime RecordedAt);

/// <summary>A vehicle as the vehicle pages show it, with the open crew that has it (none: free).</summary>
public sealed record VehicleData(
    int Id, string Plate, string Kind, int DepartmentId, string Department, DateTime? OutOfWorkAt, string? OutOfWorkReason,
    int? TeamId, string? Team, int? LeaderId, int? SupervisorId, int? PhotoId, bool HasPlatePhoto)
{
    /// <summary>A vehicle from before the photos. It works as before.</summary>
    public bool PhotoMissing => PhotoId is null || !HasPlatePhoto;
}

/// <summary>A photo as a page shows it: /vehicle/photo/{Id}.</summary>
public sealed record VehiclePicture(int Id, bool IsPlate);

/// <summary>What decides who may open a photo, and its file.</summary>
public sealed record VehiclePhotoData(int VehicleId, int CityId, string FileKey);

public interface IVehicleRepository : IRepository<Vehicle>
{
    /// <summary>The newest GPS point of every vehicle that has one (the city filter applies through the vehicle's department).</summary>
    Task<List<LiveVehicle>> ListLatestAsync();
    /// <summary>Every point of one vehicle between two moments, oldest first (Replay and Coverage).</summary>
    Task<List<VehiclePosition>> ListTrailAsync(int vehicleId, DateTime from, DateTime to);
    void AddPosition(VehiclePosition position);
    /// <summary>True when any other vehicle of any city has this plate.</summary>
    Task<bool> AnyPlateAsync(string plate, int? exceptId = null);
    /// <summary>The vehicles of one city: the ones out of work first, then by plate.</summary>
    Task<List<VehicleData>> ListForCityAsync(int cityId);
    Task<VehicleData?> FindInCityAsync(int cityId, int vehicleId);
    /// <summary>The photos of the vehicle in the order they were added, the plate last.</summary>
    Task<List<VehiclePicture>> ListPicturesAsync(int vehicleId);
    /// <summary>The rows themselves, to change them.</summary>
    Task<List<VehiclePhoto>> ListPhotosAsync(int vehicleId);
    Task<VehiclePhotoData?> FindPhotoAsync(int photoId);
    void AddPhoto(VehiclePhoto photo);
    void RemovePhoto(VehiclePhoto photo);
    /// <summary>The department a supervisor works in. One who has none yet: the departments of the crews they check.</summary>
    Task<List<int>> DepartmentsOfSupervisorAsync(int supervisorId);
}

public sealed class VehicleRepository(ApplicationDbContext db) : Repository<Vehicle>(db), IVehicleRepository
{
    public Task<List<LiveVehicle>> ListLatestAsync() =>
        (from v in Set
         join p in Db.VehiclePositions on v.Id equals p.VehicleId
         where p.RecordedAt == Db.VehiclePositions.Where(q => q.VehicleId == v.Id).Max(q => q.RecordedAt)
         join t in Db.Teams.Open() on v.Id equals t.VehicleId into crews
         from t in crews.DefaultIfEmpty()
         orderby v.Plate
         select new LiveVehicle(v.Id, v.Plate, v.Kind, t == null ? null : t.Id, t == null ? null : t.Name, p.Lat, p.Lng, p.Heading, p.SpeedKmh, p.RecordedAt))
        .ToListAsync();

    public Task<List<VehiclePosition>> ListTrailAsync(int vehicleId, DateTime from, DateTime to) =>
        Db.VehiclePositions.Where(p => p.VehicleId == vehicleId && p.RecordedAt >= from && p.RecordedAt < to).OrderBy(p => p.RecordedAt).ToListAsync();

    public void AddPosition(VehiclePosition position) => Db.VehiclePositions.Add(position);

    // 24-61873, 24 61873 and 2461873 are one vehicle, so dashes and spaces do not count. The plate itself is saved as it was written.
    public Task<bool> AnyPlateAsync(string plate, int? exceptId = null)
    {
        var bare = plate.Replace("-", "").Replace(" ", "");
        return Set.IgnoreQueryFilters().AnyAsync(v => v.Plate.Replace("-", "").Replace(" ", "") == bare && v.Id != (exceptId ?? 0));
    }

    public Task<List<VehicleData>> ListForCityAsync(int cityId) => InCity(Set, cityId).ToListAsync();

    public Task<VehicleData?> FindInCityAsync(int cityId, int vehicleId) => InCity(Set.Where(v => v.Id == vehicleId), cityId).FirstOrDefaultAsync();

    private IQueryable<VehicleData> InCity(IQueryable<Vehicle> vehicles, int cityId) =>
        from v in vehicles
        where v.Department.MunicipalityId == cityId
        join t in Db.Teams.Open() on v.Id equals t.VehicleId into crews
        from t in crews.DefaultIfEmpty()
        orderby v.OutOfWorkAt == null, v.Plate
        select new VehicleData(v.Id, v.Plate, v.Kind, v.DepartmentId, v.Department.Name, v.OutOfWorkAt, v.OutOfWorkReason,
            t == null ? null : t.Id, t == null ? null : t.Name, t == null ? null : t.LeaderId, t == null ? null : t.SupervisorId,
            v.Photos.Where(p => p.Kind == Statuses.VehiclePhotoKind.Vehicle).Min(p => (int?)p.Id), v.Photos.Any(p => p.Kind == Statuses.VehiclePhotoKind.Plate));

    public Task<List<VehiclePicture>> ListPicturesAsync(int vehicleId) =>
        Db.VehiclePhotos.Where(p => p.VehicleId == vehicleId).OrderBy(p => p.Kind == Statuses.VehiclePhotoKind.Plate).ThenBy(p => p.Id)
            .Select(p => new VehiclePicture(p.Id, p.Kind == Statuses.VehiclePhotoKind.Plate)).ToListAsync();

    public Task<List<VehiclePhoto>> ListPhotosAsync(int vehicleId) => Db.VehiclePhotos.Where(p => p.VehicleId == vehicleId).ToListAsync();

    public Task<VehiclePhotoData?> FindPhotoAsync(int photoId) =>
        Db.VehiclePhotos.Where(p => p.Id == photoId).Select(p => new VehiclePhotoData(p.VehicleId, p.Vehicle.Department.MunicipalityId, p.FileKey)).FirstOrDefaultAsync();

    public void AddPhoto(VehiclePhoto photo) => Db.VehiclePhotos.Add(photo);

    public void RemovePhoto(VehiclePhoto photo) => Db.VehiclePhotos.Remove(photo);

    public async Task<List<int>> DepartmentsOfSupervisorAsync(int supervisorId) =>
        await Db.StaffMembers.Where(s => s.UserId == supervisorId).Select(s => s.DepartmentId).FirstOrDefaultAsync() is int own
            ? [own]
            : await Db.Teams.Open().Where(t => t.SupervisorId == supervisorId).Select(t => t.DepartmentId).Distinct().ToListAsync();
}
