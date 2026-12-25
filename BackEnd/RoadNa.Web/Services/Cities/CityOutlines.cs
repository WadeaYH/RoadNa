using System.Text.Json;
using NetTopologySuite.Geometries;

namespace RoadNa.Web.Services.Cities;

/// <summary>The outline of one governorate, as OpenStreetMap has it. <see cref="Code"/> is the code of the city it is offered to first.</summary>
public sealed record CityOutline(string Code, string Name, Geometry Border)
{
    /// <summary>What <c>municipality.border_source</c> says when a city uses this outline.</summary>
    public string Source => $"© OpenStreetMap contributors, outline of {Name} governorate";
}

/// <summary>
/// The outlines of Jordan's 12 governorates (OpenStreetMap, admin_level 4, ODbL): a real border to start a city from.
/// They are in Data/Seed/governorates.json, inside the program, so a page can only name one and never send its own as "OpenStreetMap".
/// </summary>
public static class CityOutlines
{
    private static readonly Lazy<IReadOnlyList<CityOutline>> Read = new(Load);

    public static IReadOnlyList<CityOutline> All => Read.Value;

    public static CityOutline? Find(string? code) => All.FirstOrDefault(o => string.Equals(o.Code, code, StringComparison.OrdinalIgnoreCase));

    private static List<CityOutline> Load()
    {
        using var file = typeof(CityOutlines).Assembly.GetManifestResourceStream("governorates.json")
            ?? throw new InvalidOperationException("governorates.json is not in the program (see RoadNa.Web.csproj).");
        using var json = JsonDocument.Parse(file);
        return json.RootElement.GetProperty("governorates").EnumerateArray().Select(g =>
        {
            var name = g.GetProperty("name").GetString()!;
            var border = CityBorder.Read(g.GetProperty("border").GetRawText());
            return new CityOutline(g.GetProperty("code").GetString()!, name, border.Succeeded ? border.Value : throw new InvalidOperationException($"{name}: {border.Error}"));
        }).ToList();
    }
}
