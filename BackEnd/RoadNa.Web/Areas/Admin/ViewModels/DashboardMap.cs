using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>
/// The small map on the dashboard: only what needs eyes. That is every report waiting for a crew, every one being fixed and every late job.
/// A dot is the place of a report, never of a crew: no vehicle sends its position. The numbers of the key are the ones on the cards beside it.
/// </summary>
public sealed record DashboardMap(MapPins Pins, CityFigures Figures, string Role)
{
    /// <summary>The late ones last, so they lie on top. Late is a mark, never a colour (css/map-pins.css).</summary>
    public IReadOnlyList<MapPin> Dots { get; } = Pins.Items
        .Where(p => p.Status is "waiting" or "progress" || (p.Status == "check" && p.Late)).OrderBy(p => p.Late).ToList();

    public bool Empty => Dots.Count == 0;

    /// <summary>Finished work whose deadline passed before the supervisor looked at it. It is late too, so it is on the map in its own colour.</summary>
    public int LateChecks => Dots.Count(p => p.Status == "check");
    /// <summary>These have no crew and no deadline yet, but the city's time to respond is over. The other maps say "too long" as well (js/map-pins.js).</summary>
    public int TooLong => Dots.Count(p => p is { Status: "waiting", Late: true });

    /// <summary>A map draws at most <see cref="MapRules.Pins"/> reports. In a city with more, the card says how many of these it leaves out.</summary>
    public int NotDrawn => Math.Max(0, Figures.Waiting + Figures.InProgress - Dots.Count(p => p.Status != "check"));

    /// <summary>A supervisor may not open the Live map, so theirs is the Operations map.</summary>
    public (string Name, string Href) Full => Role == Statuses.AppUserRole.Supervisor ? ("Operations map", "/admin/ops-map") : ("Live map", "/admin/live-map");

    public string CrewsOut => Figures.TeamsBusy == 0 ? "No crew is out" : $"{DashboardView.Count(Figures.TeamsBusy, "crew")} out";

    public object Data => Dots.Select(p => new { lat = p.Lat, lng = p.Lng, status = p.Status, late = p.Late });
}
