using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Figures;

/// <summary>One city on the platform, as a card on the super admin's Municipalities screen.</summary>
public sealed record MunicipalityCard(int Id, string Code, string Name, string? NameAr, bool Live, DateTime Joined, string Manager,
    int StaffAccounts, int Crews, int ReportsThisMonth, double? Lat, double? Lng);

/// <summary>The platform overview: every city with a few figures. Only the super admin can see every city (everyone else sees their own).</summary>
public interface IPlatformService
{
    Task<List<MunicipalityCard>> ListMunicipalitiesAsync();
}

public sealed class PlatformService(
    IRepository<Municipality> cities,
    IRepository<AppUser> users,
    IRepository<Team> teams,
    IRepository<Department> departments,
    IRepository<Report> reports,
    TimeProvider clock) : IPlatformService
{
    public async Task<List<MunicipalityCard>> ListMunicipalitiesAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var staff = (await users.ListAsync(u => u.Role != Statuses.AppUserRole.Resident && u.MunicipalityId != null)).ToList();
        var cityOfDepartment = (await departments.ListAsync()).ToDictionary(d => d.Id, d => d.MunicipalityId);
        var allTeams = await teams.ListAsync();
        var thisMonth = (await reports.ListAsync(r => r.CreatedAt >= monthStart)).GroupBy(r => r.MunicipalityId).ToDictionary(g => g.Key, g => g.Count());

        var cards = new List<MunicipalityCard>();
        foreach (var city in (await cities.ListAsync()).OrderBy(c => c.Status != Statuses.MunicipalityStatus.Live).ThenBy(c => c.Name))
        {
            var cityStaff = staff.Where(u => u.MunicipalityId == city.Id).ToList();
            var centre = city.Boundary?.Centroid;
            cards.Add(new MunicipalityCard(city.Id, city.Code, city.Name, city.NameAr, city.Status == Statuses.MunicipalityStatus.Live, city.CreatedAt,
                cityStaff.FirstOrDefault(u => u.Role == Statuses.AppUserRole.Manager)?.FullName ?? "No manager yet",
                cityStaff.Count, allTeams.Count(t => cityOfDepartment.GetValueOrDefault(t.DepartmentId) == city.Id), thisMonth.GetValueOrDefault(city.Id),
                centre is null ? null : centre.Y, centre is null ? null : centre.X));
        }
        return cards;
    }
}
