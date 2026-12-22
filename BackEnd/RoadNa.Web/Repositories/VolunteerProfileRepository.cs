using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

/// <summary>A person a city may ask for help. <see cref="Profile"/> is null when they signed the policy but never said what they can do.</summary>
public sealed record VolunteerRow(int UserId, string Name, int? HomeCityId, string? HomeCity, string? Area, bool Available, VolunteerProfile? Profile);

public interface IVolunteerProfileRepository : IRepository<VolunteerProfile>
{
    Task<VolunteerProfile?> GetWithCitiesAsync(int userId);
    /// <summary>
    /// Everyone this city may ask: residents of any city who chose it, and its own residents who signed its policy but have no profile yet.
    /// People of other cities are normally hidden, so the city filter is switched off here on purpose.
    /// </summary>
    Task<List<VolunteerRow>> ListForCityAsync(int municipalityId);
}

public sealed class VolunteerProfileRepository(ApplicationDbContext db) : Repository<VolunteerProfile>(db), IVolunteerProfileRepository
{
    public Task<VolunteerProfile?> GetWithCitiesAsync(int userId) =>
        Set.Include(p => p.Cities).FirstOrDefaultAsync(p => p.UserId == userId);

    public async Task<List<VolunteerRow>> ListForCityAsync(int municipalityId)
    {
        var chose = await Set.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.User.IsActive && p.Cities.Any(c => c.MunicipalityId == municipalityId))
            .Select(p => new VolunteerRow(p.UserId, p.User.FullName, p.User.MunicipalityId, p.User.Municipality!.Name, p.User.HomeArea!.Name, p.User.VolunteerAvailable, p))
            .ToListAsync();
        var signedOnly = await Db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.IsActive && u.MunicipalityId == municipalityId && !Set.Any(p => p.UserId == u.Id)
                && Db.VolunteerSignatures.Any(s => s.UserId == u.Id && s.Policy.MunicipalityId == municipalityId))
            .Select(u => new VolunteerRow(u.Id, u.FullName, u.MunicipalityId, u.Municipality!.Name, u.HomeArea!.Name, u.VolunteerAvailable, null))
            .ToListAsync();
        return [.. chose, .. signedOnly];
    }
}
