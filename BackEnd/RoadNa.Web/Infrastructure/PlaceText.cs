namespace RoadNa.Web.Infrastructure;

/// <summary>"School gate, Bayt Ras": the landmark the resident wrote and the area the server found, without saying the same thing twice.</summary>
public static class PlaceText
{
    public static string Of(string? address, string area)
    {
        if (string.IsNullOrWhiteSpace(address)) return string.IsNullOrWhiteSpace(area) ? "No place given" : area;
        if (string.IsNullOrWhiteSpace(area) || address.Contains(area, StringComparison.OrdinalIgnoreCase)) return address.Trim();
        return $"{address.Trim()}, {area}";
    }
}
