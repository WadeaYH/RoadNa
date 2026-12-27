using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Email;
using RoadNa.Web.Services.Live;
using RoadNa.Web.Services.Reports;

namespace RoadNa.Web.Services.Auth;

/// <param name="Browser">The random word in this browser's cookie: the email must be confirmed in the same browser (SignUpCodeService).</param>
/// <param name="FoundCities">The cities the server itself found by location in this browser. Any other city counts as chosen by hand.</param>
public sealed record RegisterRequest(string FullName, string Email, string Password, string Phone, int? CityId, int? AreaId, string? Browser = null, IReadOnlyCollection<int>? FoundCities = null);

public enum SignInStatus { Success, WrongLogin, LockedOut, Disabled }

public sealed record SignUpArea(int Id, string Name);
public sealed record SignUpCity(int Id, string Name, List<SignUpArea> Areas);
/// <summary>The cities a new resident can join (live, and every opening check still passes), and the ones they cannot join now.</summary>
public sealed record SignUpPlaces(List<SignUpCity> Open, List<string> NotYet);

public sealed record SignInOutcome(SignInStatus Status, string? Role);

/// <summary>Create an account, sign in and out, and reset a forgotten password. The controllers only call this.</summary>
public interface IAuthService
{
    Task<SignUpPlaces> GetSignUpPlacesAsync();
    Task<IdentityResult> RegisterResidentAsync(RegisterRequest request);
    Task<SignInOutcome> SignInAsync(string email, string password, bool remember);
    Task SignOutAsync();
    /// <summary>After a password change: keeps this browser signed in, while every other one is signed out.</summary>
    Task KeepSignedInAsync(AppUser user);
    /// <summary>Emails a reset link. Returns the link (so development can show it), or null when the email is unknown.</summary>
    Task<string?> SendPasswordResetAsync(string email);
    Task<IdentityResult> ResetPasswordAsync(string email, string token, string newPassword);
}

public sealed class AuthService(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IMunicipalityRepository municipalities,
    ICityCheckService checks,
    IRepository<UserSetting> settings,
    IUnitOfWork unitOfWork,
    IEmailService email,
    ISignUpCodeService codes,
    INameChecks names,
    ILiveSignals live,
    ICurrentUser current,
    TimeProvider clock,
    IOptions<AppOptions> app) : IAuthService
{
    private static readonly IdentityError LinkTooOld = new() { Code = nameof(IdentityErrorDescriber.InvalidToken), Description = "This link does not work any more. Ask for a new one." };

    // Sign up closes by itself when something the city needs is missing (its manager was turned off, say).
    // Nobody is signed in on this page, so every city is seen.
    public async Task<SignUpPlaces> GetSignUpPlacesAsync()
    {
        var check = await checks.ListAsync();
        var cities = (await municipalities.ListAsync())
            .Select(c => (Id: c.Id, Name: CityName.Short(c.Name), Open: check[c.Id].SignUpOpen))
            .OrderBy(c => c.Name)
            .ToList();
        return new SignUpPlaces(
            cities.Where(c => c.Open).Select(c => new SignUpCity(c.Id, c.Name, check[c.Id].OpenAreas.Select(a => new SignUpArea(a.Id, a.Name)).ToList())).ToList(),
            cities.Where(c => !c.Open).Select(c => c.Name).ToList());
    }

    public async Task<IdentityResult> RegisterResidentAsync(RegisterRequest request)
    {
        var name = NameRules.Tidy(request.FullName);
        if (NameRules.Problem(name) is { } problem) return Refused("Name", problem);

        // Only ids come from the form, and both are checked here: an open city, and an area of that city.
        var places = await GetSignUpPlacesAsync();
        if (places.Open.Count == 0) return Refused("City", "RoadNa is not open in any city yet, so you cannot create an account now.");
        var city = places.Open.FirstOrDefault(c => c.Id == request.CityId);
        if (city is null) return Refused("City", "Choose your city. We cannot take reports from the others yet.");
        var home = city.Areas.FirstOrDefault(a => a.Id == request.AreaId);
        if (home is null) return Refused("Area", $"Choose your area in {city.Name}.");

        // Asked again here, whatever the page showed: without a confirmed email no account is made.
        if (await codes.FindConfirmedAsync(request.Email, request.Browser) is not { } confirmed) return Refused("Email", codes.Closed ?? "Confirm your email first. Press \"Send a code\" beside it.");

        // The question about the name started when the person left the first step, so this rarely waits.
        var odd = await names.LooksOddAsync(name);
        var user = new AppUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = true,
            FullName = name,
            NameState = odd ? Statuses.NameState.Look : null,
            NameStateAt = odd ? clock.GetUtcNow().UtcDateTime : null,
            CityFoundBy = request.FoundCities?.Contains(city.Id) == true ? Statuses.CityFoundBy.Location : Statuses.CityFoundBy.Hand,
            PhoneNumber = JordanPhone.Normalize(request.Phone),
            MunicipalityId = city.Id,
            HomeAreaId = home.Id,
            Role = Statuses.AppUserRole.Resident,
        };

        var result = await users.CreateAsync(user, request.Password);
        if (result.Succeeded)
        {
            settings.Add(new UserSetting { UserId = user.Id });
            await unitOfWork.SaveChangesAsync();
            await codes.UseAsync(confirmed);
        }
        // Another tab made the account a moment ago: do not say so, the email of that account knows it.
        else if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
            return Refused("Email", "Confirm your email first. Press \"Send a code\" beside it.");
        return result;
    }

    // The code says which step of the sign up page to open again.
    private static IdentityResult Refused(string code, string why) => IdentityResult.Failed(new IdentityError { Code = code, Description = why });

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

    public async Task SignOutAsync()
    {
        await signIn.SignOutAsync();
        if (current.UserId is int me) live.SignedOut(me);
    }

    public Task KeepSignedInAsync(AppUser user) => signIn.RefreshSignInAsync(user);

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
