using System.Linq.Expressions;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>When a crew can take another job. One rule for the server, the review screen, both maps and the dashboard.</summary>
public static class CrewRules
{
    /// <summary>A critical job the crew has not set out for yet: the crew is going to an emergency.</summary>
    public static readonly Expression<Func<WorkOrder, bool>> IsEmergencyAhead =
        w => w.Status == Statuses.WorkOrderStatus.Assigned && w.Report.Priority == Statuses.ReportPriority.Critical;

    /// <summary>A job that keeps its crew from taking another one: it is out on it, or it is an emergency ahead.</summary>
    public static readonly Expression<Func<WorkOrder, bool>> KeepsCrew =
        w => Statuses.BusyWorkOrderStatuses.Contains(w.Status)
             || (w.Status == Statuses.WorkOrderStatus.Assigned && w.Report.Priority == Statuses.ReportPriority.Critical);

    public const string EmergencyLabel = "Going to an emergency";
}
