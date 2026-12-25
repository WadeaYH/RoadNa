using System.Globalization;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>The super admin's Cities screen: every city, and the one the super admin works in now.</summary>
public sealed record MunicipalitiesPage(IReadOnlyList<MunicipalityCard> Cities, int? WorkingIn = null)
{
    public IReadOnlyList<MunicipalityCard> Live => Cities.Where(c => c.Live).ToList();
    public IReadOnlyList<MunicipalityCard> GettingReady => Cities.Where(c => !c.Live).ToList();
    public int Staff => Cities.Sum(c => c.StaffAccounts);
    public int Open => Cities.Sum(c => c.Open);
    /// <summary>The city shown first: the one being worked in, else the first live one.</summary>
    public MunicipalityCard? Chosen => Cities.FirstOrDefault(c => c.Id == WorkingIn) ?? Cities.FirstOrDefault();
    /// <summary>Live cities, the best on time first; a city with no finished job comes last.</summary>
    public IEnumerable<MunicipalityCard> ByOnTime => Live.OrderByDescending(c => c.OnTimePercent ?? -1).ThenBy(c => c.ShortName);

    public static string SetupLink(MunicipalityCard city) => $"/admin/municipalities/setup/{city.Id}";

    // The drawing of Jordan's main roads is 460 by 800. A city that is not on it still has its row in the lists.
    private static readonly Dictionary<string, (int X, int Y)> Spots = new()
    {
        ["IR"] = (190, 74), ["AM"] = (232, 318), ["ZA"] = (356, 250), ["AQ"] = (108, 742), ["SA"] = (92, 288), ["MA"] = (160, 396),
        ["JE"] = (226, 188), ["AJ"] = (92, 156), ["MF"] = (366, 136), ["KA"] = (150, 490), ["TF"] = (132, 572), ["MN"] = (220, 652),
    };

    /// <summary>The cities on the drawing, with their place in percent.</summary>
    public IEnumerable<(MunicipalityCard City, string Left, string Top)> OnTheRoad =>
        from c in Cities
        where Spots.ContainsKey(c.Code)
        let spot = Spots[c.Code]
        orderby spot.Y
        select (c, Percent(spot.X, 460), Percent(spot.Y, 800));

    public static string Month(DateTime day) => day.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    private static string Percent(int part, int whole) => (100.0 * part / whole).ToString("0.##", CultureInfo.InvariantCulture);
}
