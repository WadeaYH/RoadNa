using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;

namespace RoadNa.Web.Repositories;

/// <summary>A crew as the crew pages show it. <see cref="Members"/> counts the people besides the leader who can sign in.</summary>
public sealed record CrewData(
    int Id, string Name, int DepartmentId, string Department, int CityId, int LeaderId, string Leader, int SupervisorId, string Supervisor,
    int? VehicleId, string? VehicleKind, string? VehiclePlate, DateTime? OutOfWorkAt, string? OutOfWorkReason, DateTime? ClosedAt, int Members,
    string? LeaderPhone, string? SupervisorPhone, string? ClosedBy)
{
    public bool HasWorkingVehicle => VehicleId is not null && OutOfWorkAt is null;
}

/// <summary>A team leader or a team member of a city, with the open crew they are in (none: free).</summary>
public sealed record CrewStaff(
    int Id, string Name, string Role, bool Active, int? DepartmentId, string? JobTitle, string? Phone, int? TeamId);

public sealed record SupervisorData(int Id, string Name, int? DepartmentId, string? Phone);

public sealed record CrewJob(int TeamId, int OrderId, string Code, string Title, string? Area, string Status, string Priority, DateTime DueAt);

/// <summary>One change. <see cref="Crew"/> and <see cref="Plate"/> are the crew's name and the vehicle's plate as they are now.</summary>
public sealed record CrewHistoryLine(DateTime At, string By, string What, string? Person, string? OldValue, string? NewValue, string? Crew, string? Plate);

/// <summary>What the crew pages read, and the history they write. Every question names its city: the server never trusts the page.</summary>
public interface ICrewAdminRepository
{
    /// <summary>The open crews of a city, or its closed ones, optionally only those one supervisor checks.</summary>
    Task<List<CrewData>> ListAsync(int cityId, bool closed = false, int? supervisorId = null);
    Task<CrewData?> FindAsync(int cityId, int teamId);
    Task<List<CrewStaff>> ListStaffAsync(int cityId);
    Task<List<SupervisorData>> ListSupervisorsAsync(int cityId);
    Task<List<CrewJob>> ListOpenJobsAsync(IReadOnlyCollection<int> teamIds);
    /// <summary>The number of the newest change of each crew (0 when it has none). A page sends it back, so a second person's
    /// save is refused instead of overwriting the first.</summary>
    Task<Dictionary<int, int>> VersionsAsync(IReadOnlyCollection<int> teamIds);
    /// <summary>The same for one vehicle. A change to a vehicle that is with a crew counts for both.</summary>
    Task<int> VehicleVersionAsync(int vehicleId);
    Task<Paged<CrewHistoryLine>> PageHistoryAsync(int teamId, int page, int size);
    Task<Paged<CrewHistoryLine>> PageVehicleHistoryAsync(int vehicleId, int page, int size);
    /// <summary>When this crew last got this vehicle, or null when that was before the history began.</summary>
    Task<DateTime?> VehicleGivenAtAsync(int teamId, int vehicleId);
    /// <summary>Open and closed crews: an old record must never point at two crews with one name.</summary>
    Task<bool?> NameTakenByClosedAsync(int cityId, string name, int? exceptTeamId);
    void AddHistory(CrewHistory row);
}

public sealed class CrewAdminRepository(ApplicationDbContext db) : ICrewAdminRepository
{
    private IQueryable<CrewData> Crews(IQueryable<Team> teams, int cityId) =>
        from t in teams
        join d in db.Departments on t.DepartmentId equals d.Id
        join l in db.AppUsers on t.LeaderId equals l.Id
        join s in db.AppUsers on t.SupervisorId equals s.Id
        join v in db.Vehicles on t.VehicleId equals v.Id into vehicles
        from v in vehicles.DefaultIfEmpty()
        where d.MunicipalityId == cityId
        select new CrewData(t.Id, t.Name, d.Id, d.Name, d.MunicipalityId, l.Id, l.FullName, s.Id, s.FullName,
            t.VehicleId, v == null ? null : v.Kind, v == null ? null : v.Plate, v == null ? null : v.OutOfWorkAt, v == null ? null : v.OutOfWorkReason, t.ClosedAt,
            db.TeamMembers.Count(m => m.TeamId == t.Id && m.UserId != t.LeaderId && m.User.IsActive),
            l.PhoneNumber, s.PhoneNumber, db.AppUsers.Where(u => u.Id == t.ClosedById).Select(u => u.FullName).FirstOrDefault());

    public async Task<List<CrewData>> ListAsync(int cityId, bool closed = false, int? supervisorId = null)
    {
        var teams = closed ? db.Teams.Where(t => t.ClosedAt != null) : db.Teams.Open();
        if (supervisorId is int id) teams = teams.Where(t => t.SupervisorId == id);
        return (await Crews(teams, cityId).ToListAsync()).OrderBy(c => c.Name).ThenBy(c => c.Id).ToList();
    }

    public async Task<CrewData?> FindAsync(int cityId, int teamId) =>
        (await Crews(db.Teams.Where(t => t.Id == teamId), cityId).ToListAsync()).FirstOrDefault();

    public async Task<List<CrewStaff>> ListStaffAsync(int cityId)
    {
        var people = await (from u in db.AppUsers
                            where u.MunicipalityId == cityId && (u.Role == Statuses.AppUserRole.TeamLeader || u.Role == Statuses.AppUserRole.TeamMember)
                            join s in db.StaffMembers on u.Id equals s.UserId into staff
                            from s in staff.DefaultIfEmpty()
                            orderby u.FullName, u.Id
                            select new { u.Id, u.FullName, u.Role, u.IsActive, u.PhoneNumber, DepartmentId = s == null ? null : s.DepartmentId, JobTitle = s == null ? null : s.JobTitle })
                           .ToListAsync();
        var open = db.Teams.Open();
        var inCrew = (await (from m in db.TeamMembers
                             join t in open on m.TeamId equals t.Id
                             select new { m.UserId, m.TeamId }).ToListAsync())
            .ToDictionary(x => x.UserId, x => x.TeamId);
        // A leader always has a member row; the leader column is read too, so an old row cannot make a leader look free.
        foreach (var t in await open.Select(t => new { t.Id, t.LeaderId }).ToListAsync()) inCrew[t.LeaderId] = t.Id;
        return people.Select(u => new CrewStaff(u.Id, u.FullName, u.Role, u.IsActive, u.DepartmentId, CrewText.JobTitle(u.JobTitle), u.PhoneNumber,
            inCrew.TryGetValue(u.Id, out var team) ? team : null)).ToList();
    }

    public async Task<List<SupervisorData>> ListSupervisorsAsync(int cityId) =>
        (await (from u in db.AppUsers
                where u.MunicipalityId == cityId && u.Role == Statuses.AppUserRole.Supervisor && u.IsActive
                join s in db.StaffMembers on u.Id equals s.UserId into staff
                from s in staff.DefaultIfEmpty()
                orderby u.FullName, u.Id
                select new { u.Id, u.FullName, DepartmentId = s == null ? null : s.DepartmentId, u.PhoneNumber }).ToListAsync())
        .Select(x => new SupervisorData(x.Id, x.FullName, x.DepartmentId, x.PhoneNumber)).ToList();

    public async Task<List<CrewJob>> ListOpenJobsAsync(IReadOnlyCollection<int> teamIds) =>
        (await (from w in db.WorkOrders
                join due in db.WorkOrderDue on w.Id equals due.WorkOrderId   // the deadline with any extension
                join r in db.Reports on w.ReportId equals r.Id
                join a in db.Areas on r.AreaId equals a.Id into areas
                from a in areas.DefaultIfEmpty()
                where teamIds.Contains(w.TeamId) && Statuses.OpenWorkOrderStatuses.Contains(w.Status)
                orderby w.QueuePosition, w.CreatedAt
                select new { w.TeamId, w.Id, w.Code, r.Title, Area = a.Name, w.Status, r.Priority, due.DueAt }).ToListAsync())
        .Select(x => new CrewJob(x.TeamId, x.Id, x.Code, x.Title, x.Area, x.Status, x.Priority, x.DueAt)).ToList();

    public async Task<Dictionary<int, int>> VersionsAsync(IReadOnlyCollection<int> teamIds)
    {
        var newest = await db.CrewHistory.Where(h => h.TeamId != null && teamIds.Contains(h.TeamId.Value))
            .GroupBy(h => h.TeamId!.Value).Select(g => new { g.Key, Id = g.Max(h => h.Id) }).ToDictionaryAsync(x => x.Key, x => x.Id);
        return teamIds.Distinct().ToDictionary(id => id, id => newest.GetValueOrDefault(id));
    }

    public async Task<int> VehicleVersionAsync(int vehicleId) =>
        await db.CrewHistory.Where(h => h.VehicleId == vehicleId).MaxAsync(h => (int?)h.Id) ?? 0;

    public Task<DateTime?> VehicleGivenAtAsync(int teamId, int vehicleId) =>
        db.CrewHistory.Where(h => h.TeamId == teamId && h.VehicleId == vehicleId && h.What == Statuses.CrewChange.VehicleGiven).MaxAsync(h => (DateTime?)h.ChangedAt);

    public Task<Paged<CrewHistoryLine>> PageHistoryAsync(int teamId, int page, int size) => PageLinesAsync(db.CrewHistory.Where(h => h.TeamId == teamId), page, size);

    public Task<Paged<CrewHistoryLine>> PageVehicleHistoryAsync(int vehicleId, int page, int size) => PageLinesAsync(db.CrewHistory.Where(h => h.VehicleId == vehicleId), page, size);

    private async Task<Paged<CrewHistoryLine>> PageLinesAsync(IQueryable<CrewHistory> lines, int page, int size)
    {
        var rows = await (from h in lines
                          join author in db.AppUsers on h.ChangedById equals author.Id
                          join person in db.AppUsers on h.UserId equals (int?)person.Id into people
                          from person in people.DefaultIfEmpty()
                          orderby h.ChangedAt descending, h.Id descending
                          select new
                          {
                              h.ChangedAt, By = author.FullName, h.What, Person = person == null ? null : person.FullName, h.OldValue, h.NewValue,
                              Crew = db.Teams.Where(t => t.Id == h.TeamId).Select(t => t.Name).FirstOrDefault(),
                              Plate = db.Vehicles.Where(v => v.Id == h.VehicleId).Select(v => v.Plate).FirstOrDefault(),
                          })
                         .ToPagedAsync(page, size);
        return rows.With(rows.Items.Select(x => new CrewHistoryLine(x.ChangedAt, x.By, x.What, x.Person, x.OldValue, x.NewValue, x.Crew, x.Plate)).ToList());
    }

    public async Task<bool?> NameTakenByClosedAsync(int cityId, string name, int? exceptTeamId)
    {
        var same = await (from t in db.Teams
                          join d in db.Departments on t.DepartmentId equals d.Id
                          where d.MunicipalityId == cityId && t.Name == name && t.Id != (exceptTeamId ?? 0)
                          select t.ClosedAt).ToListAsync();
        return same.Count == 0 ? null : same.All(closedAt => closedAt != null);
    }

    public void AddHistory(CrewHistory row) => db.CrewHistory.Add(row);
}
