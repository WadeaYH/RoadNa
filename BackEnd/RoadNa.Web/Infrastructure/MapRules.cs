namespace RoadNa.Web.Infrastructure;

/// <summary>What the maps show, the same for all of them.</summary>
public static class MapRules
{
    /// <summary>A fixed report stays on every map this long, so neighbours see the repair, then it is only in the archive.</summary>
    public const int FixedDays = 30;

    /// <summary>The most pins one map draws. A map that has more says so and offers a filter.</summary>
    public const int Pins = 500;

    /// <summary>Stages of a report that turned out not to be a problem of its own: the heat map and the busiest areas leave them out.</summary>
    public static readonly string[] NotCounted =
        [Statuses.ReportStage.Rejected, Statuses.ReportStage.Merged, Statuses.ReportStage.Withdrawn];
}
