using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Email;

namespace RoadNa.Tests.Services;

/// <summary>Sign up: the person chooses an open city, then an area of that city.</summary>
public class SignUpTests : ServiceTest
{
    private sealed class NoEmail : IEmailService
    {
        public Task SendAsync(string to, string subject, string body) => Task.CompletedTask;
    }

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true).AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager();
        services.AddOptions<AppOptions>();
        services.AddSingleton<IEmailService, NoEmail>();
        services.AddScoped<IAuthService, AuthService>();
    }

    private async Task<(Municipality City, Area Area)> CityAsync(string code, string status = Statuses.MunicipalityLive, bool withArea = true)
    {
        var city = new Municipality { Code = code, Name = $"Greater {code} Municipality", Status = status };
        var area = new Area { Municipality = city, Name = $"{code} centre", CenterLat = 32m, CenterLng = 35m };
        await ChangeAsync(db => { db.Municipalities.Add(city); if (withArea) db.Areas.Add(area); });
        return (city, area);
    }

    private static RegisterRequest Request(int? city, int? area, string email = "new.resident@roadna.test") =>
        new("Lina Omari", email, "Test-pass-1!", "0791234567", city, area);

    [Fact]
    public async Task A_person_joins_the_open_city_and_area_they_chose()
    {
        await CityAsync("Q1");
        var (second, area) = await CityAsync("Q2");

        var places = await Get<IAuthService>().GetSignUpPlacesAsync();
        Assert.Equal(["Q1", "Q2"], places.Open.Select(c => c.Name));
        var result = await Get<IAuthService>().RegisterResidentAsync(Request(second.Id, area.Id));

        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));
        var made = await Fresh().Users.SingleAsync(u => u.Email == "new.resident@roadna.test");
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
        Assert.False(await Fresh().Users.AnyAsync(u => u.Email == "new.resident@roadna.test"));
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
        Assert.False(await Fresh().Users.AnyAsync(u => u.Email == "new.resident@roadna.test"));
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
}
