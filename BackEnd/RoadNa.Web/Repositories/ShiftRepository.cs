using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>One planned day of a crew. <see cref="ChangedBy"/> is null when that person is not in this city (the super admin). <see cref="ChangedAt"/> is null for a row from before the week plan.</summary>
public sealed record ShiftData(int TeamId, DateOnly Day, string Kind, DateTime? StartsAt, DateTime? EndsAt, string? ChangedBy, DateTime? ChangedAt);

/// <summary>The week plan of the crews. Every question names its city: the server never trusts the page.</summary>
public interface IShiftRepository
{
    /// <summary>The planned days of a city's crews, both days included. A day that is not here is not planned.</summary>
    Task<List<ShiftData>> ListAsync(int cityId, DateOnly from, DateOnly to);
    /// <summary>The row itself, to change it.</summary>
    Task<TeamShift?> FindAsync(int cityId, int teamId, DateOnly day);
    void Add(TeamShift row);
    void Remove(TeamShift row);
}

public sealed class ShiftRepository(ApplicationDbContext db) : IShiftRepository
{
    private IQueryable<TeamShift> In(int cityId) => db.TeamShifts.Where(s => s.Team.Department.MunicipalityId == cityId);

    public Task<List<ShiftData>> ListAsync(int cityId, DateOnly from, DateOnly to) =>
        In(cityId).Where(s => s.Day >= from && s.Day <= to)
            .Select(s => new ShiftData(s.TeamId, s.Day, s.Kind, s.StartsAt, s.EndsAt,
                db.AppUsers.Where(u => u.Id == s.ChangedById).Select(u => u.FullName).FirstOrDefault(), s.ChangedAt))
            .ToListAsync();

    public Task<TeamShift?> FindAsync(int cityId, int teamId, DateOnly day) => In(cityId).FirstOrDefaultAsync(s => s.TeamId == teamId && s.Day == day);

    public void Add(TeamShift row) => db.TeamShifts.Add(row);
    public void Remove(TeamShift row) => db.TeamShifts.Remove(row);
}
