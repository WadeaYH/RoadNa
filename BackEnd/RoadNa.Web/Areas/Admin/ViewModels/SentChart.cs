using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Areas.Admin.ViewModels;

/// <summary>"What happened to reports" on the Archive. <paramref name="Shown"/> is the group whose reports the list shows now, or null.</summary>
public sealed record SentChart(SentMonth Data, string? Shown, bool WholeCity)
{
    public const string MonthFormat = "yyyy-MM";
    public SentFlow Flow { get; } = new(Data.Groups.Select(g => g.Reports).ToList());

    public static string Value(DateOnly month) => month.ToString(MonthFormat, CultureInfo.InvariantCulture);
    public static DateOnly? Read(string? month) =>
        DateOnly.TryParseExact(month, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>"December", and "December 2025" for another year.</summary>
    public static string Name(DateOnly month, DateTime nowUtc) => month.ToString(month.Year == AmmanTime.Today(nowUtc).Year ? "MMMM" : "MMMM yyyy", CultureInfo.InvariantCulture);
    public string MonthYear => Data.Month.ToString("MMM yyyy", CultureInfo.InvariantCulture);

    public string? Before => Data.Month > SentMonth.Earliest ? Value(Data.Month.AddMonths(-1)) : null;
    public string? After => Data.IsThisMonth ? null : Value(Data.Month.AddMonths(1));

    /// <summary>The list with exactly the reports of this group, so it finds as many as the chart says. Null when the Archive has none of them.</summary>
    public string? Link(SentGroup group) => group.Outcome is null ? null : $"/admin/archive?outcome={group.Outcome}&month={Value(Data.Month)}&sent=1";
    public string Share(SentGroup group) => (100.0 * group.Reports / Data.Total).ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>
/// The flow of the chart on a wide screen (design 05-01): one bar with every report at the left, and a band to each group at the right.
/// A band is as thick as its share. A thin one still gets a row that is high enough for its words.
/// </summary>
public sealed class SentFlow
{
    public const int Width = 1000;
    private const double Row = 30, Gap = 8, Thin = 2;

    /// <summary>One group: the height of its row, the height of its bar in % of that row, and the band that leads to it.</summary>
    public sealed record Band(double Row, double BarShare, string Path);

    public int Height { get; }
    public IReadOnlyList<Band> Bands { get; }
    /// <summary>The bar at the left, in % of the height.</summary>
    public double Top { get; }
    public double Tall { get; }

    public SentFlow(IReadOnlyList<int> groups)
    {
        double total = groups.Sum();
        Height = Math.Max(150, groups.Count * 38);
        if (total == 0) { Bands = []; return; }

        // How high the bar with all reports is: what the small rows leave, shared by the others.
        var small = new bool[groups.Count];
        double all;
        while (true)
        {
            all = (Height - groups.Select((_, i) => small[i] ? Row : Gap).Sum()) / (groups.Where((_, i) => !small[i]).Sum() / total);
            var more = Enumerable.Range(0, groups.Count).Where(i => !small[i] && groups[i] / total * all + Gap < Row).ToList();
            if (more.Count == 0) break;
            more.ForEach(i => small[i] = true);
        }

        var rows = groups.Select((n, i) => small[i] ? Row : n / total * all + Gap).ToList();
        var from = (rows[0] - groups[0] / total * all) / 2;      // the first band goes straight across
        (Top, Tall) = (100 * from / Height, 100 * all / Height);
        var bands = new List<Band>();
        var row = 0.0;
        for (var i = 0; i < groups.Count; i++)
        {
            var share = groups[i] / total * all;
            var bar = Math.Max(Thin, share);
            var to = row + (rows[i] - bar) / 2;
            bands.Add(new Band(rows[i], 100 * bar / rows[i],
                FormattableString.Invariant($"M0 {from:0.#}C450 {from:0.#} 550 {to:0.#} {Width} {to:0.#}V{to + bar:0.#}C550 {to + bar:0.#} 450 {from + share:0.#} 0 {from + share:0.#}Z")));
            from += share;
            row += rows[i];
        }
        Bands = bands;
    }
}
