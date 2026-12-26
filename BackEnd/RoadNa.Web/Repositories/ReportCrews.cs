using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Repositories;

internal static class ReportCrews
{
    /// <summary>Only the reports whose crew has this supervisor; null = every report. The crew of a report is the one on its last job, as in the Archive.</summary>
    public static IQueryable<Report> OfSupervisor(this IQueryable<Report> reports, ApplicationDbContext db, int? supervisorId) =>
        supervisorId is not int id ? reports
            : reports.Where(r => db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => (int?)w.Team.SupervisorId).FirstOrDefault() == id);
}
