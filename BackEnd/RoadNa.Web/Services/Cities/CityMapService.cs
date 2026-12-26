using System.Text.Json.Nodes;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Cities;

/// <summary>
/// A city as the Live map draws it. <see cref="Center"/> and <see cref="Depot"/> are [longitude, latitude].
/// A city without a depot or a border has null there: the map leaves that part out.
/// </summary>
public sealed record MapCity(int Id, string Code, string Name, string Short, bool Setup, double[] Center, double[]? Depot, JsonNode? Boundary, IReadOnlyList<MapPlace> Areas);

/// <summary>An area of a city and its middle, as [lng, lat].</summary>
public sealed record MapPlace(string Name, double[] At);

/// <summary>Where a city is: its border, its depot, and the place a map of it opens on.</summary>
public interface ICityMapService
{
    /// <summary>"lat,lng" of the place a map opens on: the middle of the city's areas. The middle of a border can be desert.</summary>
    Task<string> CenterAsync(int? cityId);
    /// <summary>The same place for every city, by city id.</summary>
    Task<IReadOnlyDictionary<int, (double Lat, double Lng)>> CentersAsync();
    /// <summary>One city, or every city when no id is given.</summary>
    Task<IReadOnlyList<MapCity>> ListAsync(int? cityId);
}

public sealed class CityMapService(IMunicipalityRepository cities, IAreaRepository areas, IRepository<Depot> depots) : ICityMapService
{
    public async Task<string> CenterAsync(int? cityId)
    {
        if (cityId is not int id) return CityCenters.For(null);
        var middle = Middle(await areas.ListForMunicipalityAsync(id)) ?? (await cities.FindAsync(id) is { } city ? WithoutAreas(city) : CityCenters.Fallback);
        return CityCenters.Text(middle);
    }

    public async Task<IReadOnlyDictionary<int, (double Lat, double Lng)>> CentersAsync()
    {
        var places = (await areas.ListAsync()).ToLookup(a => a.MunicipalityId);
        return (await cities.ListAsync()).ToDictionary(c => c.Id, c => Middle([.. places[c.Id]]) ?? WithoutAreas(c));
    }

    public async Task<IReadOnlyList<MapCity>> ListAsync(int? cityId)
    {
        var list = await cities.ListAsync(c => cityId == null || c.Id == cityId);
        var places = (await areas.ListAsync(a => cityId == null || a.MunicipalityId == cityId)).ToLookup(a => a.MunicipalityId);
        var homes = (await depots.ListAsync(d => cityId == null || d.MunicipalityId == cityId)).ToLookup(d => d.MunicipalityId);
        return list.OrderBy(c => c.Id).Select(c =>
        {
            var (lat, lng) = Middle([.. places[c.Id]]) ?? WithoutAreas(c);
            var depot = homes[c.Id].MinBy(d => d.Id);
            return new MapCity(c.Id, c.Code, c.Name, CityName.Greater(c.Name), c.Status != Statuses.MunicipalityLive, [lng, lat],
                depot is null ? null : [(double)depot.Lng, (double)depot.Lat], c.Boundary is null ? null : CityBorder.ToGeoJson(c.Boundary),
                places[c.Id].Select(a => new MapPlace(a.Name, [(double)a.CenterLng, (double)a.CenterLat])).ToList());
        }).ToList();
    }

    private static (double Lat, double Lng)? Middle(IReadOnlyCollection<Area> places) =>
        places.Count == 0 ? null : ((double)places.Average(a => a.CenterLat), (double)places.Average(a => a.CenterLng));

    private static (double Lat, double Lng) WithoutAreas(Municipality city) =>
        CityCenters.Find(city.Code) ?? (city.Boundary?.InteriorPoint is { } inside ? (inside.Y, inside.X) : CityCenters.Fallback);
}
