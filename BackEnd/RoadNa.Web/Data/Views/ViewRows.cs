namespace RoadNa.Web.Data.Views;

// One class per SQL view of the database design ("worked-out figures"). They are read-only and have no key.
// A view has no city of its own and the city filter does not reach it: always join it to a filtered table (report, work order, team...).

/// <summary>vw_department_money: a department's budget for a year (with transfers) and what was spent.</summary>
public class DepartmentMoneyRow
{
    public int DepartmentId { get; set; }
    public short Year { get; set; }
    public decimal Budget { get; set; }
    public decimal Spent { get; set; }
}

/// <summary>vw_work_order_due: the deadline now (newest extension or the order's own) and how many times it was sent back.</summary>
public class WorkOrderDueRow
{
    public int WorkOrderId { get; set; }
    public DateTime DueAt { get; set; }
    public int ReworkCount { get; set; }
}

/// <summary>vw_team_status: busy when a job is on the way, on site or in progress, otherwise free.</summary>
public class TeamStatusRow
{
    public int TeamId { get; set; }
    public int MunicipalityId { get; set; }
    public string Status { get; set; } = "";
}

/// <summary>vw_volunteer_ad_places: how many places an ad has and how many are taken by accepted applications.</summary>
public class VolunteerAdPlacesRow
{
    public int AdId { get; set; }
    public int Spots { get; set; }
    public int Filled { get; set; }
}

/// <summary>vw_report_closed: when a report was closed.</summary>
public class ReportClosedRow
{
    public int ReportId { get; set; }
    public DateTime ClosedAt { get; set; }
}
