using Microsoft.AspNetCore.Identity;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Auth;

public sealed record AreaOption(int Id, string Name);

/// <summary>What the resident's profile screen shows about the signed-in person.</summary>
public sealed record ProfileView(string FullName, string Email, string Phone, int? HomeAreaId, string? HomeArea, DateTime MemberSince,
    int Reports, int Fixed, bool ShowFirstName, bool AllowContact, List<AreaOption> Areas, int UserId, string City, bool CityByHand, bool NameAsked)
{
    public string Initials => string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    public string FirstName => FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? FullName;
}

/// <summary>What a staff or crew member's own profile shows: who they are, where they work, and how they sign in.
/// <see cref="JobTitle"/> is their main job (their trade), set by the super admin on the accounts screen.</summary>
/// <summary>A crew a supervisor looks after, and whether it is out on a job now.</summary>
public sealed record SupervisedCrew(int Id, string Name, bool Busy);

public sealed record StaffProfileView(string FullName, string Email, string Phone, string Role, string RoleLabel, string? JobTitle, string Line, int Passkeys, IReadOnlyList<SupervisedCrew> Crews, int UserId = 0)
{
    public string Initials => CrewText.Initials(FullName);
}

/// <summary>A person's own account: details, home area, privacy switches and password. The email is the login, so it is shown but not changed here.</summary>
public interface IProfileService
{
    Task<ProfileView?> GetAsync(int userId);
    /// <summary>A staff or crew account (not a resident).</summary>
    Task<StaffProfileView?> GetStaffAsync(int userId);
    /// <summary>Name and phone of a staff or crew account; the email is the login and the job title is set by the super admin.</summary>
    Task<Result> UpdateStaffDetailsAsync(int userId, string fullName, string? phone);
    /// <summary>A resident's new name follows the same rules and the same check as at sign up. True: nothing is saved yet, ask "Is this your full name?" and send it again with <paramref name="nameIsRight"/>.</summary>
    Task<Result<bool>> UpdateDetailsAsync(int userId, string fullName, string? phone, int? homeAreaId, bool nameIsRight = false);
    Task<Result> SetPrivacyAsync(int userId, bool showFirstName, bool allowContact);
    Task<Result> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
}

public sealed class ProfileService(
    UserManager<AppUser> userManager,
    IRepository<AppUser> users,
    IRepository<UserSetting> settings,
    IRepository<Report> reports,
    IAreaRepository areas,
    ITeamRepository teams,
    IRepository<StaffMember> staffMembers,
    IRepository<Department> departments,
    IRepository<Municipality> municipalities,
    IFigureRepository figures,
    IAuthService auth,
    INameChecks names,
    TimeProvider clock,
    IUnitOfWork unitOfWork) : IProfileService
{
    public async Task<ProfileView?> GetAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return null;
        var cityAreas = user.MunicipalityId is int cityId ? await areas.ListForMunicipalityAsync(cityId) : [];
        var setting = await settings.FindAsync(userId);
        return new ProfileView(user.FullName, user.Email ?? "", user.PhoneNumber ?? "", user.HomeAreaId, cityAreas.FirstOrDefault(a => a.Id == user.HomeAreaId)?.Name,
            user.CreatedAt, await reports.CountAsync(r => r.ReporterId == userId), await reports.CountAsync(r => r.ReporterId == userId && r.Stage == Statuses.ReportStage.Closed),
            setting?.ShowFirstName ?? true, setting?.AllowContact ?? true, cityAreas.Select(a => new AreaOption(a.Id, a.Name)).OrderBy(a => a.Name).ToList(),
            user.Id, user.MunicipalityId is int own && await municipalities.FindAsync(own) is { } city ? CityName.Short(city.Name) : "",
            user.CityFoundBy == Statuses.CityFoundBy.Hand, user.NameState == Statuses.NameState.Asked);
    }

    public async Task<StaffProfileView?> GetStaffAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user is null || user.Role == Statuses.AppUserRole.Resident) return null;
        var staff = await staffMembers.FindAsync(userId);
        var team = await teams.FindForMemberAsync(userId);
        var departmentId = staff?.DepartmentId ?? team?.DepartmentId;
        var department = departmentId is int d ? await departments.FindAsync(d) : null;
        var cityId = user.MunicipalityId ?? department?.MunicipalityId;
        var city = cityId is int c ? (await municipalities.FindAsync(c))?.Name : null;
        // "Irbid, Roads Crew 4, Roads Department": the city, the crew and the department, whichever the person has.
        var line = string.Join(", ", new[] { city ?? (user.Role == Statuses.AppUserRole.Admin ? "All cities" : null), team?.Name, department?.Name }.Where(p => !string.IsNullOrEmpty(p)));
        // The crews a supervisor looks after.
        var supervised = await teams.ListOpenAsync(t => t.SupervisorId == userId);
        var busy = supervised.Count == 0 ? [] : (await figures.ListTeamStatusAsync()).Where(s => s.Status == "busy").Select(s => s.TeamId).ToHashSet();
        var crews = supervised.OrderBy(t => t.Name).Select(t => new SupervisedCrew(t.Id, t.Name, busy.Contains(t.Id))).ToList();
        var passkeys = (await userManager.GetPasskeysAsync(user)).Count;
        var role = team?.LeaderId == userId ? Statuses.AppUserRole.TeamLeader : user.Role;
        return new StaffProfileView(user.FullName, user.Email ?? "", user.PhoneNumber ?? "", role, CrewText.Role(role), CrewText.JobTitle(staff?.JobTitle), line, passkeys, crews, user.Id);
    }

    public async Task<Result> UpdateStaffDetailsAsync(int userId, string fullName, string? phone)
    {
        var user = await users.FindAsync(userId);
        if (user is null || user.Role == Statuses.AppUserRole.Resident) return Result.Fail("Account not found.");
        return await UpdateDetailsAsync(userId, fullName, phone, user.HomeAreaId);
    }

    public async Task<Result<bool>> UpdateDetailsAsync(int userId, string fullName, string? phone, int? homeAreaId, bool nameIsRight = false)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return Result<bool>.Fail("Account not found.");
        fullName = fullName.Trim();
        if (fullName.Length is < 3 or > 120) return Result<bool>.Fail("Write your full name (3 to 120 characters).");
        // Only a new name is looked at: the names of older accounts stay as they are. Staff names are the work of the super admin.
        var newName = user.Role == Statuses.AppUserRole.Resident && fullName != user.FullName;
        if (newName && NameRules.Problem(fullName = NameRules.Tidy(fullName)) is { } problem) return Result<bool>.Fail(problem);
        var digits = phone?.Count(char.IsDigit) ?? 0;
        if (!string.IsNullOrWhiteSpace(phone) && digits is < 8 or > 13) return Result<bool>.Fail("Write a mobile number such as 079 123 4567.");
        if (homeAreaId is int areaId && !(await areas.ListForMunicipalityAsync(user.MunicipalityId ?? 0)).Any(a => a.Id == areaId)) return Result<bool>.Fail("Choose one of the areas of your city.");
        if (newName)
        {
            var odd = await names.LooksOddAsync(fullName);
            if (odd && !nameIsRight) return Result<bool>.Ok(true);
            user.NameState = odd ? Statuses.NameState.Look : null;
            user.NameStateAt = odd ? clock.GetUtcNow().UtcDateTime : null;
        }

        var renamed = fullName != user.FullName;
        user.FullName = fullName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : JordanPhone.Normalize(phone);
        user.HomeAreaId = homeAreaId;
        await unitOfWork.SaveChangesAsync();
        // The bar at the top reads the name from the sign-in cookie, so the cookie gets the new one now.
        if (renamed) await auth.KeepSignedInAsync(user);
        return Result<bool>.Ok(false);
    }

    public async Task<Result> SetPrivacyAsync(int userId, bool showFirstName, bool allowContact)
    {
        if (await users.FindAsync(userId) is null) return Result.Fail("Account not found.");
        var setting = await settings.FindAsync(userId);
        if (setting is null) { setting = new UserSetting { UserId = userId }; settings.Add(setting); }
        setting.ShowFirstName = showFirstName;
        setting.AllowContact = allowContact;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return Result.Fail("Account not found.");
        var changed = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!changed.Succeeded) return Result.Fail(string.Join(" ", changed.Errors.Select(e => e.Description)));
        await auth.KeepSignedInAsync(user);
        await auth.TellPasswordChangedAsync(user);
        return Result.Ok();
    }
}
