using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Email;

namespace RoadNa.Web.Services.Auth;

public sealed record RegisterRequest(string FullName, string Email, string Password, string Phone, string AreaName);

public enum SignInStatus { Success, WrongLogin, LockedOut, Disabled }

public sealed record SignUpPlace(string? City, List<string> Areas);

public sealed record SignInOutcome(SignInStatus Status, string? Role);

/// <summary>Create an account, sign in and out, and reset a forgotten password. The controllers only call this.</summary>
public interface IAuthService
{
    /// <summary>The city a new resident joins, and the areas they can pick as their home.</summary>
    Task<SignUpPlace> GetSignUpPlaceAsync();
    Task<IdentityResult> RegisterResidentAsync(RegisterRequest request);
    Task<SignInOutcome> SignInAsync(string email, string password, bool remember);
    Task SignOutAsync();
    /// <summary>Emails a reset link. Returns the link (so development can show it), or null when the email is unknown.</summary>
    Task<string?> SendPasswordResetAsync(string email);
    Task<IdentityResult> ResetPasswordAsync(string email, string token, string newPassword);
}

public sealed class AuthService(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IMunicipalityRepository municipalities,
    IAreaRepository areas,
    IRepository<UserSetting> settings,
    IUnitOfWork unitOfWork,
    IEmailService email,
    IOptions<AppOptions> app) : IAuthService
{
    // The sign-up form is for Greater Irbid today. Other cities will choose theirs when they go live.
    private const string DefaultCityCode = "IR";
    private static readonly IdentityError LinkTooOld = new() { Code = nameof(IdentityErrorDescriber.InvalidToken), Description = "This link does not work any more. Ask for a new one." };

    public async Task<SignUpPlace> GetSignUpPlaceAsync()
    {
        var city = await municipalities.FindByCodeAsync(DefaultCityCode);
        if (city is null) return new SignUpPlace(null, []);
        return new SignUpPlace(city.Name, (await areas.ListForMunicipalityAsync(city.Id)).Select(a => a.Name).ToList());
    }

    public async Task<IdentityResult> RegisterResidentAsync(RegisterRequest request)
    {
        var city = await municipalities.FindByCodeAsync(DefaultCityCode);
        if (city is null)
            return IdentityResult.Failed(new IdentityError { Description = "The city is not set up yet." });

        var cityAreas = await areas.ListForMunicipalityAsync(city.Id);
        var home = cityAreas.FirstOrDefault(a => a.Name == request.AreaName);

        var user = new AppUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            PhoneNumber = JordanPhone.Normalize(request.Phone),
            MunicipalityId = city.Id,
            HomeAreaId = home?.Id,
            Role = Statuses.AppUserRole.Resident,
        };

        var result = await users.CreateAsync(user, request.Password);
        if (result.Succeeded)
        {
            settings.Add(new UserSetting { UserId = user.Id });
            await unitOfWork.SaveChangesAsync();
        }
        return result;
    }

    public async Task<SignInOutcome> SignInAsync(string email, string password, bool remember)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null) return new SignInOutcome(SignInStatus.WrongLogin, null);
        if (!user.IsActive) return new SignInOutcome(SignInStatus.Disabled, null);

        var result = await signIn.PasswordSignInAsync(user, password, remember, lockoutOnFailure: true);
        if (result.IsLockedOut) return new SignInOutcome(SignInStatus.LockedOut, null);
        if (!result.Succeeded) return new SignInOutcome(SignInStatus.WrongLogin, null);

        user.LastLoginAt = DateTime.UtcNow;
        await users.UpdateAsync(user);
        return new SignInOutcome(SignInStatus.Success, user.Role);
    }

    public Task SignOutAsync() => signIn.SignOutAsync();

    public async Task<string?> SendPasswordResetAsync(string emailAddress)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null) return null;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = $"{app.Value.PublicUrl}/account/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        await email.SendAsync(user.Email!, "Reset your RoadNa password",
            $"Hello {user.FullName},\n\nOpen this link to choose a new password. It works for 30 minutes.\n{link}\n\nIf you did not ask for this, ignore this message.");
        return link;
    }

    public async Task<IdentityResult> ResetPasswordAsync(string emailAddress, string token, string newPassword)
    {
        var user = await users.FindByEmailAsync(emailAddress.Trim());
        if (user is null)
            return IdentityResult.Failed(LinkTooOld);
        var result = await users.ResetPasswordAsync(user, token, newPassword);
        // A used or old link: say what to do instead of Identity's "Invalid token."
        return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)) ? IdentityResult.Failed(LinkTooOld) : result;
    }
}
