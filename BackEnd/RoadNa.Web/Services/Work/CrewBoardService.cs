using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Web.Services.Work;

/// <summary>What a crew is doing, read from its open jobs.</summary>
public enum CrewState { OnTheWay, OnTheJob, Checking, Free }

/// <summary>One crew on the board. <see cref="Job"/> is the job that gives the state, or for a free crew the next one.
/// <see cref="Needs"/> is "Needs 1 more member" for a short crew.</summary>
public sealed record CrewCard(CrewData Crew, string? Needs, CrewState State, CrewJob? Job);

/// <summary>The open crews, or one page of the closed ones.</summary>
public sealed record CrewsBoard(bool Closed, bool Everything, IReadOnlyList<CrewCard> Crews, Paged<CrewCard>? Page, int Open, int ClosedCount, int Short);

public sealed record CrewSeat(int Id, string Name, string? JobTitle, string? Phone, bool Active, bool IsLeader);

public sealed record VehicleChoice(int Id, string Kind, string Plate, int DepartmentId);

public sealed record DepartmentChoice(int Id, string Name);

public sealed record CrewSheet(
    CrewData Crew, string? Needs, CrewState State, CrewJob? Job, bool Everything, int Version,
    IReadOnlyList<CrewSeat> People, IReadOnlyList<CrewJob> Jobs, Paged<CrewHistoryLine> History,
    IReadOnlyList<CrewStaff> FreeLeaders, IReadOnlyList<CrewStaff> FreeMembers, IReadOnlyList<SupervisorData> Supervisors,
    IReadOnlyList<VehicleChoice> FreeVehicles);

public sealed record NewCrewSheet(
    IReadOnlyList<DepartmentChoice> Departments, IReadOnlyList<CrewStaff> Leaders, IReadOnlyList<CrewStaff> Members,
    IReadOnlyList<SupervisorData> Supervisors, IReadOnlyList<VehicleChoice> Vehicles);

/// <summary><see cref="Started"/>: a job of theirs is under way, so moving someone is worth a second look.</summary>
public sealed record CrewOption(int Id, string Name, int DepartmentId, int SupervisorId, int LeaderId, int Members, int Version, bool Started);

public sealed record PersonRow(CrewStaff Person, string Department, bool IsLeader, string? Crew);

public sealed record PeopleBoard(
    Paged<PersonRow> People, IReadOnlyList<PersonRow> Everyone, IReadOnlyList<CrewOption> Crews, bool Everything, int Total, int Free);

/// <summary>What the crew pages show. A supervisor sees the crews they check, the city manager and super admin all of the city's.</summary>
public interface ICrewBoardService
{
    Task<CrewsBoard?> GetListAsync(int actorId, bool closed, int page);
    /// <summary>Null when there is no such crew for this person.</summary>
    Task<CrewSheet?> GetCrewAsync(int actorId, int teamId, int historyPage);
    /// <summary>Only for someone who may make a crew.</summary>
    Task<NewCrewSheet?> GetNewAsync(int actorId);
    /// <param name="words">Looked for in names, job titles, crews and departments.</param>
    /// <param name="free">Only the people in no crew.</param>
    Task<PeopleBoard?> GetPeopleAsync(int actorId, string? words, bool free, int page);
}

public sealed class CrewBoardService(
    ICrewAdminRepository data,
    IRepository<TeamMember> teamMembers,
    IRepository<Department> departments,
    IRepository<Vehicle> vehicles,
    IRepository<AppUser> users,
    ICurrentUser current) : ICrewBoardService
{
    private const int HistoryRows = 10;
    private static readonly string[] UnderWay =
        [Statuses.WorkOrderStatus.OnWay, Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.InProgress, Statuses.WorkOrderStatus.SentBack];

    private sealed record Viewer(int Id, int CityId, bool Everything);

    public async Task<CrewsBoard?> GetListAsync(int actorId, bool closed, int page)
    {
        if (await ViewerAsync(actorId) is not { } me) return null;
        var only = me.Everything ? (int?)null : me.Id;
        var open = await data.ListAsync(me.CityId, supervisorId: only);
        var shut = await data.ListAsync(me.CityId, closed: true, supervisorId: only);
        var isShort = open.Count(c => c.Members < CrewRules.MinMembers);
        if (closed)
        {
            // Closed crews only pile up, so they come a page at a time; the open ones are all on the board.
            var past = Paging.Of(shut.OrderByDescending(c => c.ClosedAt).Select(c => new CrewCard(c, null, CrewState.Free, null)).ToList(), page, Paging.Cards);
            return new CrewsBoard(true, me.Everything, past.Items, past, open.Count, shut.Count, isShort);
        }
        var jobs = (await data.ListOpenJobsAsync(open.Select(c => c.Id).ToList())).ToLookup(j => j.TeamId);
        var cards = open.Select(c =>
        {
            var (state, job) = StateOf(jobs[c.Id].ToList());
            return new CrewCard(c, CrewRules.NeedsMembers(c.Members), state, job);
        }).ToList();
        return new CrewsBoard(false, me.Everything, cards, null, open.Count, shut.Count, isShort);
    }

    // Out on a job, or going to an emergency, or waiting for the supervisor; anything else is free (with a job queued or not).
    private static (CrewState State, CrewJob? Job) StateOf(IReadOnlyList<CrewJob> jobs)
    {
        if (jobs.FirstOrDefault(j => j.Status == Statuses.WorkOrderStatus.OnWay) is { } driving) return (CrewState.OnTheWay, driving);
        if (jobs.FirstOrDefault(j => j.Status is Statuses.WorkOrderStatus.Arrived or Statuses.WorkOrderStatus.InProgress) is { } working) return (CrewState.OnTheJob, working);
        if (jobs.FirstOrDefault(j => j.Status == Statuses.WorkOrderStatus.Assigned && j.Priority == Statuses.ReportPriority.Critical) is { } urgent) return (CrewState.OnTheWay, urgent);
        if (jobs.FirstOrDefault(j => j.Status == Statuses.WorkOrderStatus.Checking) is { } checking) return (CrewState.Checking, checking);
        return (CrewState.Free, jobs.FirstOrDefault());
    }

    public async Task<CrewSheet?> GetCrewAsync(int actorId, int teamId, int historyPage)
    {
        if (await ViewerAsync(actorId) is not { } me) return null;
        var crew = await data.FindAsync(me.CityId, teamId);
        if (crew is null || (!me.Everything && crew.SupervisorId != me.Id)) return null;

        var open = crew.ClosedAt is null;
        var staff = await data.ListStaffAsync(me.CityId);
        var supervisors = await data.ListSupervisorsAsync(me.CityId);
        var memberIds = (await teamMembers.ListAsync(m => m.TeamId == teamId)).Select(m => m.UserId).Append(crew.LeaderId).ToHashSet();
        var people = !open ? [] : staff.Where(p => memberIds.Contains(p.Id))
            .Select(p => new CrewSeat(p.Id, p.Name, p.JobTitle, p.Phone, p.Active, p.Id == crew.LeaderId))
            .OrderByDescending(p => p.IsLeader).ThenBy(p => p.Name).ToList();
        bool Fits(int? departmentId) => departmentId is null || departmentId == crew.DepartmentId;

        var canChange = open && me.Everything;
        var jobs = open ? await data.ListOpenJobsAsync([teamId]) : [];
        var (state, job) = StateOf(jobs);
        return new CrewSheet(
            crew, open ? CrewRules.NeedsMembers(crew.Members) : null, state, job, me.Everything,
            (await data.VersionsAsync([teamId]))[teamId],
            people, jobs,
            await data.PageHistoryAsync(teamId, historyPage, HistoryRows),
            canChange ? staff.Where(p => p.Role == Statuses.AppUserRole.TeamLeader && p.Active && p.TeamId is null && Fits(p.DepartmentId)).ToList() : [],
            canChange ? staff.Where(p => p.Role == Statuses.AppUserRole.TeamMember && p.Active && p.TeamId is null && Fits(p.DepartmentId)).ToList() : [],
            canChange ? supervisors.Where(s => Fits(s.DepartmentId)).ToList() : [],
            canChange ? await FreeVehiclesAsync(me.CityId, crew.DepartmentId) : []);
    }

    public async Task<NewCrewSheet?> GetNewAsync(int actorId)
    {
        if (await ViewerAsync(actorId) is not { Everything: true } me) return null;
        var staff = (await data.ListStaffAsync(me.CityId)).Where(p => p.Active && p.TeamId is null).ToList();
        var cityDepartments = (await departments.ListAsync(d => d.MunicipalityId == me.CityId)).OrderBy(d => d.Name)
            .Select(d => new DepartmentChoice(d.Id, d.Name)).ToList();
        return new NewCrewSheet(
            cityDepartments,
            staff.Where(p => p.Role == Statuses.AppUserRole.TeamLeader).ToList(),
            staff.Where(p => p.Role == Statuses.AppUserRole.TeamMember).ToList(),
            await data.ListSupervisorsAsync(me.CityId),
            await FreeVehiclesAsync(me.CityId, null));
    }

    public async Task<PeopleBoard?> GetPeopleAsync(int actorId, string? words, bool free, int page)
    {
        if (await ViewerAsync(actorId) is not { } me) return null;
        var crews = await data.ListAsync(me.CityId, supervisorId: me.Everything ? null : me.Id);
        var byId = crews.ToDictionary(c => c.Id);
        var names = (await departments.ListAsync(d => d.MunicipalityId == me.CityId)).ToDictionary(d => d.Id, d => d.Name);
        var everyone = (await data.ListStaffAsync(me.CityId))
            // A supervisor sees the people of their own crews only.
            .Where(p => me.Everything || (p.TeamId is int own && byId.ContainsKey(own)))
            .Select(p =>
            {
                var crew = p.TeamId is int id ? byId.GetValueOrDefault(id) : null;
                var department = p.DepartmentId ?? crew?.DepartmentId;
                return new PersonRow(p, department is int d ? names.GetValueOrDefault(d, "") : "",
                    crew is null ? p.Role == Statuses.AppUserRole.TeamLeader : crew.LeaderId == p.Id, crew?.Name);
            }).ToList();

        var shown = everyone.Where(r => !free || r.Person.TeamId is null)
            .Where(r => words is null || NameSearch.Matches(words, r.Person.Name, r.Person.JobTitle, r.Crew, r.Department)).ToList();

        var versions = await data.VersionsAsync(crews.Select(c => c.Id).ToList());
        var started = (await data.ListOpenJobsAsync(crews.Select(c => c.Id).ToList())).Where(j => UnderWay.Contains(j.Status)).Select(j => j.TeamId).ToHashSet();
        var options = crews.Select(c => new CrewOption(c.Id, c.Name, c.DepartmentId, c.SupervisorId, c.LeaderId, c.Members, versions[c.Id], started.Contains(c.Id))).ToList();
        return new PeopleBoard(Paging.Of(shown, page, Paging.Rows), everyone, options, me.Everything, everyone.Count, everyone.Count(r => r.Person.TeamId is null));
    }

    private async Task<List<VehicleChoice>> FreeVehiclesAsync(int cityId, int? departmentId)
    {
        var inCity = (await departments.ListAsync(d => d.MunicipalityId == cityId)).Select(d => d.Id).ToHashSet();
        var taken = (await data.ListAsync(cityId)).Where(c => c.VehicleId is not null).Select(c => c.VehicleId!.Value).ToHashSet();
        return (await vehicles.ListAsync(v => v.OutOfWorkAt == null))
            .Where(v => inCity.Contains(v.DepartmentId) && !taken.Contains(v.Id) && (departmentId is null || v.DepartmentId == departmentId))
            .OrderBy(v => v.Plate).Select(v => new VehicleChoice(v.Id, v.Kind, v.Plate, v.DepartmentId)).ToList();
    }

    private async Task<Viewer?> ViewerAsync(int actorId)
    {
        var person = await users.FindAsync(actorId);
        if (person is null) return null;
        if (CityManagers.CityOf(person, current.MunicipalityId) is int city) return new Viewer(person.Id, city, true);
        return person.Role == Statuses.AppUserRole.Supervisor && person.MunicipalityId is int own ? new Viewer(person.Id, own, false) : null;
    }
}
