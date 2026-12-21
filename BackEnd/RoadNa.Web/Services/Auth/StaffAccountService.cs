using Microsoft.AspNetCore.Identity;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Auth;

/// <summary>A new staff account. <see cref="JobTitle"/> is the person's main job (their trade, such as "Asphalt layer"), not a task.</summary>
public sealed record NewStaff(string FullName, string Email, string Role, int MunicipalityId, int? DepartmentId, string? JobTitle = null);

public sealed record StaffRow(int Id, string Name, string Email, string Role, string City, string Department, string Team, bool Active, string? JobTitle = null);
public sealed record TeamRow(int Id, string Name, string Department, string Leader, string Supervisor, int Members);
public sealed record DepartmentRow(int Id, string Name, string City, string Handles, int Teams);
public sealed record CityOption(int Id, string Name);
public sealed record DepartmentOption(int Id, string Name, int CityId);

/// <summary>Everything the accounts screen shows. Only the super admin can open it, so it holds every city's staff.</summary>
public sealed record AccountsBoard(List<StaffRow> Staff, List<TeamRow> Teams, List<DepartmentRow> Departments, List<CityOption> Cities, List<DepartmentOption> DepartmentOptions);

/// <summary>Staff accounts: the super admin (no city) adds them and turns them on or off. Residents sign themselves up.</summary>
public interface IStaffAccountService
{
    Task<AccountsBoard> GetBoardAsync();
    /// <summary>Creates the account and emails the person a link to choose their own password.</summary>
    Task<Result<int>> AddAsync(int adminId, NewStaff request);
    /// <summary>A turned-off person can no longer sign in. A leader or supervisor with teams hands them over first.</summary>
    Task<Result> SetActiveAsync(int adminId, int userId, bool active);
}

public sealed class StaffAccountService(
    UserManager<AppUser> userManager,
    IRepository<AppUser> users,
    IRepository<StaffMember> staffMembers,
    IRepository<Municipality> cities,
    IRepository<Department> departments,
    IRepository<DepartmentCategory> departmentCategories,
    IRepository<Category> categories,
    IRepository<Team> teams,
    IRepository<TeamMember> teamMembers,
    IAuthService auth,
    IUnitOfWork unitOfWork) : IStaffAccountService
{
    private static readonly string[] StaffRoles =
        [Statuses.AppUserRole.Reviewer, Statuses.AppUserRole.TeamMember, Statuses.AppUserRole.TeamLeader, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Manager];

    public async Task<AccountsBoard> GetBoardAsync()
    {
        var cityNames = (await cities.ListAsync()).ToDictionary(c => c.Id, c => c.Name);
        var depts = (await departments.ListAsync()).ToList();
        var deptNames = depts.ToDictionary(d => d.Id, d => d.Name);
        var allTeams = await teams.ListAsync();
        var members = await teamMembers.ListAsync();
        var staff = (await users.ListAsync(u => u.Role != Statuses.AppUserRole.Resident)).ToList();
        var staffInfo = (await staffMembers.ListAsync()).ToDictionary(s => s.UserId);
        var nameOf = staff.ToDictionary(u => u.Id, u => u.FullName);

        var rows = staff.OrderBy(u => u.MunicipalityId).ThenBy(u => RoleOrder(u.Role)).ThenBy(u => u.FullName).Select(u =>
        {
            var team = allTeams.FirstOrDefault(t => t.LeaderId == u.Id) ?? allTeams.FirstOrDefault(t => members.Any(m => m.UserId == u.Id && m.TeamId == t.Id));
            var deptId = staffInfo.GetValueOrDefault(u.Id)?.DepartmentId ?? team?.DepartmentId;
            return new StaffRow(u.Id, u.FullName, u.Email ?? "", u.Role, u.MunicipalityId is int c ? cityNames.GetValueOrDefault(c, "") : "All cities",
                deptId is int d ? deptNames.GetValueOrDefault(d, "") : "", team?.Name ?? "", u.IsActive, CrewText.JobTitle(staffInfo.GetValueOrDefault(u.Id)?.JobTitle));
        }).ToList();

        var teamRows = allTeams.OrderBy(t => t.Name).Select(t => new TeamRow(t.Id, t.Name, deptNames.GetValueOrDefault(t.DepartmentId, ""),
            nameOf.GetValueOrDefault(t.LeaderId, ""), nameOf.GetValueOrDefault(t.SupervisorId, ""), members.Count(m => m.TeamId == t.Id))).ToList();

        var categoryNames = (await categories.ListAsync()).ToDictionary(c => c.Id, c => c.Name);
        var links = await departmentCategories.ListAsync();
        var deptRows = depts.OrderBy(d => d.MunicipalityId).ThenBy(d => d.Name).Select(d => new DepartmentRow(d.Id, d.Name, cityNames.GetValueOrDefault(d.MunicipalityId, ""),
            string.Join(", ", links.Where(l => l.DepartmentId == d.Id).Select(l => categoryNames.GetValueOrDefault(l.CategoryId, "")).Where(n => n != "").Order()),
            allTeams.Count(t => t.DepartmentId == d.Id))).ToList();

        return new AccountsBoard(rows, teamRows, deptRows, cityNames.Select(c => new CityOption(c.Key, c.Value)).OrderBy(c => c.Name).ToList(),
            depts.Select(d => new DepartmentOption(d.Id, d.Name, d.MunicipalityId)).OrderBy(d => d.Name).ToList());
    }

    public async Task<Result<int>> AddAsync(int adminId, NewStaff request)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result<int>.Fail("Only the super admin can add staff accounts.");
        var name = request.FullName.Trim();
        var email = request.Email.Trim();
        if (name.Length is < 3 or > 120) return Result<int>.Fail("Write the person's full name (3 to 120 characters).");
        if (!email.Contains('@') || email.Length > 160) return Result<int>.Fail("Write a work email address.");
        if (!StaffRoles.Contains(request.Role)) return Result<int>.Fail("Choose a staff role.");
        if (await cities.FindAsync(request.MunicipalityId) is null) return Result<int>.Fail("Choose the city this person works for.");
        if (request.DepartmentId is int departmentId && (await departments.FindAsync(departmentId))?.MunicipalityId != request.MunicipalityId)
            return Result<int>.Fail("That department does not belong to the chosen city.");
        var job = string.IsNullOrWhiteSpace(request.JobTitle) ? null : request.JobTitle.Trim();
        if (job is { Length: > 80 }) return Result<int>.Fail("Keep the main job short (80 characters at most).");
        if (await userManager.FindByEmailAsync(email) is not null) return Result<int>.Fail("Someone already has this email address.");

        var user = new AppUser { UserName = email, Email = email, FullName = name, MunicipalityId = request.MunicipalityId, Role = request.Role, EmailConfirmed = true };
        // The person never sees this password: they choose their own from the emailed link.
        var created = await userManager.CreateAsync(user, $"Aa1!{Guid.NewGuid():N}");
        if (!created.Succeeded) return Result<int>.Fail(string.Join(" ", created.Errors.Select(e => e.Description)));

        if (request.DepartmentId is not null || job is not null)
        {
            staffMembers.Add(new StaffMember { UserId = user.Id, DepartmentId = request.DepartmentId, JobTitle = job });
            await unitOfWork.SaveChangesAsync();
        }
        await auth.SendPasswordResetAsync(email);
        return Result<int>.Ok(user.Id);
    }

    public async Task<Result> SetActiveAsync(int adminId, int userId, bool active)
    {
        if (!await IsSuperAdminAsync(adminId)) return Result.Fail("Only the super admin can turn accounts on or off.");
        var user = await users.FindAsync(userId);
        if (user is null || user.Role == Statuses.AppUserRole.Resident) return Result.Fail("Staff account not found.");
        if (user.Id == adminId) return Result.Fail("You cannot turn off your own account.");
        if (user.Role == Statuses.AppUserRole.Admin) return Result.Fail("The super admin account cannot be turned off here.");
        if (!active && await teams.AnyAsync(t => t.LeaderId == userId || t.SupervisorId == userId))
            return Result.Fail("This person leads or supervises a team. Give the team to someone else first.");

        user.IsActive = active;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    private async Task<bool> IsSuperAdminAsync(int userId) =>
        await users.FindAsync(userId) is { Role: Statuses.AppUserRole.Admin, MunicipalityId: null };

    private static int RoleOrder(string role) => role switch
    {
        Statuses.AppUserRole.Admin => 0, Statuses.AppUserRole.Manager => 1, Statuses.AppUserRole.Reviewer => 2,
        Statuses.AppUserRole.Supervisor => 3, Statuses.AppUserRole.TeamLeader => 4, _ => 5,
    };
}
