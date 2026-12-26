namespace RoadNa.Web.Infrastructure;

/// <summary>The five columns of the Work board, left to right. The words are the ones of the report pins (js/map-pins.js), so a column and a pin share their colour.</summary>
public static class WorkColumn
{
    public const string Review = "review";
    public const string Waiting = "waiting";
    public const string Fixing = "progress";
    public const string Check = "check";
    public const string Done = "fixed";

    public static readonly string[] All = [Review, Waiting, Fixing, Check, Done];

    /// <summary>These reports have no crew yet, so they belong to nobody's crews: whoever may open the board sees all of the city.</summary>
    public static bool HasNoCrew(string column) => column is Review or Waiting;
}
