namespace RoadNa.Web.Infrastructure;

/// <summary>The words and chip colours the crew and supervisor screens use for a work order's status.</summary>
public static class WorkStatusText
{
    public static string Label(string status) => status switch
    {
        Statuses.WorkOrderStatus.Assigned => "New task",
        Statuses.WorkOrderStatus.OnWay => "On the way",
        Statuses.WorkOrderStatus.Arrived => "On site",
        Statuses.WorkOrderStatus.InProgress => "Working",
        Statuses.WorkOrderStatus.SentBack => "Sent back",
        Statuses.WorkOrderStatus.Checking => "Waiting for check",
        Statuses.WorkOrderStatus.Approved => "Approved",
        Statuses.WorkOrderStatus.Returned => "Returned to the reviewer",
        _ => status,
    };

    /// <summary>The chip class suffix: <c>chip--{tone}</c>.</summary>
    public static string Tone(string status) => status switch
    {
        Statuses.WorkOrderStatus.Assigned => "submitted",
        Statuses.WorkOrderStatus.OnWay or Statuses.WorkOrderStatus.Arrived => "assigned",
        Statuses.WorkOrderStatus.InProgress => "progress",
        Statuses.WorkOrderStatus.SentBack => "critical",
        Statuses.WorkOrderStatus.Checking => "validated",
        Statuses.WorkOrderStatus.Approved => "resolved",
        _ => "reopened",
    };
}
