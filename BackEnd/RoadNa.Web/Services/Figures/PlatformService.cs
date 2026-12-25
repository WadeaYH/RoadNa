using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;

namespace RoadNa.Web.Services.Figures;

/// <summary>One city on the platform, as a card on the super admin's Municipalities screen.</summary>
public sealed record MunicipalityCard(int Id, string Code, string Name, string? NameAr, bool Live, DateTime Joined, string Manager,
    int StaffAccounts, int Crews, int ReportsThisMonth, double? Lat, double? Lng, int Open = 0, int Approved = 0, int OnTime = 0,
    IReadOnlyList<string>? Missing = null)
{
    /// <summary>"Greater Irbid Municipality" is "Irbid" where there is little room.</summary>
    public string ShortName => Name.Replace("Greater ", "").Replace(" Municipality", "").Replace(" (ASEZA)", "");
    /// <summary>A live city that still has everything it needs. When something is missing its sign up is closed, and <see cref="Missing"/> says what.</summary>
    public bool SignUpOpen => Live && (Missing is null or { Count: 0 });
    /// <summary>Of the jobs approved in the last 30 days, how many were on time. Null when no job was approved.</summary>
    public int? OnTimePercent => Approved == 0 ? null : (int)Math.Round(100.0 * OnTime / Approved, MidpointRounding.AwayFromZero);
}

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
    IFigureRepository figures,
    ICityCheckService checks,
    TimeProvider clock) : IPlatformService
{
    public async Task<List<MunicipalityCard>> ListMunicipalitiesAsync()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var staff = (await users.ListAsync(u => u.Role != Statuses.AppUserRole.Resident && u.MunicipalityId != null)).ToList();
        var cityOfDepartment = (await departments.ListAsync()).ToDictionary(d => d.Id, d => d.MunicipalityId);
        var allTeams = await teams.ListAsync(CrewRules.IsOpen);
        var thisMonth = (await reports.ListAsync(r => r.CreatedAt >= monthStart)).GroupBy(r => r.MunicipalityId).ToDictionary(g => g.Key, g => g.Count());

        var work = (await figures.ListCityWorkAsync(now.AddDays(-30))).ToDictionary(w => w.MunicipalityId);   // the dashboard's "on time" covers 30 days too

        var check = await checks.ListAsync();
        var cards = new List<MunicipalityCard>();
        foreach (var city in (await cities.ListAsync()).OrderBy(c => c.Status != Statuses.MunicipalityStatus.Live).ThenBy(c => c.Name))
        {
            var cityStaff = staff.Where(u => u.MunicipalityId == city.Id).ToList();
            var centre = city.Boundary?.Centroid;
            var done = work.GetValueOrDefault(city.Id);
            cards.Add(new MunicipalityCard(city.Id, city.Code, city.Name, city.NameAr, city.Status == Statuses.MunicipalityStatus.Live, city.OpenedAt ?? city.CreatedAt,
                cityStaff.FirstOrDefault(u => u.Role == Statuses.AppUserRole.Manager)?.FullName ?? "No manager yet",
                cityStaff.Count, allTeams.Count(t => cityOfDepartment.GetValueOrDefault(t.DepartmentId) == city.Id), thisMonth.GetValueOrDefault(city.Id),
                centre is null ? null : centre.Y, centre is null ? null : centre.X,
                done?.Open ?? 0, done?.Approved ?? 0, done?.OnTime ?? 0, check[city.Id].Missing));
        }
        return cards;
    }
}
