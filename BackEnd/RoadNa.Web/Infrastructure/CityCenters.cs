namespace RoadNa.Web.Infrastructure;

/// <summary>
/// The middle of the 12 governorate cities, by municipality code. Only for a city that has no areas yet: a map opens on the
/// middle of a city's own areas (Services/Cities/CityMapService.cs).
/// </summary>
public static class CityCenters
{
    private static readonly Dictionary<string, (double Lat, double Lng)> ByCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IR"] = (32.5556, 35.85), ["AM"] = (31.9539, 35.9106), ["ZA"] = (32.0728, 36.088), ["AQ"] = (29.532, 35.0063),
        ["SA"] = (32.0392, 35.7272), ["MA"] = (31.7167, 35.7939), ["JE"] = (32.2747, 35.8961), ["AJ"] = (32.3326, 35.7517),
        ["MF"] = (32.3434, 36.208), ["KA"] = (31.1853, 35.7048), ["TF"] = (30.8375, 35.6044), ["MN"] = (30.1962, 35.736),
    };

    /// <summary>Where a map opens when nothing is known about the city.</summary>
    public static (double Lat, double Lng) Fallback => ByCode["IR"];

    public static (double Lat, double Lng)? Find(string? code) => code is not null && ByCode.TryGetValue(code, out var at) ? at : null;

    /// <summary>"lat,lng" for a page's meta tag.</summary>
    public static string For(string? code) => Text(Find(code) ?? Fallback);

    /// <summary>With a dot as the decimal mark, whatever the server's language is.</summary>
    public static string Text((double Lat, double Lng) at) => FormattableString.Invariant($"{at.Lat:0.######},{at.Lng:0.######}");
}
