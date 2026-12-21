using RoadNa.Web.Services.Figures;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Heatmap: the busiest area and the most common problem of the last 30 days.</summary>
public sealed class PlacesSource(IDashboardService dashboard) : IBriefingSource
{
    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var areas = (await dashboard.GetHeatmapAsync()).OrderByDescending(a => a.Reports).ToList();
        var kinds = (await dashboard.GetCategoryMixAsync()).OrderByDescending(c => c.Reports).ToList();
        var total = areas.Sum(a => a.Reports);
        if (total == 0) return BriefingFigures.None(BriefingSections.Places);

        var facts = new List<BriefingFact>();
        var named = areas.Where(a => a.AreaName is not null).ToList();
        if (named.FirstOrDefault() is { } top)
        {
            var tied = named.Count > 1 && named[1].Reports == top.Reports;
            var gathers = !tied && top.Reports >= 3 && top.Reports * 3 >= total;
            facts.Add(new("P1", gathers ? BriefingLevel.Watch : BriefingLevel.Info,
                tied ? $"No area stands out: {top.AreaName} and {named[1].AreaName} have {top.Reports} of the {total} reports of the last 30 days each."
                     : $"{top.AreaName} has {top.Reports} of the {Say.Count(total, "report", "reports")} of the last 30 days, more than any other area.",
                gathers ? $"Plan the open repairs in {top.AreaName} as one round for the same crew" : null));
        }
        if (kinds.FirstOrDefault() is { } kind)
            facts.Add(new("P2", BriefingLevel.Info, $"The most common problem of the last 30 days is \"{kind.Name}\": {kind.Reports} of {Say.Count(kinds.Sum(k => k.Reports), "report", "reports")}."));

        var most = Math.Max(1, areas[0].Reports);
        return new(BriefingSections.Places, facts,
            [new("Reports, 30 days", total.ToString()), new("Areas with reports", named.Count.ToString()), new("Kinds of problem", kinds.Count.ToString())],
            "Reports by area, last 30 days",
            areas.Take(5).Select(a => new BriefingBar(a.AreaName ?? "Outside the areas", Say.Percent(a.Reports, most), a.Reports.ToString())).ToList());
    }
}
