using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Auth;

public sealed record HomePlace(int CityId, string City, int? AreaId, string? Area);
/// <summary>The cities a person may sign up in at this place. <see cref="NotOpen"/>: the city they are in, when it cannot be joined now.</summary>
public sealed record HomePlaces(IReadOnlyList<HomePlace> Places, bool Sure, string? NotOpen);

/// <summary>"Find my city" at sign up and in the profile. A location says where the phone is, not where the person lives, so the person always sees it and can correct it.
/// Only "by location" or "by hand" is ever saved, never the place.</summary>
public interface IHomeCityService
{
    Task<HomePlaces> FindAsync(decimal lat, decimal lng, int accuracyMeters);
    /// <summary>A resident who chose their city by hand and is in it now: from now on it counts as found by location. The value says it in words.</summary>
    Task<Result<string>> ConfirmAsync(int userId, decimal lat, decimal lng, int accuracyMeters);
}

public sealed class HomeCityService(ICityFinder finder, IAuthService auth, IRepository<AppUser> users, IRepository<Municipality> cities, IUnitOfWork unitOfWork) : IHomeCityService
{
    // A computer often knows only the region. That says too little about where somebody is.
    private const int TooVague = 5_000;

    public async Task<HomePlaces> FindAsync(decimal lat, decimal lng, int accuracyMeters)
    {
        if (accuracyMeters > TooVague) return new HomePlaces([], false, null);
        var found = await finder.FindAsync(lat, lng, accuracyMeters);
        var open = (await auth.GetSignUpPlacesAsync()).Open;
        var places = new List<HomePlace>();
        foreach (var city in found.Cities)
        {
            if (open.FirstOrDefault(c => c.Id == city.Id) is not { } mine) continue;
            var near = await finder.NearestAreaAsync(city.Id, lat, lng);
            var area = mine.Areas.FirstOrDefault(a => a.Id == near?.Id);
            places.Add(new HomePlace(mine.Id, mine.Name, area?.Id, area?.Name));
        }
        return new HomePlaces(places, found.Sure && places.Count == 1, places.Count > 0 ? null : found.NotOpen ?? found.Cities.Select(c => CityName.Short(c.Name)).FirstOrDefault());
    }

    public async Task<Result<string>> ConfirmAsync(int userId, decimal lat, decimal lng, int accuracyMeters)
    {
        if (await users.FindAsync(userId) is not { Role: Statuses.AppUserRole.Resident, MunicipalityId: int cityId } user || await cities.FindAsync(cityId) is not { } city) return Result<string>.Fail("Account not found.");
        var name = CityName.Short(city.Name);
        if (user.CityFoundBy != Statuses.CityFoundBy.Hand) return Result<string>.Ok($"Your city is {name}.");
        if (accuracyMeters > TooVague) return Result<string>.Fail("Your location is not exact enough here. Try again on your phone.");
        if ((await finder.FindAsync(lat, lng, accuracyMeters)).Cities.All(c => c.Id != cityId)) return Result<string>.Fail($"You are not in {name} now, so nothing changed. Try again when you are there.");
        user.CityFoundBy = Statuses.CityFoundBy.Location;
        await unitOfWork.SaveChangesAsync();
        return Result<string>.Ok($"You are in {name}. Thank you, it is saved.");
    }
}
