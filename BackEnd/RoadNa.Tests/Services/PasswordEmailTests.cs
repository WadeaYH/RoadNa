using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Email;

namespace RoadNa.Tests.Services;

/// <summary>The links that choose a password and the email after it, with the real settings of the site (AuthModule). A list takes the place of the mail server.</summary>
public class PasswordEmailTests : ServiceTest
{
    private sealed class Outbox : IEmailService
    {
        public List<(string To, EmailMessage Email)> Sent { get; } = [];
        public bool Throws { get; set; }
        public Task SendAsync(string to, EmailMessage message)
        {
            if (Throws) throw new InvalidOperationException("no mail server");
            Sent.Add((to, message));
            return Task.CompletedTask;
        }
        public Task<bool> SendSecretAsync(string to, EmailMessage message) => throw new NotSupportedException();
        public Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body) => throw new NotSupportedException();
    }

    private sealed class Host : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private const string Email = "lina@example.com", First = "First-pass-1!", Second = "Second-pass-2!", Ready = "Your RoadNa account is ready", Changed = "Your RoadNa password was changed", Reset = "Reset your RoadNa password";
    private readonly Outbox mail = new();

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        new AuthModule().Register(services, new ConfigurationBuilder().Build());
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());   // no key files from a test
        services.AddSingleton<IEmailService>(mail);
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new Host());
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.Configure<AppOptions>(o => o.PublicUrl = "https://roadna.example");
    }

    private IAuthService Auth => Get<IAuthService>();
    private UserManager<AppUser> Users => Get<UserManager<AppUser>>();
    private string[] Subjects => mail.Sent.Select(m => m.Email.Subject).ToArray();

    private string TokenOf(EmailMessage email)
    {
        var link = Regex.Match(email.Text, @"https://roadna\.example/account/reset-password\?email=lina%40example\.com&token=(\S+)");
        Assert.True(link.Success);
        return Uri.UnescapeDataString(link.Groups[1].Value);
    }

    /// <summary>The same token, made some time earlier. It starts with the moment it was made.</summary>
    private string Older(string token, string provider, TimeSpan age)
    {
        var protector = Get<IDataProtectionProvider>().CreateProtector(provider);
        var inside = protector.Unprotect(Convert.FromBase64String(token));
        var made = BinaryPrimitives.ReadInt64LittleEndian(inside);
        Assert.InRange(DateTime.UtcNow - new DateTime(made, DateTimeKind.Utc), TimeSpan.Zero, TimeSpan.FromMinutes(5));
        BinaryPrimitives.WriteInt64LittleEndian(inside, made - age.Ticks);
        return Convert.ToBase64String(protector.Protect(inside));
    }

    private const string ResetProvider = "DataProtectorTokenProvider";

    private async Task<AppUser> NewStaffAsync(string role = Statuses.AppUserRole.Supervisor)
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var added = await Get<IStaffAccountService>().AddAsync(admin.Id, new NewStaff("Lina Omari", Email, role, w.City.Id, w.Department.Id));
        Assert.True(added.Succeeded, added.Error);
        return (await Users.FindByEmailAsync(Email))!;
    }

    [Fact]
    public async Task New_staff_get_their_own_email_and_its_link_works_one_time()
    {
        var person = await NewStaffAsync();
        var (to, email) = Assert.Single(mail.Sent);
        Assert.Equal((Email, Ready), (to, email.Subject));
        Assert.Contains($"Supervisor, {CityName.Short((await Fresh().Municipalities.FindAsync(person.MunicipalityId))!.Name)}", email.Text);
        Assert.Contains($"Log in with {Email}", email.Text);
        Assert.DoesNotContain("ignore", email.Text);

        var token = TokenOf(email);
        Assert.False((await Auth.ResetPasswordAsync(Email, token, "short")).Succeeded);          // a bad password does not use the link up
        Assert.True((await Auth.ResetPasswordAsync(Email, token, First)).Succeeded);
        Assert.True(await Users.CheckPasswordAsync(person, First));
        Assert.False((await Auth.ResetPasswordAsync(Email, token, Second)).Succeeded);
        Assert.True(await Users.CheckPasswordAsync(person, First));
        Assert.Equal([Ready, Changed], Subjects);
    }

    [Theory]
    [InlineData(29, true)]
    [InlineData(31, false)]
    [InlineData(3 * 24 * 60 - 1, false)]
    public async Task A_reset_link_still_stops_after_30_minutes(int minutes, bool works)
    {
        var person = await NewStaffAsync();
        Assert.NotNull(await Auth.SendPasswordResetAsync(Email));
        Assert.Equal([Ready, Reset], Subjects);
        var token = Older(TokenOf(mail.Sent[^1].Email), ResetProvider, TimeSpan.FromMinutes(minutes));
        Assert.Equal(works, (await Auth.ResetPasswordAsync(Email, token, First)).Succeeded);
        Assert.Equal(works, await Users.CheckPasswordAsync(person, First));
    }

    [Theory]
    [InlineData(31, true)]
    [InlineData(3 * 24 * 60 - 1, true)]
    [InlineData(3 * 24 * 60 + 1, false)]
    public async Task The_first_link_works_for_3_days(int minutes, bool works)
    {
        await NewStaffAsync();
        var token = Older(TokenOf(mail.Sent[0].Email), FirstLinkTokenProvider.Provider, TimeSpan.FromMinutes(minutes));
        Assert.Equal(works, (await Auth.ResetPasswordAsync(Email, token, First)).Succeeded);
    }

    [Fact]
    public async Task The_first_link_stops_when_a_reset_link_was_used_first_or_the_account_is_turned_off()
    {
        var person = await NewStaffAsync();
        var first = TokenOf(mail.Sent[0].Email);
        await Auth.SendPasswordResetAsync(Email);
        Assert.True((await Auth.ResetPasswordAsync(Email, TokenOf(mail.Sent[^1].Email), First)).Succeeded);
        Assert.False((await Auth.ResetPasswordAsync(Email, first, Second)).Succeeded);

        await Auth.SendFirstLinkAsync(person);
        var again = TokenOf(mail.Sent[^1].Email);
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        Assert.True((await Get<IStaffAccountService>().SetActiveAsync(admin.Id, person.Id, false)).Succeeded);
        Assert.False((await Auth.ResetPasswordAsync(Email, again, Second)).Succeeded);
    }

    [Fact]
    public async Task An_unknown_email_gets_nothing_and_no_failed_try_sends_an_email()
    {
        await NewStaffAsync();
        mail.Sent.Clear();
        Assert.Null(await Auth.SendPasswordResetAsync("nobody@example.com"));
        Assert.False((await Auth.ResetPasswordAsync("nobody@example.com", "x", First)).Succeeded);
        Assert.False((await Auth.ResetPasswordAsync(Email, "x", First)).Succeeded);
        Assert.Empty(mail.Sent);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Resident)]
    [InlineData(Statuses.AppUserRole.TeamLeader)]
    [InlineData(Statuses.AppUserRole.TeamMember)]
    [InlineData(Statuses.AppUserRole.Manager)]
    public async Task A_change_in_the_profile_sends_one_email_and_only_when_it_worked(string role)
    {
        Get<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = Services };
        var person = await PersonAsync(role);
        var profile = Get<IProfileService>();
        Assert.False((await profile.ChangePasswordAsync(person.Id, "Wrong-pass-1!", Second)).Succeeded);
        Assert.Empty(mail.Sent);
        Assert.True((await profile.ChangePasswordAsync(person.Id, First, Second)).Succeeded);

        var (to, email) = Assert.Single(mail.Sent);
        Assert.Equal((person.Email, Changed), (to, email.Subject));
        Assert.Contains($"{AmmanTime.Full(Clock.GetUtcNow().UtcDateTime)}, Jordan time", email.Text);
        Assert.Contains("https://roadna.example/account/forgot-password", email.Text);
        Assert.DoesNotContain(Second, email.Text + email.Html);
    }

    [Fact]
    public async Task The_new_password_counts_when_the_email_cannot_be_sent()
    {
        Get<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = Services };
        var person = await PersonAsync(Statuses.AppUserRole.Resident);
        var reset = await Users.GeneratePasswordResetTokenAsync(person);
        mail.Throws = true;
        Assert.True((await Auth.ResetPasswordAsync(person.Email!, reset, Second)).Succeeded);
        Assert.True(await Users.CheckPasswordAsync(person, Second));
        Assert.True((await Get<IProfileService>().ChangePasswordAsync(person.Id, Second, First)).Succeeded);
        Assert.True(await Users.CheckPasswordAsync(person, First));
    }

    private async Task<AppUser> PersonAsync(string role)
    {
        var made = await AddUserAsync(await AddCityAsync("QP", live: true), role);
        var person = (await Users.FindByIdAsync(made.Id.ToString()))!;
        Assert.True((await Users.AddPasswordAsync(person, First)).Succeeded);
        return person;
    }
}
