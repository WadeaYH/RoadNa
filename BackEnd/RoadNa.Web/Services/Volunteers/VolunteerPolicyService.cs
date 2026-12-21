using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// A city's volunteer policy. A resident becomes available by reading the newest version and signing it;
/// when the city publishes a new version, everybody in that city has to sign again.
/// </summary>
public interface IVolunteerPolicyService
{
    Task<Result<VolunteerPolicy>> PublishAsync(int managerId, string body, string? changes);
    Task<VolunteerPolicy?> GetCurrentAsync(int municipalityId);
    /// <summary>Signs the newest policy of the person's city with the pen drawing, or with the typed name.</summary>
    Task<Result> SignAsync(int userId, string? typedName, byte[]? signaturePng);
    Task<bool> HasSignedCurrentAsync(int userId);
    /// <summary>A resident who signed the newest policy can pause and resume volunteering. The signature stays valid.</summary>
    Task<Result> SetAvailableAsync(int userId, bool available);
}

public sealed class VolunteerPolicyService(
    IRepository<VolunteerPolicy> policies,
    IRepository<VolunteerSignature> signatures,
    IRepository<AppUser> users,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock, ICurrentUser current) : IVolunteerPolicyService
{
    private const int MaxSignatureBytes = 200_000;

    public async Task<Result<VolunteerPolicy>> PublishAsync(int managerId, string body, string? changes)
    {
        var manager = await users.FindAsync(managerId);
        if (CityManagers.CityOf(manager, current.MunicipalityId) is not int cityId) return Result<VolunteerPolicy>.Fail("Only a city manager can publish the policy.");
        body = body.Trim();
        if (body.Length < 20) return Result<VolunteerPolicy>.Fail("Write the policy text (at least 20 characters).");
        if (changes is { Length: > 400 }) return Result<VolunteerPolicy>.Fail("The summary of changes is too long (up to 400 characters).");

        var last = (await policies.ListAsync(p => p.MunicipalityId == cityId)).MaxBy(p => p.Version);
        var policy = new VolunteerPolicy
        {
            MunicipalityId = cityId, Version = (last?.Version ?? 0) + 1, Body = body, Changes = changes?.Trim(),
            PublishedById = managerId, PublishedAt = clock.GetUtcNow().UtcDateTime,
        };
        policies.Add(policy);

        // A new version: every volunteer of the city must sign it again before they can apply.
        foreach (var volunteer in await users.ListAsync(u => u.MunicipalityId == cityId && u.VolunteerAvailable))
        {
            volunteer.VolunteerAvailable = false;
            notifications.Send(volunteer.Id, null, NotificationKinds.PolicyChanged, "The volunteer policy changed. Please read and sign it again.");
        }
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerPolicy>.Ok(policy);
    }

    public async Task<VolunteerPolicy?> GetCurrentAsync(int municipalityId) =>
        (await policies.ListAsync(p => p.MunicipalityId == municipalityId)).MaxBy(p => p.Version);

    public async Task<Result> SignAsync(int userId, string? typedName, byte[]? signaturePng)
    {
        var user = await users.FindAsync(userId);
        if (user?.MunicipalityId is not int cityId) return Result.Fail("Only residents of a city can volunteer.");
        var policy = await GetCurrentAsync(cityId);
        if (policy is null) return Result.Fail("Your city has not published a volunteer policy yet.");
        if (await signatures.AnyAsync(s => s.UserId == userId && s.PolicyId == policy.Id)) return Result.Fail("You already signed this version.");

        typedName = typedName?.Trim();
        var drewIt = signaturePng is { Length: > 0 };
        if (!drewIt && (typedName is null || typedName.Length < 2 || typedName.Length > 120)) return Result.Fail("Sign with the pen or type your full name.");
        if (signaturePng is { Length: > MaxSignatureBytes }) return Result.Fail("The signature picture is too big.");

        signatures.Add(new VolunteerSignature { UserId = userId, PolicyId = policy.Id, SignaturePng = drewIt ? signaturePng : null, TypedName = typedName, SignedAt = clock.GetUtcNow().UtcDateTime });
        user.VolunteerAvailable = true;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<bool> HasSignedCurrentAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user?.MunicipalityId is not int cityId) return false;
        var policy = await GetCurrentAsync(cityId);
        return policy is not null && await signatures.AnyAsync(s => s.UserId == userId && s.PolicyId == policy.Id);
    }

    public async Task<Result> SetAvailableAsync(int userId, bool available)
    {
        var user = await users.FindAsync(userId);
        if (user is null) return Result.Fail("Account not found.");
        if (!await HasSignedCurrentAsync(userId)) return Result.Fail("Read and sign the volunteer policy first.");
        user.VolunteerAvailable = available;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }
}
