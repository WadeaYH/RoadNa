using System.Globalization;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Cities;

/// <summary>
/// The open cities a place may be in, the most likely one first. <see cref="Sure"/>: there is only one and it can be taken without asking.
/// <see cref="NotOpen"/>: the governorate the place is in, when it is known and RoadNa is not open there.
/// </summary>
public sealed record CityPlace(IReadOnlyList<Municipality> Cities, bool Sure, string? NotOpen);

/// <summary>Which city is a place in? For the home page ("Use my location") and for sign up. Nothing it is given is saved or written down.</summary>
public interface ICityFinder
{
    Task<CityPlace> FindAsync(decimal lat, decimal lng, int accuracyMeters);
    /// <summary>The nearest district centre of a city, or null when it has none.</summary>
    Task<Area?> NearestAreaAsync(int cityId, decimal lat, decimal lng);
}

public sealed class CityFinder(IMunicipalityRepository cities, IVisitorReportRepository visitors) : ICityFinder
{
    /// <summary>The page sends a place rounded to about 100 metres, so it may really be this much further.</summary>
    public const int Rounding = 80;
    // A phone that knows its place worse than this is asked which city it is, even when only one fits.
    private const int SureWithin = 1_000;
    // A city without a border: this near its middle is surely in it, and this near may be in it.
    private const double SurelyIn = 6_000, MaybeIn = 25_000;

    public async Task<CityPlace> FindAsync(decimal lat, decimal lng, int accuracyMeters)
    {
        var accuracy = Math.Clamp(accuracyMeters, 0, 50_000) + Rounding;
        var all = (await cities.ListAsync()).OrderBy(c => c.Id).ToList();
        var open = all.Where(c => c.Status == Statuses.MunicipalityLive).ToList();

        // Every open city whose border the person may be inside, as with a report: a phone is never exact.
        var found = open.Where(c => c.Boundary is not null)
            .Select(c => (City: c, Inside: CityBorder.Contains(c.Boundary!, lat, lng), Meters: CityBorder.MetersTo(c.Boundary!, lat, lng)))
            .Where(x => x.Inside || x.Meters <= accuracy)
            .OrderByDescending(x => x.Inside).ThenBy(x => x.Meters).Select(x => x.City).ToList();
        if (found.Count > 0) return new CityPlace(found, found.Count == 1 && accuracyMeters <= SureWithin, null);

        // An open city that has no border yet can only be guessed from its middle.
        var near = open.Where(c => c.Boundary is null).Select(c => (City: c, Meters: ToMiddle(c, lat, lng))).Where(x => x.Meters <= MaybeIn).OrderBy(x => x.Meters).ToList();
        var closed = all.Except(open).FirstOrDefault(c => c.Boundary is not null ? CityBorder.Contains(c.Boundary, lat, lng) : ToMiddle(c, lat, lng) <= SurelyIn);
        if (near.Count > 0 && closed is null) return new CityPlace([.. near.Select(x => x.City)], near is [{ Meters: <= SurelyIn }] && accuracyMeters <= SureWithin, null);

        return new CityPlace([], false, closed is null ? null : CityName.Short(closed.Name));
    }

    public async Task<Area?> NearestAreaAsync(int cityId, decimal lat, decimal lng) =>
        (await visitors.ListAreasAsync(cityId))
            .OrderBy(a => (a.CenterLat - lat) * (a.CenterLat - lat) + (a.CenterLng - lng) * (a.CenterLng - lng)).FirstOrDefault();

    // Metres to the middle of a governorate city, as on a flat map.
    private static double ToMiddle(Municipality city, decimal lat, decimal lng)
    {
        if (CityCenters.Find(city.Code) is not { } at) return double.MaxValue;
        double x = (at.Lng - (double)lng) * Math.Cos(at.Lat * Math.PI / 180), y = at.Lat - (double)lat;
        return Math.Sqrt(x * x + y * y) * 111_320;
    }
}

/// <summary>A city's name in an address: "Greater Ma'an Municipality" is "maan". Two cities with the same name get their code behind it.</summary>
public static class CitySlug
{
    public static Dictionary<int, string> For(IEnumerable<Municipality> cities) =>
        cities.GroupBy(c => Of(CityName.Short(c.Name)))
            .SelectMany(g => g.OrderBy(c => c.Id).Select((c, i) => (c.Id, Slug: i == 0 && g.Key.Length > 0 ? g.Key : Of($"{g.Key} {c.Code}"))))
            .ToDictionary(x => x.Id, x => x.Slug);

    private static string Of(string name)
    {
        var letters = name.Replace("'", "").Replace("’", "").ToLower(CultureInfo.InvariantCulture).Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ');
        return string.Join('-', new string([.. letters]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
