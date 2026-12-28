using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Services.Figures;

/// <summary>
/// One answer to "What happened to reports". <paramref name="Outcome"/> is the same group in the Archive list (?outcome=),
/// or null for reports that are still open: the Archive has none of those.
/// </summary>
public sealed record SentGroup(string Key, string Name, string? Outcome, int Reports)
{
    public const string Work = "work";

    /// <summary>The groups in the order the chart shows them, each with its stages. Every stage stands in exactly one, so the groups add up to the total.</summary>
    public static readonly IReadOnlyList<(string Key, string Name, string? Outcome, string[] Stages)> All =
    [
        ("fixed", OutcomeText.Of("fixed"), "fixed", [Statuses.ReportStage.Closed]),
        (Work, "In work", null, [Statuses.ReportStage.Waiting, Statuses.ReportStage.Assigned, Statuses.ReportStage.InProgress, Statuses.ReportStage.Checking]),
        ("review", "Waiting for review", null, [Statuses.ReportStage.Review]),
        ("same", OutcomeText.Of("merged"), "merged", [Statuses.ReportStage.Merged]),
        ("down", OutcomeText.Of("rejected"), "rejected", [Statuses.ReportStage.Rejected]),
        ("back", "Withdrawn by the resident", "withdrawn", [Statuses.ReportStage.Withdrawn]),
    ];
}

/// <summary>The reports sent in one month of Jordan and where each of them stands now. A group without reports is left out.</summary>
public sealed record SentMonth(DateOnly Month, bool IsThisMonth, IReadOnlyList<SentGroup> Groups)
{
    /// <summary>No month before this one can be opened.</summary>
    public static readonly DateOnly Earliest = new(DayEnd.Earliest.Year, DayEnd.Earliest.Month, 1);
    public int Total => Groups.Sum(g => g.Reports);

    /// <summary>The first day of the asked month. No month, a coming one or a very old one: this month.</summary>
    public static DateOnly Of(DateOnly? asked, DateTime nowUtc)
    {
        var today = AmmanTime.Today(nowUtc);
        var now = new DateOnly(today.Year, today.Month, 1);
        return asked is { } day && new DateOnly(day.Year, day.Month, 1) is var month && month >= Earliest && month <= now ? month : now;
    }

    /// <summary>Its first moment and the first moment of the next month, as UTC.</summary>
    public static (DateTime From, DateTime Until) Range(DateOnly month) =>
        (AmmanTime.ToUtc(month.ToDateTime(TimeOnly.MinValue)), AmmanTime.ToUtc(month.AddMonths(1).ToDateTime(TimeOnly.MinValue)));

    public static SentMonth From(DateOnly month, DateTime nowUtc, IReadOnlyDictionary<string, int> stages) =>
        new(month, month == Of(null, nowUtc), SentGroup.All.Select(g => new SentGroup(g.Key, g.Name, g.Outcome, g.Stages.Sum(s => stages.GetValueOrDefault(s))))
            .Where(g => g.Reports > 0).ToList());
}
