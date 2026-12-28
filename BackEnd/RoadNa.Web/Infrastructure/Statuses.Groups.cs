namespace RoadNa.Web.Infrastructure;

// Groups of status words that mean the same thing in several places ("still being worked on").
// They match the filtered index and the views in DataBase/database-data.js.
public static partial class Statuses
{
    /// <summary>A report that is not finished: it still needs someone's work.</summary>
    public static readonly string[] OpenReportStages =
        [ReportStage.Review, ReportStage.Waiting, ReportStage.Assigned, ReportStage.InProgress, ReportStage.Checking];

    /// <summary>A work order that is not finished. A report can have only one of these at a time.</summary>
    public static readonly string[] OpenWorkOrderStatuses =
        [WorkOrderStatus.Assigned, WorkOrderStatus.OnWay, WorkOrderStatus.Arrived, WorkOrderStatus.InProgress, WorkOrderStatus.Checking, WorkOrderStatus.SentBack];

    /// <summary>The jobs a crew still has to do: every open one but those that wait for a check. "Open" on Team tasks and in "Load by department".</summary>
    public static readonly string[] TodoWorkOrderStatuses =
        [WorkOrderStatus.SentBack, WorkOrderStatus.Assigned, WorkOrderStatus.OnWay, WorkOrderStatus.Arrived, WorkOrderStatus.InProgress];

    /// <summary>A crew is busy while its order is on the way, on site or being worked (the same rule as vw_team_status). Whether it can take another job is in CrewRules.</summary>
    public static readonly string[] BusyWorkOrderStatuses =
        [WorkOrderStatus.OnWay, WorkOrderStatus.Arrived, WorkOrderStatus.InProgress];
}
