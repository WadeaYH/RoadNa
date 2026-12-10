using Microsoft.AspNetCore.Identity;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Auth;

public sealed record AreaOption(int Id, string Name);

/// <summary>What the resident's profile screen shows about the signed-in person.</summary>
public sealed record ProfileView(string FullName, string Email, string Phone, int? HomeAreaId, string? HomeArea, DateTime MemberSince,
    int Reports, int Fixed, bool ShowFirstName, bool AllowContact, List<AreaOption> Areas)
{
    public string Initials => string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    public string FirstName => FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? FullName;
}

/// <summary>A person's own account: details, home area, privacy switches and password. The email is the login, so it is shown but not changed here.</summary>
public interface IProfileService
{
    Task<ProfileView?> GetAsync(int userId);
    Task<Result> UpdateDetailsAsync(int userId, string fullName, string? phone, int? homeAreaId);
    Task<Result> SetPrivacyAsync(int userId, bool showFirstName, bool allowContact);
    Task<Result> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
}

public sealed class ProfileService(
    UserManager<AppUser> userManager,
    IRepository<AppUser> users,
    IRepository<UserSetting> settings,
    IRepository<Report> reports,
    IAreaRepository areas,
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
            setting?.ShowFirstName ?? true, setting?.AllowContact ?? true, cityAreas.Select(a => new AreaOption(a.Id, a.Name)).OrderBy(a => a.Name).ToList());
    }

    public async Task<Result> UpdateDetailsAsync(int userId, string fullName, string? phone, int? homeAreaId)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return Result.Fail("Account not found.");
        fullName = fullName.Trim();
        if (fullName.Length is < 3 or > 120) return Result.Fail("Write your full name (3 to 120 characters).");
        var digits = phone?.Count(char.IsDigit) ?? 0;
        if (!string.IsNullOrWhiteSpace(phone) && digits is < 8 or > 13) return Result.Fail("Write a mobile number such as 079 123 4567.");
        if (homeAreaId is int areaId && !(await areas.ListForMunicipalityAsync(user.MunicipalityId ?? 0)).Any(a => a.Id == areaId)) return Result.Fail("Choose one of the areas of your city.");

        user.FullName = fullName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : JordanPhone.Normalize(phone);
        user.HomeAreaId = homeAreaId;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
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
        return changed.Succeeded ? Result.Ok() : Result.Fail(string.Join(" ", changed.Errors.Select(e => e.Description)));
    }
}
