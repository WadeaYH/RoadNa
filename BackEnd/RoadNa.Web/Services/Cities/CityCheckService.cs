using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Cities;

/// <summary>
/// What a city has of the things it needs. The same checks open a city and keep its sign up open: <see cref="SignUpOpen"/>
/// closes by itself when one of them stops being true. People who already have an account can still report.
/// </summary>
public sealed record CityCheck(
    int CityId, bool Live, bool HasBorder, IReadOnlyList<Area> Areas, IReadOnlySet<int> AreasInside,
    IReadOnlyList<string> KindsLeft, IReadOnlyList<string> DeadlinesLeft, bool HasManager, bool ManagerSignedIn)
{
    /// <summary>The areas a resident can choose as their home: the ones inside the border.</summary>
    public IEnumerable<Area> OpenAreas => Areas.Where(a => AreasInside.Contains(a.Id));

    public bool PlaceReady => HasBorder && AreasInside.Count > 0;

    /// <summary>Everything a person must do is done. Missing deadlines do not count: opening the city adds the usual ones.</summary>
    public bool CanOpen => PlaceReady && KindsLeft.Count == 0 && ManagerSignedIn;

    public bool SignUpOpen => Live && CanOpen && DeadlinesLeft.Count == 0;

    /// <summary>What is missing, in words, in the order of the steps.</summary>
    public IReadOnlyList<string> Missing
    {
        get
        {
            var missing = new List<string>();
            if (!HasBorder) missing.Add("It has no border.");
            else if (AreasInside.Count == 0) missing.Add(Areas.Count == 0 ? "It has no areas." : "None of its areas is inside the border.");
            if (KindsLeft.Count > 0) missing.Add($"No department for: {string.Join(", ", KindsLeft)}.");
            if (Live && DeadlinesLeft.Count > 0) missing.Add($"No deadline for: {string.Join(", ", DeadlinesLeft)}.");
            if (!HasManager) missing.Add("It has no manager.");
            else if (!ManagerSignedIn) missing.Add("Its manager has not signed in yet.");
            return missing;
        }
    }
}

public interface ICityCheckService
{
    /// <summary>The checks of every city, by city id.</summary>
    Task<IReadOnlyDictionary<int, CityCheck>> ListAsync();
    Task<CityCheck?> GetAsync(int cityId);
}

public sealed class CityCheckService(
    IMunicipalityRepository cities, IAreaRepository areas, IRepository<Category> categories, IRepository<DepartmentCategory> routes,
    IRepository<SlaTarget> deadlines, IRepository<AppUser> users) : ICityCheckService
{
    public async Task<IReadOnlyDictionary<int, CityCheck>> ListAsync() => await ReadAsync(await cities.ListAsync());

    public async Task<CityCheck?> GetAsync(int cityId) =>
        await cities.FindAsync(cityId) is { } city ? (await ReadAsync([city]))[cityId] : null;

    private async Task<Dictionary<int, CityCheck>> ReadAsync(List<Municipality> list)
    {
        var ids = list.Select(c => c.Id).ToList();
        var places = (await areas.ListAsync(a => ids.Contains(a.MunicipalityId))).ToLookup(a => a.MunicipalityId);
        var kinds = (await categories.ListAsync()).OrderBy(c => c.Id).ToList();
        var routed = (await routes.ListAsync(r => ids.Contains(r.MunicipalityId))).ToLookup(r => r.MunicipalityId, r => r.CategoryId);
        var promised = (await deadlines.ListAsync(d => ids.Contains(d.MunicipalityId))).ToLookup(d => d.MunicipalityId, d => d.Priority);
        var managers = (await users.ListAsync(u => u.Role == Statuses.AppUserRole.Manager && u.IsActive && u.MunicipalityId != null && ids.Contains(u.MunicipalityId.Value)))
            .ToLookup(u => u.MunicipalityId!.Value);

        return list.ToDictionary(c => c.Id, c => new CityCheck(
            c.Id, c.Status == Statuses.MunicipalityLive, c.Boundary is not null,
            places[c.Id].OrderBy(a => a.Name).ToList(),
            c.Boundary is { } border ? places[c.Id].Where(a => CityBorder.Contains(border, a.CenterLat, a.CenterLng)).Select(a => a.Id).ToHashSet() : new HashSet<int>(),
            kinds.Where(k => !routed[c.Id].Contains(k.Id)).Select(k => k.Name).ToList(),
            Statuses.SlaTargetPriority.All.Reverse().Where(p => !promised[c.Id].Contains(p)).ToList(),
            managers[c.Id].Any(), managers[c.Id].Any(m => m.LastLoginAt is not null)));
    }
}
