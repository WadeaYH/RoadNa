using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A report the search found. <see cref="WorkOrderId"/> is the crew's job on it, for a crew's own search.</summary>
public sealed record FoundReport(string Reference, string Title, string? Area, string Stage, int? WorkOrderId, int? SupervisorId);
public sealed record FoundCrew(int TeamId, string Name, string Department, int SupervisorId);
public sealed record FoundVehicle(int Id, int DepartmentId, string Plate, string Kind, bool Works, int? TeamId, string? TeamName, int? SupervisorId);

/// <summary>
/// What the staff search reads. Reports, crews and vehicles all carry the city filter, so a person only ever finds
/// their own city's rows (the super admin: the working city, or every city).
/// </summary>
public interface ISearchRepository
{
    /// <summary>By number, title or area. The report with exactly that number comes first, then the newest.</summary>
    Task<List<FoundReport>> ReportsAsync(string words, int take);
    /// <summary>The same, among one crew's own jobs only.</summary>
    Task<List<FoundReport>> CrewJobsAsync(int teamId, string words, int take);
    Task<List<FoundCrew>> CrewsAsync(string words, int take);
    /// <summary><paramref name="plate"/> has no spaces or dashes; the plates are compared the same way.</summary>
    Task<List<FoundVehicle>> VehiclesAsync(string plate, int take);
}

public sealed class SearchRepository(ApplicationDbContext db) : ISearchRepository
{
    public Task<List<FoundReport>> ReportsAsync(string words, int take) =>
        (from r in Named(db.Reports, words)
         orderby r.Reference == words descending, r.CreatedAt descending
         select new FoundReport(r.Reference, r.Title, r.Area == null ? null : r.Area.Name, r.Stage, null,
             // Whose check it waits for: the supervisor of the crew on its newest job
             db.WorkOrders.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => (int?)w.Team.SupervisorId).FirstOrDefault()))
        .Take(take).ToListAsync();

    public Task<List<FoundReport>> CrewJobsAsync(int teamId, string words, int take)
    {
        // A job the crew gave back is no longer theirs
        var theirs = db.WorkOrders.Where(w => w.TeamId == teamId && w.Status != Statuses.WorkOrderStatus.Returned);
        return (from r in Named(db.Reports, words)
                where theirs.Any(w => w.ReportId == r.Id)
                orderby r.Reference == words descending, r.CreatedAt descending
                select new FoundReport(r.Reference, r.Title, r.Area == null ? null : r.Area.Name, r.Stage,
                    theirs.Where(w => w.ReportId == r.Id).OrderByDescending(w => w.Id).Select(w => (int?)w.Id).FirstOrDefault(), null))
            .Take(take).ToListAsync();
    }

    // By the number as typed, or by the words of the title and the area.
    private static IQueryable<Report> Named(IQueryable<Report> reports, string words) =>
        reports.WhereFound(words, r => r.Reference.Contains(words),
            part => r => NameSearch.Folded(r.Title).Contains(part) || NameSearch.Folded(r.Area!.Name).Contains(part));

    public Task<List<FoundCrew>> CrewsAsync(string words, int take) =>
        db.Teams.Open().WhereFound(words, null, part => t => NameSearch.Folded(t.Name).Contains(part)).OrderBy(t => t.Name)
            .Select(t => new FoundCrew(t.Id, t.Name, t.Department.Name, t.SupervisorId)).Take(take).ToListAsync();

    public Task<List<FoundVehicle>> VehiclesAsync(string plate, int take)
    {
        var open = db.Teams.Open();
        return db.Vehicles.Where(v => v.Plate.Replace("-", "").Replace(" ", "").Contains(plate)).OrderBy(v => v.Plate)
            .Select(v => new FoundVehicle(v.Id, v.DepartmentId, v.Plate, v.Kind, v.OutOfWorkAt == null,
                open.Where(t => t.VehicleId == v.Id).Select(t => (int?)t.Id).FirstOrDefault(),
                open.Where(t => t.VehicleId == v.Id).Select(t => t.Name).FirstOrDefault(),
                open.Where(t => t.VehicleId == v.Id).Select(t => (int?)t.SupervisorId).FirstOrDefault()))
            .Take(take).ToListAsync();
    }
}
