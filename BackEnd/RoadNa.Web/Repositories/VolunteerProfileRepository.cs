using System.Linq.Expressions;
using RoadNa.Web.Infrastructure;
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
    /// <summary>
    /// One page of the same people, available ones first, then by name. <paramref name="kind"/> is null, "work" or "lend";
    /// <paramref name="free"/> keeps the people with such a time in "My days" (see <see cref="FreeTimeQuery"/>).
    /// </summary>
    Task<Paged<VolunteerRow>> PageForCityAsync(int municipalityId, string? kind, Expression<Func<FreeTime, bool>>? free, int page, int size);
    /// <summary>How many volunteers the city has, and how many of them are available.</summary>
    Task<(int All, int Ready)> CountForCityAsync(int municipalityId);
    /// <summary>How many available volunteers of the city are free on one of these two days.</summary>
    Task<int> CountFreeAsync(int municipalityId, DateOnly first, DateOnly second);
}

public sealed class VolunteerProfileRepository(ApplicationDbContext db) : Repository<VolunteerProfile>(db), IVolunteerProfileRepository
{
    public Task<VolunteerProfile?> GetWithCitiesAsync(int userId) =>
        Set.Include(p => p.Cities).Include(p => p.FreeTimes).ThenInclude(t => t.Dates).AsSplitQuery().FirstOrDefaultAsync(p => p.UserId == userId);

    public async Task<List<VolunteerRow>> ListForCityAsync(int municipalityId)
    {
        var chose = await Set.IgnoreQueryFilters().AsNoTracking().Include(p => p.FreeTimes).ThenInclude(t => t.Dates)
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

    public async Task<Paged<VolunteerRow>> PageForCityAsync(int municipalityId, string? kind, Expression<Func<FreeTime, bool>>? free, int page, int size)
    {
        var people = OfCity(municipalityId);
        if (kind == "work") people = people.Where(u => Set.Any(p => p.UserId == u.Id && p.CanWork));
        if (kind == "lend") people = people.Where(u => Set.Any(p => p.UserId == u.Id && p.CanLend));
        if (free is not null)
        {
            var times = Db.FreeTimes.Where(free);
            people = people.Where(u => times.Any(t => t.UserId == u.Id));
        }
        var found = await people.OrderByDescending(u => u.VolunteerAvailable).ThenBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new { u.Id, u.FullName, u.MunicipalityId, City = u.Municipality!.Name, Area = u.HomeArea!.Name, u.VolunteerAvailable })
            .ToPagedAsync(page, size);
        var ids = found.Items.Select(u => u.Id).ToList();
        var profiles = await Set.IgnoreQueryFilters().AsNoTracking().Include(p => p.FreeTimes).ThenInclude(t => t.Dates).Where(p => ids.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId);
        return found.With(found.Items.Select(u => new VolunteerRow(u.Id, u.FullName, u.MunicipalityId, u.City, u.Area, u.VolunteerAvailable,
            profiles.GetValueOrDefault(u.Id))).ToList());
    }

    public async Task<(int All, int Ready)> CountForCityAsync(int municipalityId) =>
        (await OfCity(municipalityId).CountAsync(), await OfCity(municipalityId).CountAsync(u => u.VolunteerAvailable));

    public Task<int> CountFreeAsync(int municipalityId, DateOnly first, DateOnly second)
    {
        var one = Db.FreeTimes.Where(FreeTimeQuery.On(first));
        var two = Db.FreeTimes.Where(FreeTimeQuery.On(second));
        return OfCity(municipalityId).CountAsync(u => u.VolunteerAvailable && (one.Any(t => t.UserId == u.Id) || two.Any(t => t.UserId == u.Id)));
    }

    // The people of ListForCityAsync as one query. The city filter is off (people of other cities chose this one), so the city is named here.
    private IQueryable<AppUser> OfCity(int municipalityId) =>
        Db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.IsActive && (
            (Set.Any(p => p.UserId == u.Id && p.Cities.Any(c => c.MunicipalityId == municipalityId))
                && (u.VolunteerAvailable || u.MunicipalityId == municipalityId))
            || (u.MunicipalityId == municipalityId && !Set.Any(p => p.UserId == u.Id)
                && Db.VolunteerSignatures.Any(s => s.UserId == u.Id && s.Policy.MunicipalityId == municipalityId))));
}
