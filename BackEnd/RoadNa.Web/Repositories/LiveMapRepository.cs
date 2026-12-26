using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A crew as the live map and City mode draw it: its people, its vehicle and the jobs it still has to do, in route order.</summary>
public sealed record CrewRow(
    int TeamId, int MunicipalityId, string Name, string Department, string? VehicleKind, string? Plate,
    string Leader, IReadOnlyList<string> Members, string Supervisor, IReadOnlyList<string> Plan, string? Doing, string? Emergency, bool HasWorkingVehicle);

/// <summary>A report pin: where it is, which department fixes it, and its stage.</summary>
public sealed record PinRow(
    int Id, string Reference, int MunicipalityId, string Title, string? Area, string? Address, string Department,
    decimal Lat, decimal Lng, string Stage, string Priority, string Category, DateTime CreatedAt, DateTime? ClosedAt, int? JobId = null);

public interface ILiveMapRepository
{
    Task<List<CrewRow>> ListCrewsAsync();
    /// <summary>
    /// Open reports plus the ones closed since a date: at most <paramref name="take"/>, and how many there are in all. The reports
    /// a crew has a job for come first, then the other open ones, then the fixed ones. With <paramref name="categoryId"/> only that
    /// kind of problem is listed, but a crew's jobs stay, or the crew would look free.
    /// </summary>
    Task<(List<PinRow> Items, int Total, int Open)> ListPinsAsync(DateTime closedSince, int take, int? categoryId = null);
}

/// <summary>Read-only queries for the two map views. The city filter on reports and departments keeps each city to its own rows.</summary>
public sealed class LiveMapRepository(ApplicationDbContext db) : ILiveMapRepository
{
    // A job a crew still has in front of it (a sent-back job too: the crew must do it again).
    private static readonly string[] OpenOrder =
    [
        Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Arrived,
        Statuses.WorkOrderStatus.InProgress, Statuses.WorkOrderStatus.SentBack,
    ];

    // The crew is out on this job right now.
    private static readonly string[] Busy =
        [Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.InProgress];

    public async Task<List<CrewRow>> ListCrewsAsync()
    {
        var teams = await (from t in db.Teams.Open()
                           join d in db.Departments on t.DepartmentId equals d.Id
                           join l in db.AppUsers on t.LeaderId equals l.Id
                           join s in db.AppUsers on t.SupervisorId equals s.Id
                           join v in db.Vehicles on t.VehicleId equals v.Id into vs
                           from v in vs.DefaultIfEmpty()
                           orderby d.Name, t.Name
                           select new { t.Id, d.MunicipalityId, t.Name, Department = d.Name, Kind = v == null ? null : v.Kind, Plate = v == null ? null : v.Plate, Works = v != null && v.OutOfWorkAt == null, Leader = l.FullName, Supervisor = s.FullName })
                          .ToListAsync();
        var ids = teams.Select(t => t.Id).ToList();

        // Two small queries instead of one grouped join (EF cannot translate a group over a left join).
        // The leader has a team_member row too, but is shown on their own.
        var members = await (from m in db.TeamMembers
                             join t in db.Teams on m.TeamId equals t.Id
                             join u in db.AppUsers on m.UserId equals u.Id
                             where ids.Contains(m.TeamId) && m.UserId != t.LeaderId
                             orderby u.FullName
                             select new { m.TeamId, u.FullName }).ToListAsync();
        // The job the crew is on (on the way, arrived, working) comes first, then the queue.
        var plans = await (from w in db.WorkOrders
                           join r in db.Reports on w.ReportId equals r.Id
                           where ids.Contains(w.TeamId) && OpenOrder.Contains(w.Status)
                           orderby (Busy.Contains(w.Status) ? 0 : 1), w.QueuePosition, w.CreatedAt
                           select new { w.TeamId, r.Reference, w.Status, r.Priority }).ToListAsync();

        return teams.Select(t =>
        {
            var mine = plans.Where(p => p.TeamId == t.Id).ToList();
            return new CrewRow(t.Id, t.MunicipalityId, t.Name, t.Department, t.Kind, t.Plate, t.Leader,
                members.Where(m => m.TeamId == t.Id).Select(m => m.FullName).ToList(), t.Supervisor,
                mine.Select(p => p.Reference).ToList(), mine.FirstOrDefault()?.Status,
                Emergency: mine.FirstOrDefault(p => p.Status == Statuses.WorkOrderStatus.Assigned && p.Priority == Statuses.ReportPriority.Critical)?.Reference,
                HasWorkingVehicle: t.Works);
        }).ToList();
    }

    public async Task<(List<PinRow> Items, int Total, int Open)> ListPinsAsync(DateTime closedSince, int take, int? categoryId = null)
    {
        var onCrew = db.WorkOrders.Where(w => OpenOrder.Contains(w.Status)).Select(w => w.ReportId);
        var shown = from r in db.Reports
                    join c in db.ReportClosed on r.Id equals c.ReportId into closed
                    from c in closed.DefaultIfEmpty()
                    where Statuses.OpenReportStages.Contains(r.Stage) || (r.Stage == Statuses.ReportStage.Closed && c.ClosedAt >= closedSince)
                    select new { Report = r, ClosedAt = (DateTime?)c.ClosedAt };
        if (categoryId is int kind) shown = shown.Where(x => x.Report.CategoryId == kind || onCrew.Contains(x.Report.Id));

        var total = await shown.CountAsync();
        var open = await shown.CountAsync(x => x.Report.Stage != Statuses.ReportStage.Closed);
        var rows = await (from x in shown
                          let r = x.Report
                          join a in db.Areas on r.AreaId equals a.Id into areas
                          from a in areas.DefaultIfEmpty()
                          join k in db.Categories on r.CategoryId equals k.Id
                          orderby onCrew.Contains(r.Id) ? 0 : r.Stage == Statuses.ReportStage.Closed ? 2 : 1, r.CreatedAt descending, r.Id descending
                          select new { r.Id, r.Reference, r.MunicipalityId, r.CategoryId, r.Title, Area = a.Name, r.Address, r.Lat, r.Lng, r.Stage, r.Priority, Category = k.Name, r.CreatedAt, x.ClosedAt,
                              JobId = db.WorkOrders.Where(w => w.ReportId == r.Id).Max(w => (int?)w.Id) })
                         .Take(take).ToListAsync();

        // Which department fixes which category, per city (the routing table the reviewer uses).
        var routing = await (from dc in db.DepartmentCategories
                             join d in db.Departments on dc.DepartmentId equals d.Id
                             select new { dc.MunicipalityId, dc.CategoryId, d.Name }).ToListAsync();
        var departmentOf = routing.ToDictionary(x => (x.MunicipalityId, x.CategoryId), x => x.Name);

        return (rows.Select(r => new PinRow(r.Id, r.Reference, r.MunicipalityId, r.Title, r.Area, r.Address,
            departmentOf.GetValueOrDefault((r.MunicipalityId, r.CategoryId), "Not routed yet"),
            r.Lat, r.Lng, r.Stage, r.Priority, r.Category, r.CreatedAt, r.ClosedAt, r.JobId)).ToList(), total, open);
    }
}
