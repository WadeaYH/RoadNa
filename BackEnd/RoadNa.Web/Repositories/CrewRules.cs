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

    /// <summary>A note wherever a job is given. It never stops the job.</summary>
    public const string NoVehicleLabel = "No working vehicle";

    /// <summary>A crew is a leader and at least this many other people.</summary>
    public const int MinMembers = 2;

    /// <summary>"Needs 1 more member" for a crew that is short (it keeps working), else null. <paramref name="members"/> counts
    /// the people besides the leader who can sign in.</summary>
    public static string? NeedsMembers(int members) => (MinMembers - members) switch
    {
        <= 0 => null,
        1 => "Needs 1 more member",
        var missing => $"Needs {missing} more members",
    };

    /// <summary>Everything that changes who is in a city's crews, or gives them a job, waits for the same lock.</summary>
    public static string LockName(int cityId) => $"crews-{cityId}";

    /// <summary>A crew that has not been closed. Everything that asks who is in, or leads, a crew now goes through this
    /// (<see cref="Open"/> in a query). It is not a global filter: old jobs, the archive and the history still show a closed crew's name.</summary>
    public static readonly Expression<Func<Team, bool>> IsOpen = t => t.ClosedAt == null;

    public static IQueryable<Team> Open(this IQueryable<Team> teams) => teams.Where(IsOpen);
}
