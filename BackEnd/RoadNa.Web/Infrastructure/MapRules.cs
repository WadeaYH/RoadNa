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

    /// <summary>
    /// A full map keeps the open reports before the fixed ones. When every open report is on it, it says that;
    /// null when an open one is missing too, or nothing is.
    /// </summary>
    public static string? OnlyFixedLeftOut(int shown, int total, int open, int openShown, bool oneKind = false)
    {
        var left = total - shown;
        if (left <= 0 || open == 0 || openShown < open) return null;
        var also = oneKind ? " of this kind, and the jobs crews have now," : "";
        var all = open == 1 ? $"The open report{also} is shown" : $"All {open:N0} open reports{also} are shown";
        return $"{all}. {left:N0} fixed {(left == 1 ? "one is" : "ones are")} not.";
    }
}
