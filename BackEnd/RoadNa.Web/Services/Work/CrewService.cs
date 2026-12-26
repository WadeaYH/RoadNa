using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Work;

/// <summary>One person of a crew. <see cref="JobTitle"/> is their main job (their trade, such as "Asphalt layer"),
/// which is not the same as the task they are on: tasks belong to the crew and show on Today and My tasks.</summary>
public sealed record CrewPerson(int Id, string Name, string RoleLabel, string? JobTitle, string? Phone, string? Email, bool IsLeader)
{
    public string Initials => CrewText.Initials(Name);
    public string FirstName => CrewText.FirstName(Name);
}

/// <summary>A crew: its people (leader first), its vehicle and the supervisor who checks its work.</summary>
public sealed record CrewView(
    int TeamId, string TeamName, string DepartmentName, string CityName,
    IReadOnlyList<CrewPerson> People, CrewPerson? Supervisor,
    int? VehicleId, string? VehicleKind, string? VehiclePlate, DateTime? OutOfWorkAt, string? OutOfWorkReason)
{
    public CrewPerson? Leader => People.FirstOrDefault(p => p.IsLeader);
}

/// <summary>What the crew shell (sidebar, top bar, bottom tabs) shows about the signed-in person.</summary>
public sealed record CrewShell(string Name, string RoleLabel, string? TeamName, int Todo, int SentBack, bool CanAct, int Checking = 0, int UnreadNotes = 0)
{
    public string Initials => CrewText.Initials(Name);
}

/// <summary>The crew side of the field screens: who is in a crew, and the counts the navigation shows.</summary>
public interface ICrewService
{
    Task<CrewShell> GetShellAsync(int userId, string? role);
    /// <summary>A crew member gets their own crew (or none). A supervisor gets the crews they check,
    /// a manager the crews of their city and the super admin every crew, to look at.</summary>
    Task<IReadOnlyList<CrewView>> GetCrewsAsync(int userId, string? role, int? municipalityId);
    /// <summary>One crew with its people, or null. Also a closed one: an old job still says who had it.</summary>
    Task<CrewView?> GetCrewAsync(int teamId);
    /// <summary>How many jobs a crew has finished (checked and approved).</summary>
    Task<int> CountFinishedAsync(int teamId);
}

public sealed class CrewService(
    ITeamRepository teams,
    IWorkOrderRepository workOrders,
    IRepository<TeamMember> teamMembers,
    IRepository<AppUser> users,
    IRepository<StaffMember> staffMembers,
    IRepository<Department> departments,
    IRepository<Municipality> municipalities,
    IRepository<Vehicle> vehicles,
    INotificationRepository notifications) : ICrewService
{
    private static readonly string[] TodoStatuses =
    [
        Statuses.WorkOrderStatus.SentBack, Statuses.WorkOrderStatus.Assigned, Statuses.WorkOrderStatus.OnWay,
        Statuses.WorkOrderStatus.Arrived, Statuses.WorkOrderStatus.InProgress,
    ];

    public static bool IsCrew(string? role) => role is Statuses.AppUserRole.TeamMember or Statuses.AppUserRole.TeamLeader;

    public Task<int> CountFinishedAsync(int teamId) => workOrders.CountAsync(w => w.TeamId == teamId && w.Status == Statuses.WorkOrderStatus.Approved);

    public async Task<CrewShell> GetShellAsync(int userId, string? role)
    {
        var person = await users.FindAsync(userId);
        var name = person?.FullName ?? "";
        if (!IsCrew(role)) return new CrewShell(name, CrewText.Role(role), null, 0, 0, CanAct: false);

        var team = await teams.FindForMemberAsync(userId);
        var unread = await notifications.CountUnreadAsync(userId);
        if (team is null) return new CrewShell(name, CrewText.Role(role), null, 0, 0, CanAct: true, UnreadNotes: unread);
        var open = await workOrders.ListOpenForTeamAsync(team.Id);
        return new CrewShell(name, CrewText.Role(role), team.Name,
            open.Count(w => TodoStatuses.Contains(w.Status)), open.Count(w => w.Status == Statuses.WorkOrderStatus.SentBack), CanAct: true,
            Checking: open.Count(w => w.Status == Statuses.WorkOrderStatus.Checking), UnreadNotes: unread);
    }

    public async Task<IReadOnlyList<CrewView>> GetCrewsAsync(int userId, string? role, int? municipalityId)
    {
        List<Team> list;
        if (IsCrew(role))
        {
            var mine = await teams.FindForMemberAsync(userId);
            list = mine is null ? [] : [mine];
        }
        else if (role == Statuses.AppUserRole.Supervisor) list = await teams.ListOpenAsync(t => t.SupervisorId == userId);
        else if (role == Statuses.AppUserRole.Manager && municipalityId is int cityId)
        {
            var cityDepartments = (await departments.ListAsync(d => d.MunicipalityId == cityId)).Select(d => d.Id).ToList();
            list = await teams.ListOpenAsync(t => cityDepartments.Contains(t.DepartmentId));
        }
        else if (role == Statuses.AppUserRole.Admin) list = await teams.ListOpenAsync();
        else list = [];
        return await ViewsAsync(list.OrderBy(t => t.Name).ToList());
    }

    public async Task<CrewView?> GetCrewAsync(int teamId) =>
        await teams.FindAsync(teamId) is { } team ? (await ViewsAsync([team])).FirstOrDefault() : null;

    private async Task<IReadOnlyList<CrewView>> ViewsAsync(List<Team> list)
    {
        if (list.Count == 0) return [];

        var teamIds = list.Select(t => t.Id).ToList();
        var memberships = await teamMembers.ListAsync(m => teamIds.Contains(m.TeamId));
        var peopleIds = memberships.Select(m => m.UserId).Concat(list.Select(t => t.LeaderId)).Concat(list.Select(t => t.SupervisorId)).Distinct().ToList();
        var people = (await users.ListAsync(u => peopleIds.Contains(u.Id))).ToDictionary(u => u.Id);
        var titles = (await staffMembers.ListAsync(s => peopleIds.Contains(s.UserId))).ToDictionary(s => s.UserId, s => s.JobTitle);
        var departmentIds = list.Select(t => t.DepartmentId).Distinct().ToList();
        var departmentMap = (await departments.ListAsync(d => departmentIds.Contains(d.Id))).ToDictionary(d => d.Id);
        var cityIds = departmentMap.Values.Select(d => d.MunicipalityId).Distinct().ToList();
        var cityNames = (await municipalities.ListAsync(m => cityIds.Contains(m.Id))).ToDictionary(m => m.Id, m => m.Name);
        var vehicleIds = list.Where(t => t.VehicleId is not null).Select(t => t.VehicleId!.Value).ToList();
        var vehicleMap = (await vehicles.ListAsync(v => vehicleIds.Contains(v.Id))).ToDictionary(v => v.Id);

        CrewPerson? Person(int id, Team team)
        {
            if (!people.TryGetValue(id, out var u)) return null;
            var isLeader = id == team.LeaderId;
            var label = isLeader ? "Team leader" : id == team.SupervisorId ? "Supervisor" : CrewText.Role(u.Role);
            return new CrewPerson(u.Id, u.FullName, label, CrewText.JobTitle(titles.GetValueOrDefault(u.Id)), u.PhoneNumber, u.Email, isLeader);
        }

        return list.Select(team =>
        {
            var ids = memberships.Where(m => m.TeamId == team.Id).Select(m => m.UserId).Append(team.LeaderId).Distinct();
            var crew = ids.Select(id => Person(id, team)).OfType<CrewPerson>()
                .OrderByDescending(p => p.IsLeader).ThenBy(p => p.Name).ToList();
            var department = departmentMap.GetValueOrDefault(team.DepartmentId);
            var vehicle = team.VehicleId is int v ? vehicleMap.GetValueOrDefault(v) : null;
            return new CrewView(team.Id, team.Name, department?.Name ?? "", department is null ? "" : cityNames.GetValueOrDefault(department.MunicipalityId, ""),
                crew, Person(team.SupervisorId, team), vehicle?.Id, vehicle?.Kind, vehicle?.Plate, vehicle?.OutOfWorkAt, vehicle?.OutOfWorkReason);
        }).ToList();
    }
}
