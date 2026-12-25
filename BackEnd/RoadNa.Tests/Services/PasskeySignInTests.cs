using System.Buffers.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests.Services;

/// <summary>Signing in with a passkey counts as signing in: a city's manager who only uses a passkey has "signed in".</summary>
public class PasskeySignInTests : ServiceTest
{
    // The browser's answer needs a real device to sign it, so only that check is replaced.
    private sealed class DeviceSaysYes(UserManager<AppUser> users, Microsoft.AspNetCore.Http.IHttpContextAccessor http, IUserClaimsPrincipalFactory<AppUser> claims,
        Microsoft.Extensions.Options.IOptions<IdentityOptions> options, Microsoft.Extensions.Logging.ILogger<SignInManager<AppUser>> log,
        Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider schemes, IUserConfirmation<AppUser> confirmation)
        : SignInManager<AppUser>(users, http, claims, options, log, schemes, confirmation)
    {
        public override Task<SignInResult> PasskeySignInAsync(string credentialJson) => Task.FromResult(SignInResult.Success);
    }

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddIdentityCore<AppUser>().AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager<DeviceSaysYes>();
        services.AddScoped<IPasskeyService, PasskeyService>();
    }

    private async Task<(AppUser User, string Answer)> WithPasskeyAsync()
    {
        var made = await AddUserAsync(await AddCityAsync("QA"), Statuses.AppUserRole.Manager);
        await ChangeAsync(db => db.Users.Single(u => u.Id == made.Id).SecurityStamp = Guid.NewGuid().ToString());
        var id = Guid.NewGuid().ToByteArray();
        var users = Get<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(made.Id.ToString()))!;
        var saved = await users.AddOrUpdatePasskeyAsync(user, new UserPasskeyInfo(id, [1], DateTimeOffset.UtcNow, 0, [], true, false, false, [1], [1]));
        Assert.True(saved.Succeeded);
        return (user, $$"""{"id":"{{Base64Url.EncodeToString(id)}}"}""");
    }

    [Fact]
    public async Task It_writes_when_the_person_signed_in()
    {
        var (user, answer) = await WithPasskeyAsync();
        Assert.True(await Get<IPasskeyService>().SignInAsync(answer));
        Assert.Equal(Clock.GetUtcNow().UtcDateTime, (await Fresh().Users.SingleAsync(u => u.Id == user.Id)).LastLoginAt);
    }

    [Fact]
    public async Task A_turned_off_account_or_an_unknown_passkey_does_not_get_in()
    {
        var (user, answer) = await WithPasskeyAsync();
        await ChangeAsync(db => db.Users.Single(u => u.Id == user.Id).IsActive = false);
        Assert.False(await Get<IPasskeyService>().SignInAsync(answer));
        Assert.False(await Get<IPasskeyService>().SignInAsync("""{"id":"AAAA"}"""));
        Assert.False(await Get<IPasskeyService>().SignInAsync("nonsense"));
        Assert.Null((await Fresh().Users.SingleAsync(u => u.Id == user.Id)).LastLoginAt);
    }
}
