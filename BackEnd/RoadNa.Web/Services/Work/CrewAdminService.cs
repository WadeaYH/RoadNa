using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Work;

public sealed record NewCrew(string Name, int DepartmentId, int LeaderId, IReadOnlyList<int> MemberIds, int SupervisorId, int? VehicleId);

/// <summary>
/// One move of one person: to a crew (<see cref="ToTeamId"/>), in place of another person (<see cref="SwapWithId"/>),
/// or out of their crew (neither). The versions are those of the crew they leave and the crew they join, as the page showed them.
/// </summary>
public sealed record PersonMove(int UserId, int? ToTeamId, int? SwapWithId, int FromVersion, int ToVersion);

/// <summary>
/// Every change to a crew: making, editing and closing it, its vehicle, and who is in it. The city manager and the super
/// admin may do all of it; a supervisor only moves and swaps members between the crews they check. Each rule is checked
/// here again, whatever the page offered, and every change is written to crew_history.
/// </summary>
public interface ICrewAdminService
{
    Task<Result<int>> CreateAsync(int actorId, NewCrew crew);
    Task<Result> EditAsync(int actorId, int teamId, int version, string name, int leaderId, int supervisorId);
    /// <summary>Gives the crew a vehicle, changes it, or takes it away (vehicleId = null).</summary>
    Task<Result> SetVehicleAsync(int actorId, int teamId, int version, int? vehicleId);
    /// <summary>The crew is kept for the old records; its people and vehicle become free, and jobs not started wait for another crew.</summary>
    Task<Result> CloseAsync(int actorId, int teamId, int version);
    Task<Result> MoveAsync(int actorId, PersonMove move);
}

public sealed class CrewAdminService(
    ICrewAdminRepository data,
    ITeamRepository teams,
    IRepository<TeamMember> teamMembers,
    IRepository<StaffMember> staffMembers,
    IRepository<Vehicle> vehicles,
    IRepository<Department> departments,
    IRepository<AppUser> users,
    IWorkOrderRepository workOrders,
    IReportRepository reports,
    ICurrentUser current,
    IHistory history,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICrewAdminService
{
    /// <summary>What a second person gets when the first one saved while their page was open.</summary>
    public const string Stale = "Someone else changed this a moment ago. Look again and try once more.";
    private const string ManagerOnly = "Only the city manager can do this.";
    private const string NoCrew = "No crew";

    // The person doing the change, the city they do it in, and whether they may do everything (else: a supervisor).
    private sealed record Actor(int Id, int CityId, bool Everything);

    public Task<Result<int>> CreateAsync(int actorId, NewCrew form) => InCityAsync(actorId, Result<int>.Fail, async actor =>
    {
        if (!actor.Everything) return Result<int>.Fail(ManagerOnly);
        var name = (form.Name ?? "").Trim();
        if (await CheckNameAsync(actor, name, null) is string nameError) return Result<int>.Fail(nameError);
        var department = await departments.FindAsync(form.DepartmentId);
        if (department is null || department.MunicipalityId != actor.CityId) return Result<int>.Fail("Choose a department of this city.");

        var staff = await data.ListStaffAsync(actor.CityId);
        var leader = staff.FirstOrDefault(p => p.Id == form.LeaderId && p.Role == Statuses.AppUserRole.TeamLeader);
        if (leader is null) return Result<int>.Fail("Choose a team leader of this city.");
        if (CannotJoin(leader, department.Id) is string leaderError) return Result<int>.Fail(leaderError);
        if (leader.TeamId is not null) return Result<int>.Fail($"{leader.Name} is already in a crew.");

        var members = new List<CrewStaff>();
        foreach (var id in form.MemberIds.Distinct())
        {
            var person = staff.FirstOrDefault(p => p.Id == id && p.Role == Statuses.AppUserRole.TeamMember);
            if (person is null) return Result<int>.Fail("Choose team members of this city.");
            if (CannotJoin(person, department.Id) is string error) return Result<int>.Fail(error);
            if (person.TeamId is not null) return Result<int>.Fail($"{person.Name} is already in a crew.");
            members.Add(person);
        }
        if (members.Count < CrewRules.MinMembers) return Result<int>.Fail($"A new crew needs a leader and at least {CrewRules.MinMembers} members.");

        var supervisor = await FindSupervisorAsync(actor, form.SupervisorId, department.Id);
        if (supervisor is null) return Result<int>.Fail("Choose a supervisor of this city and department.");

        Vehicle? vehicle = null;
        if (form.VehicleId is int vehicleId)
        {
            var (found, error) = await FreeVehicleAsync(vehicleId, department.Id, null);
            if (found is null) return Result<int>.Fail(error);
            vehicle = found;
        }

        var team = new Team { Name = name, DepartmentId = department.Id, LeaderId = leader.Id, SupervisorId = supervisor.Id, VehicleId = vehicle?.Id };
        teams.Add(team);
        await unitOfWork.SaveChangesAsync();   // the history rows need the crew's number; the transaction keeps the two saves together

        Write(actor, Statuses.CrewChange.Created, team.Id, newValue: name);
        foreach (var person in members.Prepend(leader))
        {
            teamMembers.Add(new TeamMember { TeamId = team.Id, UserId = person.Id });
            await TakeDepartmentAsync(person.Id, department.Id);
            Write(actor, Statuses.CrewChange.MemberJoined, team.Id, userId: person.Id, oldValue: NoCrew, newValue: name);
        }
        await TakeDepartmentAsync(supervisor.Id, department.Id);
        if (vehicle is not null) Write(actor, Statuses.CrewChange.VehicleGiven, team.Id, vehicleId: vehicle.Id, newValue: vehicle.Plate);

        Tell(actor, $"You lead {name} now.", [leader.Id]);
        Tell(actor, $"You are in {name} now.", members.Select(m => m.Id));
        Tell(actor, $"You check the work of {name} now.", [supervisor.Id]);
        await unitOfWork.SaveChangesAsync();
        return Result<int>.Ok(team.Id);
    });

    public Task<Result> EditAsync(int actorId, int teamId, int version, string name, int leaderId, int supervisorId) => InCityAsync(actorId, Result.Fail, async actor =>
    {
        if (!actor.Everything) return Result.Fail(ManagerOnly);
        var (crew, team, error) = await OpenCrewAsync(actor, teamId, version);
        if (team is null) return Result.Fail(error);

        name = (name ?? "").Trim();
        if (await CheckNameAsync(actor, name, team.Id) is string nameError) return Result.Fail(nameError);

        CrewStaff? newLeader = null;
        if (leaderId != team.LeaderId)
        {
            newLeader = (await data.ListStaffAsync(actor.CityId)).FirstOrDefault(p => p.Id == leaderId && p.Role == Statuses.AppUserRole.TeamLeader);
            if (newLeader is null) return Result.Fail("Choose a team leader of this city.");
            if (CannotJoin(newLeader, team.DepartmentId) is string leaderError) return Result.Fail(leaderError);
            if (newLeader.TeamId is int other && other != team.Id) return Result.Fail($"{newLeader.Name} is in another crew. Swap the two leaders on the People page.");
        }
        SupervisorData? newSupervisor = null;
        if (supervisorId != team.SupervisorId)
        {
            newSupervisor = await FindSupervisorAsync(actor, supervisorId, team.DepartmentId);
            if (newSupervisor is null) return Result.Fail("Choose a supervisor of this city and department.");
        }

        if (name != team.Name)
        {
            Write(actor, Statuses.CrewChange.Renamed, team.Id, oldValue: team.Name, newValue: name);
            team.Name = name;
        }
        if (newLeader is not null)
        {
            var oldLeaderId = team.LeaderId;
            foreach (var row in await teamMembers.ListAsync(m => m.TeamId == team.Id && (m.UserId == oldLeaderId || m.UserId == newLeader.Id))) teamMembers.Remove(row);
            teamMembers.Add(new TeamMember { TeamId = team.Id, UserId = newLeader.Id });
            await TakeDepartmentAsync(newLeader.Id, team.DepartmentId);
            team.LeaderId = newLeader.Id;
            Write(actor, Statuses.CrewChange.LeaderChanged, team.Id, userId: newLeader.Id, oldValue: crew!.Leader, newValue: newLeader.Name);
            Tell(actor, $"You lead {team.Name} now.", [newLeader.Id]);
            Tell(actor, $"You are no longer in {team.Name}.", [oldLeaderId]);
        }
        if (newSupervisor is not null)
        {
            Tell(actor, $"You no longer check {team.Name}.", [team.SupervisorId]);
            Tell(actor, $"You check the work of {team.Name} now.", [newSupervisor.Id]);
            await TakeDepartmentAsync(newSupervisor.Id, team.DepartmentId);
            team.SupervisorId = newSupervisor.Id;
            Write(actor, Statuses.CrewChange.SupervisorChanged, team.Id, userId: newSupervisor.Id, oldValue: crew!.Supervisor, newValue: newSupervisor.Name);
        }
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> SetVehicleAsync(int actorId, int teamId, int version, int? vehicleId) => InCityAsync(actorId, Result.Fail, async actor =>
    {
        if (!actor.Everything) return Result.Fail(ManagerOnly);
        var (crew, team, error) = await OpenCrewAsync(actor, teamId, version);
        if (team is null) return Result.Fail(error);
        if (vehicleId == team.VehicleId) return Result.Ok();

        Vehicle? vehicle = null;
        if (vehicleId is int id)
        {
            var (found, refusal) = await FreeVehicleAsync(id, team.DepartmentId, team.Id);
            if (found is null) return Result.Fail(refusal);
            vehicle = found;
        }
        if (team.VehicleId is int old) Write(actor, Statuses.CrewChange.VehicleTaken, team.Id, vehicleId: old, oldValue: crew!.VehiclePlate);
        if (vehicle is not null) Write(actor, Statuses.CrewChange.VehicleGiven, team.Id, vehicleId: vehicle.Id, newValue: vehicle.Plate);
        team.VehicleId = vehicle?.Id;

        var everyone = (await teamMembers.ListAsync(m => m.TeamId == team.Id)).Select(m => m.UserId).Append(team.LeaderId).Append(team.SupervisorId);
        Tell(actor, vehicle is null ? $"{team.Name} has no vehicle now."
            : $"{team.Name} has the {CrewText.Vehicle(vehicle.Kind).Name.ToLowerInvariant()} {vehicle.Plate} now.", everyone);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> CloseAsync(int actorId, int teamId, int version) => InCityAsync(actorId, Result.Fail, async actor =>
    {
        if (!actor.Everything) return Result.Fail(ManagerOnly);
        var (crew, team, error) = await OpenCrewAsync(actor, teamId, version);
        if (team is null) return Result.Fail(error);

        var jobs = await workOrders.ListOpenForTeamAsync(team.Id);
        var started = jobs.Where(w => w.Status != Statuses.WorkOrderStatus.Assigned).ToList();
        if (started.Count > 0)
        {
            const int Named = 5;   // the crew's page lists them all
            var names = new List<string>();
            foreach (var job in started.Take(Named)) names.Add($"{job.Code} {(await reports.FindAsync(job.ReportId))?.Title} ({CrewText.Status(job.Status).ToLowerInvariant()})");
            return Result.Fail($"{team.Name} cannot be closed yet. Each of these jobs must be finished, or returned by the leader so another crew gets it: {string.Join(", ", names)}{(started.Count > Named ? $", and {started.Count - Named} more under Open jobs" : "")}.");
        }

        // Jobs the crew never set out for go back to the waiting list, as when a leader returns one.
        var reviewers = await users.ListAsync(u => u.MunicipalityId == actor.CityId && u.Role == Statuses.AppUserRole.Reviewer && u.IsActive);
        foreach (var job in jobs)
        {
            var report = await reports.FindAsync(job.ReportId);
            if (report is null) continue;
            job.Status = Statuses.WorkOrderStatus.Returned;
            report.Stage = Statuses.ReportStage.Waiting;
            history.RecordWork(job, actor.Id, Statuses.WorkOrderEventStep.Returned, $"{team.Name} was closed before the crew set out.");
            history.RecordReport(report, actor.Id, Statuses.ReportEventEventType.Reviewed, "Waiting for a team.");
            foreach (var reviewer in reviewers)
                notifications.Send(reviewer.Id, report, NotificationKinds.JobReturned, $"{team.Name} was closed. {report.Reference} waits for a crew again.");
        }

        var rows = await teamMembers.ListAsync(m => m.TeamId == team.Id);
        Write(actor, Statuses.CrewChange.Closed, team.Id, oldValue: team.Name);
        if (team.VehicleId is int vehicleId)
        {
            Write(actor, Statuses.CrewChange.VehicleTaken, team.Id, vehicleId: vehicleId, oldValue: crew!.VehiclePlate);
            team.VehicleId = null;
        }
        foreach (var row in rows)
        {
            teamMembers.Remove(row);
            Write(actor, Statuses.CrewChange.MemberLeft, team.Id, userId: row.UserId, oldValue: team.Name, newValue: NoCrew);
        }
        team.ClosedAt = clock.GetUtcNow().UtcDateTime;
        team.ClosedById = actor.Id;
        Tell(actor, $"{team.Name} was closed.", rows.Select(r => r.UserId).Append(team.LeaderId).Append(team.SupervisorId));
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> MoveAsync(int actorId, PersonMove move) => InCityAsync(actorId, Result.Fail, async actor =>
    {
        var staff = await data.ListStaffAsync(actor.CityId);
        var person = staff.FirstOrDefault(p => p.Id == move.UserId);
        if (person is null) return Result.Fail("Person not found.");
        var from = person.TeamId is int f ? await data.FindAsync(actor.CityId, f) : null;

        if (move.SwapWithId is int otherId)
        {
            var other = staff.FirstOrDefault(p => p.Id == otherId);
            if (other is null || other.Id == person.Id) return Result.Fail("Choose another person to swap with.");
            var otherCrew = other.TeamId is int o ? await data.FindAsync(actor.CityId, o) : null;
            return await SwapAsync(actor, move, person, from, other, otherCrew);
        }

        var to = move.ToTeamId is int t ? await data.FindAsync(actor.CityId, t) : null;
        if (move.ToTeamId is not null && (to is null || to.ClosedAt is not null)) return Result.Fail("Crew not found.");
        if (to is null && from is null) return Result.Fail($"{person.Name} is not in a crew.");
        if (to is not null && from?.Id == to.Id) return Result.Fail($"{person.Name} is already in {to.Name}.");
        if (!actor.Everything)
        {
            if (to is null) return Result.Fail("Only the city manager can take someone out of a crew.");
            if (from is null || from.SupervisorId != actor.Id || to.SupervisorId != actor.Id)
                return Result.Fail("You can move members only between the crews you check.");
        }
        if (from?.LeaderId == person.Id) return Result.Fail($"{person.Name} leads {from.Name}. Choose another leader for {from.Name} first, or swap two leaders.");
        if (to is not null)
        {
            if (person.Role != Statuses.AppUserRole.TeamMember) return Result.Fail($"A crew has one leader. Swap {person.Name} with the leader of {to.Name} instead.");
            if (CannotJoin(person, to.DepartmentId) is string error) return Result.Fail(error);
        }
        // A blocked account does not count, so taking it out never makes a crew shorter.
        if (from is not null && person.Active && from.Members - 1 < CrewRules.MinMembers)
            return Result.Fail(from.Members < CrewRules.MinMembers
                ? $"{from.Name} is already short, so it cannot get smaller. Add another member to {from.Name} first."
                : $"{from.Name} would have fewer than {CrewRules.MinMembers} members. Add another member to {from.Name} first.");
        if (await ChangedSinceAsync((from, move.FromVersion), (to, move.ToVersion))) return Result.Fail(Stale);

        if (from is not null)
        {
            foreach (var row in await teamMembers.ListAsync(m => m.TeamId == from.Id && m.UserId == person.Id)) teamMembers.Remove(row);
            Write(actor, Statuses.CrewChange.MemberLeft, from.Id, userId: person.Id, oldValue: from.Name, newValue: to?.Name ?? NoCrew);
        }
        if (to is not null)
        {
            teamMembers.Add(new TeamMember { TeamId = to.Id, UserId = person.Id });
            await TakeDepartmentAsync(person.Id, to.DepartmentId);
            Write(actor, Statuses.CrewChange.MemberJoined, to.Id, userId: person.Id, oldValue: from?.Name ?? NoCrew, newValue: to.Name);
        }

        Tell(actor, to is null ? "You are not in a crew now." : $"You are in {to.Name} now.", [person.Id]);
        var said = from is null ? $"{person.Name} joined {to!.Name}." : to is null ? $"{person.Name} left {from.Name}." : $"{person.Name} moved from {from.Name} to {to.Name}.";
        Tell(actor, said, Bosses(from, to).Where(id => id != person.Id));
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    // The two people change places: each takes the other's crew and seat (leader or member), or becomes free.
    private async Task<Result> SwapAsync(Actor actor, PersonMove move, CrewStaff a, CrewData? aCrew, CrewStaff b, CrewData? bCrew)
    {
        if (aCrew is null && bCrew is null) return Result.Fail("Neither of them is in a crew.");
        if (aCrew?.Id == bCrew?.Id) return Result.Fail("They are already in the same crew.");
        if (!actor.Everything && (aCrew?.SupervisorId != actor.Id || bCrew?.SupervisorId != actor.Id))
            return Result.Fail("You can swap members only between the crews you check.");

        bool Leads(CrewStaff p, CrewData? crew) => crew is null ? p.Role == Statuses.AppUserRole.TeamLeader : crew.LeaderId == p.Id;
        var leaders = Leads(a, aCrew);
        if (leaders != Leads(b, bCrew)) return Result.Fail("A team leader can only swap with a team leader, and a member with a member.");
        if (leaders && !actor.Everything) return Result.Fail("Only the city manager can change a crew's leader.");
        if (bCrew is not null && CannotJoin(a, bCrew.DepartmentId) is string aError) return Result.Fail(aError);
        if (aCrew is not null && CannotJoin(b, aCrew.DepartmentId) is string bError) return Result.Fail(bError);
        if (await ChangedSinceAsync((aCrew, move.FromVersion), (bCrew, move.ToVersion))) return Result.Fail(Stale);

        foreach (var (who, crew) in new[] { (a, aCrew), (b, bCrew) })
        {
            if (crew is null) continue;
            foreach (var row in await teamMembers.ListAsync(m => m.UserId == who.Id && m.TeamId == crew.Id)) teamMembers.Remove(row);
        }

        foreach (var (crew, leaving, joining, joiningFrom) in new[] { (aCrew, a, b, bCrew), (bCrew, b, a, aCrew) })
        {
            if (crew is null) continue;
            teamMembers.Add(new TeamMember { TeamId = crew.Id, UserId = joining.Id });
            await TakeDepartmentAsync(joining.Id, crew.DepartmentId);
            if (leaders)
            {
                (await teams.FindAsync(crew.Id))!.LeaderId = joining.Id;
                Write(actor, Statuses.CrewChange.LeaderChanged, crew.Id, userId: joining.Id, oldValue: leaving.Name, newValue: joining.Name);
            }
            Write(actor, Statuses.CrewChange.MemberLeft, crew.Id, userId: leaving.Id, oldValue: crew.Name, newValue: (crew == aCrew ? bCrew : aCrew)?.Name ?? NoCrew);
            Write(actor, Statuses.CrewChange.MemberJoined, crew.Id, userId: joining.Id, oldValue: joiningFrom?.Name ?? NoCrew, newValue: crew.Name);
        }

        foreach (var (who, crew) in new[] { (a, bCrew), (b, aCrew) })
            Tell(actor, crew is null ? "You are not in a crew now." : leaders ? $"You lead {crew.Name} now." : $"You are in {crew.Name} now.", [who.Id]);
        Tell(actor, $"{a.Name} and {b.Name} changed places.", Bosses(aCrew, bCrew).Where(id => id != a.Id && id != b.Id));
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // ---- shared checks ----

    private async Task<T> InCityAsync<T>(int actorId, Func<string, T> fail, Func<Actor, Task<T>> work) where T : Result
    {
        var person = await users.FindAsync(actorId);
        var actor = person is not { IsActive: true } ? null
            : CityManagers.CityOf(person, current.MunicipalityId) is int city ? new Actor(person.Id, city, Everything: true)
            : person.Role == Statuses.AppUserRole.Supervisor && person.MunicipalityId is int own ? new Actor(person.Id, own, Everything: false)
            : null;
        if (actor is null) return fail("Only the city manager or a supervisor can change crews.");
        try
        {
            return await unitOfWork.LockedAsync(CrewRules.LockName(actor.CityId), () => work(actor));
        }
        catch (BusyException)
        {
            return fail("Someone else is changing the crews. Try again in a moment.");
        }
        catch (DuplicateKeyException)
        {
            return fail(Stale);   // a person or a vehicle was taken between the check and the save
        }
    }

    private async Task<(CrewData? Crew, Team? Team, string Error)> OpenCrewAsync(Actor actor, int teamId, int version)
    {
        var crew = await data.FindAsync(actor.CityId, teamId);
        if (crew is null) return (null, null, "Crew not found.");
        if (crew.ClosedAt is not null) return (null, null, "This crew is closed.");
        if (await ChangedSinceAsync((crew, version))) return (null, null, Stale);
        return (crew, await teams.FindAsync(teamId), "");
    }

    private async Task<bool> ChangedSinceAsync(params (CrewData? Crew, int Version)[] seen)
    {
        var known = seen.Where(s => s.Crew is not null).ToList();
        var now = await data.VersionsAsync(known.Select(s => s.Crew!.Id).ToList());
        return known.Any(s => now[s.Crew!.Id] != s.Version);
    }

    private async Task<string?> CheckNameAsync(Actor actor, string name, int? teamId)
    {
        if (name.Length is < 3 or > 80) return "The crew's name is 3 to 80 characters.";
        return await data.NameTakenByClosedAsync(actor.CityId, name, teamId) switch
        {
            null => null,
            true => "A closed crew had this name. Choose another, so old records stay clear.",
            false => "Another crew already has this name.",
        };
    }

    // Why this person cannot join a crew of that department, or null when they can.
    private static string? CannotJoin(CrewStaff person, int departmentId) =>
        !person.Active ? $"{person.Name}'s account is turned off."
        : person.DepartmentId is int d && d != departmentId ? $"{person.Name} works in another department."
        : null;

    private async Task<SupervisorData?> FindSupervisorAsync(Actor actor, int userId, int departmentId) =>
        (await data.ListSupervisorsAsync(actor.CityId)).FirstOrDefault(s => s.Id == userId && (s.DepartmentId is null || s.DepartmentId == departmentId));

    private async Task<(Vehicle? Vehicle, string Error)> FreeVehicleAsync(int vehicleId, int departmentId, int? teamId)
    {
        var vehicle = await vehicles.FindAsync(vehicleId);
        if (vehicle is null || vehicle.DepartmentId != departmentId) return (null, "Choose a vehicle of the crew's department.");
        if (vehicle.OutOfWorkAt is not null) return (null, "That vehicle is out of work.");
        if (await teams.AnyOpenAsync(t => t.VehicleId == vehicleId && t.Id != (teamId ?? 0))) return (null, "Another crew already has this vehicle.");
        return (vehicle, "");
    }

    // Someone with no department takes the department of the first crew they join or check.
    private async Task TakeDepartmentAsync(int userId, int departmentId)
    {
        var staff = await staffMembers.FindAsync(userId);
        if (staff is null) staffMembers.Add(new StaffMember { UserId = userId, DepartmentId = departmentId });
        else staff.DepartmentId ??= departmentId;
    }

    private static IEnumerable<int> Bosses(params CrewData?[] crews) => crews.Where(c => c is not null).SelectMany(c => new[] { c!.LeaderId, c.SupervisorId });

    private void Write(Actor actor, string what, int teamId, int? userId = null, int? vehicleId = null, string? oldValue = null, string? newValue = null) =>
        data.AddHistory(new CrewHistory
        {
            MunicipalityId = actor.CityId, ChangedAt = clock.GetUtcNow().UtcDateTime, ChangedById = actor.Id, What = what,
            TeamId = teamId, UserId = userId, VehicleId = vehicleId, OldValue = oldValue, NewValue = newValue,
        });

    // A message to everyone a change touches, except the person who made it.
    private void Tell(Actor actor, string body, IEnumerable<int> userIds)
    {
        foreach (var id in userIds.Distinct().Where(id => id != actor.Id)) notifications.Send(id, null, NotificationKinds.CrewChanged, body);
    }
}
