namespace RoadNa.Web.Infrastructure;

/// <summary>Where a staff member goes to see a report: the page for where it is now, among the pages their role may open.</summary>
public static class StaffPages
{
    // A reviewer has no Check work or Deadlines page, so a job that is under way opens on the map for them.
    public static string ForReport(string reference, string stage, int? supervisorId, string role, int? userId)
    {
        var number = Uri.EscapeDataString(reference);
        var reviewer = role == Statuses.AppUserRole.Reviewer;
        return stage switch
        {
            Statuses.ReportStage.Review or Statuses.ReportStage.Waiting => $"/admin/review-assign?q={number}",
            Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking when reviewer => $"/admin/ops-map?q={number}",
            // Check work lists a supervisor's own crews only; any other job is found on Deadlines
            Statuses.ReportStage.Checking when role != Statuses.AppUserRole.Supervisor || supervisorId == userId => $"/admin/check-work?q={number}",
            Statuses.ReportStage.Assigned or Statuses.ReportStage.InProgress or Statuses.ReportStage.Checking => $"/admin/sla-orders?q={number}",
            _ => $"/admin/archive?q={number}",
        };
    }
}
