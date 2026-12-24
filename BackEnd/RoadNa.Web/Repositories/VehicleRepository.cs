using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>A vehicle on the live map: where it was last seen and which crew has it.</summary>
public sealed record LiveVehicle(
    int VehicleId, string Plate, string Kind, int? TeamId, string? TeamName,
    decimal Lat, decimal Lng, short? Heading, short? SpeedKmh, DateTime RecordedAt);

public interface IVehicleRepository : IRepository<Vehicle>
{
    /// <summary>The newest GPS point of every vehicle that has one (the city filter applies through the vehicle's department).</summary>
    Task<List<LiveVehicle>> ListLatestAsync();
    /// <summary>Every point of one vehicle between two moments, oldest first (Replay and Coverage).</summary>
    Task<List<VehiclePosition>> ListTrailAsync(int vehicleId, DateTime from, DateTime to);
    void AddPosition(VehiclePosition position);
    /// <summary>True when any vehicle of any city has this plate.</summary>
    Task<bool> AnyPlateAsync(string plate);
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

    public Task<bool> AnyPlateAsync(string plate) => Set.IgnoreQueryFilters().AnyAsync(v => v.Plate == plate);
}
