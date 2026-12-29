using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Email;
using Microsoft.Extensions.Hosting;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Tests.Services;

/// <summary>Sign up: the person chooses an open city, then an area of that city.</summary>
public class SignUpTests : ServiceTest
{
    /// <summary>Keeps what would be sent. <see cref="Fails"/>: the mail server does not answer.</summary>
    private sealed class Outbox : IEmailService
    {
        public Task<bool> SendLetterAsync(string to, string replyTo, string subject, string body) => throw new NotSupportedException();
        public List<(string To, string Subject, string Body)> Sent { get; } = [];
        public bool Fails { get; set; }
        public Task SendAsync(string to, EmailMessage message) => Task.CompletedTask;
        public Task<bool> SendSecretAsync(string to, EmailMessage message)
        {
            if (!Fails) Sent.Add((to, message.Subject, message.Text));
            return Task.FromResult(!Fails);
        }
    }

    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "RoadNa.Tests";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private readonly Outbox mail = new();
    private readonly SignUpOptions secret = new() { CodeKey = new string('k', 64) };   // only for these tests
    private readonly SmtpOptions smtp = new() { Enabled = true };
    private readonly Host host = new("Production");
    private const string Resident = "new.resident@example.com";

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true).AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager();
        services.AddOptions<AppOptions>();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(secret));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(smtp));
        services.AddSingleton<IHostEnvironment>(host);
        services.AddSingleton<IEmailService>(mail);
        services.AddMemoryCache();
        services.AddSingleton<INameChecks, NameChecks>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ISignUpCodeService, SignUpCodeService>();
        services.AddScoped<IHomeCityService, HomeCityService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<INameReviewService, NameReviewService>();
    }

    private ISignUpCodeService Codes => Get<ISignUpCodeService>();
    private string Code => System.Text.RegularExpressions.Regex.Match(mail.Sent[^1].Body, @"\d{6}").Value;
    private string Wrong => Code == "111111" ? "222222" : "111111";
    private Task<int> RowsAsync() => Fresh().SignUpCodes.CountAsync(c => c.Email == Resident.ToUpper());

    /// <summary>Sends a code and gives back the word of this browser.</summary>
    private async Task<string> AskAsync(string email = Resident, string? browser = null)
    {
        var sent = await Codes.SendAsync(email, browser);
        Assert.True(sent.Succeeded, sent.Error);
        return sent.Value.Browser!;
    }

    private async Task<string> ConfirmAsync(string email = Resident)
    {
        var browser = await AskAsync(email);
        Assert.True((await Codes.CheckAsync(email, Code, browser)).Succeeded);
        return browser;
    }

    private async Task<(Municipality City, Area Area)> CityAsync(string code, string status = Statuses.MunicipalityLive, bool withArea = true)
    {
        var city = new Municipality { Code = code, Name = $"Greater {code} Municipality", Status = status };
        city.Boundary = Square();
        var area = new Area { Municipality = city, Name = $"{code} centre", CenterLat = 32m, CenterLng = 36m };
        await ChangeAsync(db =>
        {
            db.Municipalities.Add(city);
            if (withArea) db.Areas.Add(area);
            // Everything else an open city needs: hours for each priority and a manager who has signed in. (These cities have no kinds of problem.)
            db.SlaTargets.AddRange(Statuses.SlaTargetPriority.All.Select(p => new SlaTarget { Municipality = city, Priority = p, RespondHours = 1, FixHours = 4 }));
            var email = $"manager-{code}@roadna.test";
            db.Users.Add(new AppUser
            {
                Municipality = city, Role = Statuses.AppUserRole.Manager, FullName = "Test manager", LastLoginAt = DateTime.UtcNow,
                UserName = email, Email = email, NormalizedUserName = email.ToUpperInvariant(), NormalizedEmail = email.ToUpperInvariant(),
            });
        });
        return (city, area);
    }

    private static RegisterRequest Request(int? city, int? area, string? browser = null, int[]? found = null, string name = "Lina Omari") =>
        new(name, Resident, "Test-pass-1!", "0791234567", city, area, browser, found);

    [Fact]
    public async Task A_person_joins_the_open_city_and_area_they_chose()
    {
        await CityAsync("Q1");
        var (second, area) = await CityAsync("Q2");

        var places = await Get<IAuthService>().GetSignUpPlacesAsync();
        Assert.Equal(["Q1", "Q2"], places.Open.Select(c => c.Name));
        var result = await Get<IAuthService>().RegisterResidentAsync(Request(second.Id, area.Id, await ConfirmAsync()));

        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));
        var made = await Fresh().Users.SingleAsync(u => u.Email == Resident);
        Assert.Equal(second.Id, made.MunicipalityId);
        Assert.Equal(area.Id, made.HomeAreaId);
    }

    [Fact]
    public async Task An_area_of_another_city_or_no_area_is_refused()
    {
        var (_, firstArea) = await CityAsync("Q1");
        var (second, _) = await CityAsync("Q2");

        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(second.Id, firstArea.Id))).Succeeded);
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(second.Id, null))).Succeeded);
        Assert.False(await Fresh().Users.AnyAsync(u => u.Email == Resident));
    }

    [Fact]
    public async Task A_city_that_is_not_live_or_has_no_areas_cannot_be_joined()
    {
        await CityAsync("Q1");
        var (closed, closedArea) = await CityAsync("Q2", Statuses.MunicipalitySetup);
        var (bare, _) = await CityAsync("Q3", withArea: false);

        var places = await Get<IAuthService>().GetSignUpPlacesAsync();
        Assert.Equal(["Q1"], places.Open.Select(c => c.Name));
        Assert.Equal(["Q2", "Q3"], places.NotYet);
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(closed.Id, closedArea.Id))).Succeeded);
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(bare.Id, closedArea.Id))).Succeeded);
        Assert.False(await Fresh().Users.AnyAsync(u => u.Email == Resident));
    }

    [Fact]
    public async Task Sign_up_closes_by_itself_when_something_the_city_needs_is_gone_and_opens_again()
    {
        var (city, area) = await CityAsync("Q1");
        async Task<bool> Open() => (await Get<IAuthService>().GetSignUpPlacesAsync()).Open.Count == 1;
        Assert.True(await Open());

        await ChangeAsync(db => db.Users.Single(u => u.MunicipalityId == city.Id).IsActive = false);
        Assert.False(await Open());
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id))).Succeeded);

        await ChangeAsync(db => db.Users.Single(u => u.MunicipalityId == city.Id).IsActive = true);
        Assert.True(await Open());

        await ChangeAsync(db => db.SlaTargets.Remove(db.SlaTargets.First(t => t.MunicipalityId == city.Id)));
        Assert.False(await Open());
    }

    [Fact]
    public async Task Only_areas_inside_the_border_are_offered()
    {
        var (city, inside) = await CityAsync("Q1");
        var outside = new Area { MunicipalityId = city.Id, Name = "Far away", CenterLat = 30m, CenterLng = 36m };
        await ChangeAsync(db => db.Areas.Add(outside));

        var open = Assert.Single((await Get<IAuthService>().GetSignUpPlacesAsync()).Open);
        Assert.Equal([inside.Id], open.Areas.Select(a => a.Id));
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, outside.Id))).Succeeded);
    }

    [Fact]
    public async Task With_no_open_city_nobody_can_sign_up_and_the_message_says_why()
    {
        var (closed, area) = await CityAsync("Q1", Statuses.MunicipalitySetup);

        Assert.Empty((await Get<IAuthService>().GetSignUpPlacesAsync()).Open);
        var result = await Get<IAuthService>().RegisterResidentAsync(Request(closed.Id, area.Id));

        Assert.False(result.Succeeded);
        Assert.Contains("not open in any city", result.Errors.Single().Description);
    }

    /// <summary>When the server says no, the form opens the first of its four steps that has something to correct.</summary>
    [Theory]
    [InlineData(1, "InvalidEmail")]
    [InlineData(2, "PasswordTooShort", "PasswordRequiresDigit")]
    [InlineData(3, "Area")]
    [InlineData(3, "City", "Certify")]
    [InlineData(4, "Certify")]
    [InlineData(1, "Certify", "PasswordTooShort", "DuplicateEmail")]
    public void A_refusal_opens_the_step_with_that_field(int step, params string[] codes)
    {
        var model = new RoadNa.Web.ViewModels.Account.RegisterViewModel();
        foreach (var code in codes) model.Refuse(code, "Why");
        Assert.Equal(step, model.Step);
        Assert.Equal(codes.Length, model.Errors.Count);
    }

    // ---- The email code ------------------------------------------------------------------------------------------

    [Fact]
    public async Task Without_a_right_code_from_the_same_browser_and_email_no_account_is_made()
    {
        var (city, area) = await CityAsync("Q1");
        async Task RefusedAsync(string? browser)
        {
            var no = await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, browser));
            Assert.Equal("Email", Assert.Single(no.Errors).Code);
            Assert.False(await Fresh().Users.AnyAsync(u => u.Email == Resident));
        }
        await RefusedAsync(null);
        var browser = await AskAsync();
        await RefusedAsync(browser);                                                       // sent, but not written
        Assert.False((await Codes.CheckAsync(Resident, Code, "another browser")).Succeeded);
        Assert.False((await Codes.CheckAsync("other@example.com", Code, browser)).Succeeded);
        Assert.True((await Codes.CheckAsync(Resident, Code, browser)).Succeeded);
        await RefusedAsync("another browser");
        Assert.Null(await Codes.FindConfirmedAsync("other@example.com", browser));         // the email in the form was changed

        Assert.True((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, browser))).Succeeded);
        Assert.True((await Fresh().Users.SingleAsync(u => u.Email == Resident)).EmailConfirmed);
        Assert.Null(await Codes.FindConfirmedAsync(Resident, browser));                    // it works once
    }

    [Fact]
    public async Task A_confirmed_email_counts_for_an_hour()
    {
        var (city, area) = await CityAsync("Q1");
        var browser = await ConfirmAsync();
        Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.True((await Codes.SendAsync(Resident, browser)).Value.Confirmed);           // nothing new is sent for it
        Assert.Single(mail.Sent);
        Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.False((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, browser))).Succeeded);
    }

    [Fact]
    public async Task A_code_works_for_10_minutes_and_a_new_one_ends_the_old_one()
    {
        var first = await AskAsync();
        var old = Code;
        Assert.StartsWith("Wait 60 seconds", (await Codes.SendAsync(Resident, first)).Error);
        Clock.Advance(TimeSpan.FromSeconds(60));
        var second = await AskAsync(browser: first);
        if (old != Code) Assert.False((await Codes.CheckAsync(Resident, old, second)).Succeeded);
        Assert.False((await Codes.CheckAsync(Resident, Code, first)).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        Assert.Contains("too old", (await Codes.CheckAsync(Resident, Code, second)).Error);
    }

    [Fact]
    public async Task After_five_wrong_tries_even_the_right_code_is_refused()
    {
        var browser = await AskAsync();
        Assert.Contains("6 numbers", (await Codes.CheckAsync(Resident, "12", browser)).Error);   // not a code, so not a try
        for (var left = 4; left > 0; left--) Assert.Contains($"have {left} tr", (await Codes.CheckAsync(Resident, Wrong, browser)).Error);
        Assert.StartsWith("Too many", (await Codes.CheckAsync(Resident, Wrong, browser)).Error);
        Assert.StartsWith("Too many", (await Codes.CheckAsync(Resident, Code, browser)).Error);
    }

    [Fact]
    public async Task An_email_that_has_an_account_gets_the_same_answers_and_its_own_message()
    {
        var (city, _) = await CityAsync("Q1");
        await ChangeAsync(db => db.Users.Add(new AppUser { MunicipalityId = city.Id, Role = Statuses.AppUserRole.Resident, FullName = "Lina Omari", UserName = Resident, Email = Resident, NormalizedUserName = Resident.ToUpper(), NormalizedEmail = Resident.ToUpper() }));

        var known = await Codes.SendAsync(Resident, null);
        var unknown = await Codes.SendAsync("nobody@example.com", null);
        Assert.Equal((known.Succeeded, known.Error, known.Value.Confirmed, known.Value.Shown), (unknown.Succeeded, unknown.Error, unknown.Value.Confirmed, unknown.Value.Shown));
        Assert.Equal("You already have an account", mail.Sent[0].Subject);
        Assert.Contains("/account/login", mail.Sent[0].Body);
        Assert.DoesNotMatch(@"\d{6}", mail.Sent[0].Body);
        var wrong = Wrong;
        Assert.Equal((await Codes.CheckAsync("nobody@example.com", wrong, unknown.Value.Browser)).Error, (await Codes.CheckAsync(Resident, wrong, known.Value.Browser)).Error);
        Assert.Equal((await Codes.SendAsync("nobody@example.com", null)).Error, (await Codes.SendAsync(Resident, null)).Error);
    }

    [Fact]
    public async Task A_message_that_could_not_be_sent_does_not_count_and_the_code_from_before_still_works()
    {
        var browser = await AskAsync();
        Clock.Advance(TimeSpan.FromMinutes(1));
        mail.Fails = true;
        Assert.Equal("We could not send the email. Try again in a moment.", (await Codes.SendAsync(Resident, browser)).Error);
        Assert.Equal(1, await RowsAsync());
        mail.Fails = false;
        Assert.True((await Codes.CheckAsync(Resident, Code, browser)).Succeeded);
    }

    [Fact]
    public async Task One_email_gets_five_codes_in_an_hour_and_old_rows_are_removed_after_a_day()
    {
        for (var i = 0; i < SignUpCodeService.MostInAnHour; i++) { await AskAsync(); Clock.Advance(TimeSpan.FromMinutes(1)); }
        Assert.StartsWith("Too many codes", (await Codes.SendAsync(Resident, null)).Error);
        Clock.Advance(TimeSpan.FromHours(1));
        await AskAsync();
        Clock.Advance(TimeSpan.FromHours(23.5));
        await Codes.RemoveOldAsync();
        Assert.Equal(1, await RowsAsync());
    }

    [Fact]
    public async Task Only_a_keyed_hash_is_saved_and_without_the_key_nothing_is_sent()
    {
        await AskAsync();
        var row = await Fresh().SignUpCodes.SingleAsync(c => c.Email == Resident.ToUpper());
        Assert.Equal(64, row.CodeHash.Length);
        Assert.DoesNotContain(Code, row.CodeHash + row.BrowserHash);
        Assert.NotEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Code))), row.CodeHash);

        secret.CodeKey = "";
        Assert.NotNull(Codes.Closed);
        Assert.False((await Codes.SendAsync("other@example.com", null)).Succeeded);
        Assert.Single(mail.Sent);
    }

    [Theory]
    [InlineData("Production", true, false, false)]
    [InlineData("Production", false, true, false)]
    [InlineData("Development", true, false, false)]
    [InlineData("Development", false, false, true)]
    public async Task The_code_is_shown_only_in_development_while_email_is_off(string where, bool email, bool closed, bool shown)
    {
        (host.EnvironmentName, smtp.Enabled) = (where, email);
        Assert.Equal(closed, Codes.Closed is not null);
        var sent = await Codes.SendAsync(Resident, null);
        Assert.Equal(!closed, sent.Succeeded);
        if (!closed) Assert.Equal(shown, sent.Value.Shown is not null);
    }

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" 12 34\t56 ", "123456")]
    [InlineData("\u200f\u0661\u0662\u0663 \u0664\u0665\u0666", "123456")]
    [InlineData("12345", null)]
    [InlineData("1234567", null)]
    [InlineData("12-3456", null)]
    [InlineData(null, null)]
    public void A_code_may_have_spaces_and_Arabic_numbers(string? written, string? code) => Assert.Equal(code, SignUpCodeService.Digits(written));

    // ---- City by location or by hand -----------------------------------------------------------------------------

    [Fact]
    public async Task Only_a_city_the_server_found_counts_as_found_by_location()
    {
        var (city, area) = await CityAsync("Q1");
        var found = await Get<IHomeCityService>().FindAsync(32.01m, 36.01m, 30);
        Assert.Equal([(city.Id, (int?)area.Id)], found.Places.Select(p => (p.CityId, p.AreaId)));
        Assert.True(found.Sure);
        Assert.Empty((await Get<IHomeCityService>().FindAsync(32.01m, 36.01m, 20_000)).Places);   // a computer that knows only the region

        Assert.True((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, await ConfirmAsync(), [city.Id]))).Succeeded);
        Assert.Equal(Statuses.CityFoundBy.Location, (await Fresh().Users.SingleAsync(u => u.Email == Resident)).CityFoundBy);
    }

    [Fact]
    public async Task Another_city_than_the_found_one_is_by_hand_and_can_be_confirmed_there_later()
    {
        var (city, area) = await CityAsync("Q1");
        Assert.True((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, await ConfirmAsync(), [city.Id + 1]))).Succeeded);
        async Task<AppUser> Me() => await Fresh().Users.SingleAsync(u => u.Email == Resident);
        var me = await Me();
        Assert.Equal(Statuses.CityFoundBy.Hand, me.CityFoundBy);

        Assert.False((await Get<IHomeCityService>().ConfirmAsync(me.Id, 29.5m, 35m, 30)).Succeeded);
        Assert.Equal(Statuses.CityFoundBy.Hand, (await Me()).CityFoundBy);
        Assert.True((await Get<IHomeCityService>().ConfirmAsync(me.Id, 32.01m, 36.01m, 30)).Succeeded);
        Assert.Equal(Statuses.CityFoundBy.Location, (await Me()).CityFoundBy);
    }

    // ---- Names ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_name_that_looks_odd_never_stops_the_account_and_only_marks_it()
    {
        var (city, area) = await CityAsync("Q1");
        var admin = new AppUser { Role = Statuses.AppUserRole.Admin, FullName = "Super Admin", UserName = "boss@example.com", Email = "boss@example.com", NormalizedUserName = "BOSS@EXAMPLE.COM", NormalizedEmail = "BOSS@EXAMPLE.COM" };
        await ChangeAsync(db => db.Users.Add(admin));
        Ai.IsName = name => name != "Pothole Street";
        Assert.True((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, await ConfirmAsync(), name: "Pothole Street"))).Succeeded);
        var review = Get<INameReviewService>();
        async Task<NameToLookAt> RowAsync() => (await review.ListAsync()).Single(n => n.Name == "Pothole Street");
        var row = await RowAsync();
        Assert.False(row.Asked);
        Assert.False((await review.AskAsync(row.UserId, row.UserId)).Succeeded);            // only the super admin

        Assert.True((await review.AskAsync(admin.Id, row.UserId)).Succeeded);
        Assert.True((await review.AskAsync(admin.Id, row.UserId)).Succeeded);               // pressed twice: one message
        Assert.True((await RowAsync()).Asked);
        Assert.Equal(1, await Fresh().Notifications.CountAsync(n => n.UserId == row.UserId && n.Kind == NotificationKinds.NameAsked));
        Assert.True((await Fresh().Users.SingleAsync(u => u.Id == row.UserId)).IsActive);

        // The person changes the name: an odd one is asked about first, then saved and marked again. A usual one leaves the list.
        // A saved name also renews the sign-in, and that needs a request.
        Get<Microsoft.AspNetCore.Http.IHttpContextAccessor>().HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = Get<IServiceProvider>() };
        var profile = Get<IProfileService>();
        Ai.IsName = name => name == "Lina Omari";
        Assert.True((await profile.UpdateDetailsAsync(row.UserId, "Hello World", null, area.Id)).Value);
        Assert.Equal("Pothole Street", (await Fresh().Users.SingleAsync(u => u.Id == row.UserId)).FullName);
        Assert.False((await profile.UpdateDetailsAsync(row.UserId, "Hello World", null, area.Id, nameIsRight: true)).Value);
        Assert.False((await review.ListAsync()).Single(n => n.Name == "Hello World").Asked);
        Assert.False((await profile.UpdateDetailsAsync(row.UserId, "Lina Omari", null, area.Id)).Value);
        Assert.DoesNotContain(await review.ListAsync(), n => n.UserId == row.UserId);
        Assert.False((await profile.UpdateDetailsAsync(row.UserId, "Lina 123", null, area.Id)).Succeeded);
    }

    [Fact]
    public async Task Without_an_answer_from_the_model_there_is_no_mark_and_old_names_are_not_looked_at()
    {
        var (city, area) = await CityAsync("Q1");
        Assert.True((await Get<IAuthService>().RegisterResidentAsync(Request(city.Id, area.Id, await ConfirmAsync(), name: "Hello World"))).Succeeded);
        var made = await Fresh().Users.SingleAsync(u => u.Email == Resident);
        Assert.Null(made.NameState);

        await ChangeAsync(db => db.Users.Single(u => u.Id == made.Id).FullName = "Wadea");      // an account from before the rules
        Ai.NamesAsked.Clear();
        Assert.True((await Get<IProfileService>().UpdateDetailsAsync(made.Id, "Wadea", "0791234567", area.Id)).Succeeded);
        Assert.Empty(Ai.NamesAsked);
    }
}
