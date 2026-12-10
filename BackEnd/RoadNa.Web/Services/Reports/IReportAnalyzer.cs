using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Reports;

/// <summary>What the analyzer thinks of a new report. It is advice: a reviewer can change it.</summary>
public sealed record ReportAnalysis(int? CategoryId, string Priority, string Summary);

/// <summary>
/// Step 2 of the main flow: classify and prioritise a new report.
/// Today a simple keyword version does it; Phase 6 adds a second class that calls the AI service,
/// and the one line in ServiceModule is the only thing that changes (Strategy pattern).
/// </summary>
public interface IReportAnalyzer
{
    Task<ReportAnalysis> AnalyzeAsync(string title, string description, IReadOnlyCollection<string> flags, IReadOnlyList<Category> categories);
}

public sealed class KeywordReportAnalyzer : IReportAnalyzer
{
    public Task<ReportAnalysis> AnalyzeAsync(string title, string description, IReadOnlyCollection<string> flags, IReadOnlyList<Category> categories)
    {
        var text = $"{title} {description}".ToLowerInvariant();

        // The category with the most matching keywords wins; none matching means "unknown", the resident picks.
        var best = categories
            .Select(c => (Category: c, Hits: (c.Keywords ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Count(text.Contains)))
            .Where(x => x.Hits > 0).OrderByDescending(x => x.Hits).FirstOrDefault();

        // Near a school, or more than one danger ticked: high. One danger: medium. Nothing: low.
        var priority = flags.Contains(Statuses.ReportFlagFlag.School) || flags.Count >= 2 ? Statuses.ReportPriority.High
            : flags.Count == 1 ? Statuses.ReportPriority.Medium
            : Statuses.ReportPriority.Low;

        var summary = title.Length <= 120 ? title : title[..120];
        return Task.FromResult(new ReportAnalysis(best.Category?.Id, priority, summary));
    }
}
