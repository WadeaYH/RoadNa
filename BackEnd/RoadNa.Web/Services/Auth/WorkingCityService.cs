using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Auth;

/// <summary>One live city in the super admin's switcher.</summary>
public sealed record CityChoice(int Id, string Code, string Name)
{
    /// <summary>"Greater Irbid Municipality" is "Greater Irbid" in a small space.</summary>
    public string ShortName => Name.Replace(" Municipality", "");
}

public sealed record WorkingCityInfo(CityChoice? Current, IReadOnlyList<CityChoice> Cities);

/// <summary>The cities the super admin can work in, and the one they are working in now.</summary>
public interface IWorkingCityService
{
    Task<WorkingCityInfo> GetAsync();
}

public sealed class WorkingCityService(IRepository<Municipality> cities, ICurrentUser user) : IWorkingCityService
{
    public async Task<WorkingCityInfo> GetAsync()
    {
        var live = (await cities.ListAsync(m => m.Status == Statuses.MunicipalityLive))
            .OrderBy(m => m.Id).Select(m => new CityChoice(m.Id, m.Code, m.Name)).ToList();
        return new WorkingCityInfo(live.FirstOrDefault(c => c.Id == user.WorkingCityId), live);
    }
}
