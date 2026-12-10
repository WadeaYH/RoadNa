namespace RoadNa.Web.Infrastructure;

/// <summary>
/// Status values stored in the database. The CHECK constraints use the same words.
/// The full list for every column (ReportStage, WorkOrderStatus, ...) is in Statuses.Values.cs.
/// </summary>
public static partial class Statuses
{
    public const string MunicipalitySetup = "setup";
    public const string MunicipalityLive = "live";
}
