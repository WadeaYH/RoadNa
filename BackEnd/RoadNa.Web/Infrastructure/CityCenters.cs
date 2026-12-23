namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Where each city's map opens (the middle of the city), by municipality code. A city that is not listed opens on Irbid.
/// The city's real boundary will replace this when boundaries are stored.
/// </summary>
public static class CityCenters
{
    private static readonly Dictionary<string, (double Lat, double Lng)> ByCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IR"] = (32.5556, 35.85), ["AM"] = (31.9539, 35.9106), ["ZA"] = (32.0728, 36.088), ["AQ"] = (29.532, 35.0063),
        ["SA"] = (32.0392, 35.7272), ["MA"] = (31.7167, 35.7939), ["JE"] = (32.2747, 35.8961), ["AJ"] = (32.3326, 35.7517),
        ["MF"] = (32.3434, 36.208), ["KA"] = (31.1853, 35.7048), ["TF"] = (30.8375, 35.6044), ["MN"] = (30.1962, 35.736),
    };

    /// <summary>"lat,lng" for a page's meta tag, using a dot as the decimal mark whatever the server's language is.</summary>
    public static string For(string? code)
    {
        var (lat, lng) = code is not null && ByCode.TryGetValue(code, out var at) ? at : ByCode["IR"];
        return FormattableString.Invariant($"{lat},{lng}");
    }

    /// <summary>How far north a city is, to list cities from north to south. A city that is not listed comes last.</summary>
    public static double Latitude(string code) => ByCode.TryGetValue(code, out var at) ? at.Lat : 0;
}
