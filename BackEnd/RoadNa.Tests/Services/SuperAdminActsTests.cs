using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Tests.Services;

/// <summary>The super admin belongs to no city but acts as the manager of the city they work in.</summary>
public class SuperAdminActsTests : ServiceTest
{
    private int? workingCity;

    // The services keep one ICurrentUser for the whole test, so it reads the chosen city each time it is asked.
    private sealed class SuperAdmin(SuperAdminActsTests test) : ICurrentUser
    {
        public bool IsSignedIn => true;
        public int? UserId => null;
        public string? Role => Statuses.AppUserRole.Admin;
        public int? MunicipalityId => test.workingCity;
    }

    protected override void AddMoreServices(IServiceCollection services) => services.AddSingleton<ICurrentUser>(new SuperAdmin(this));

    [Fact]
    public async Task The_super_admin_sets_the_sla_of_the_city_they_work_in()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        workingCity = null;   // no city chosen: there is nothing to act on
        Assert.False((await Get<ISlaTargetService>().SetAsync(admin.Id, Statuses.SlaTargetPriority.Low, 2, 10)).Succeeded);

        workingCity = w.City.Id;
        Assert.True((await Get<ISlaTargetService>().SetAsync(admin.Id, Statuses.SlaTargetPriority.Low, 2, 10)).Succeeded);
        Assert.Equal((short)10, (await Get<ISlaTargetService>().ListAsync()).Single(t => t.Priority == Statuses.SlaTargetPriority.Low).FixHours);
    }

    [Fact]
    public async Task A_resident_or_reviewer_still_cannot_do_manager_work()
    {
        var w = await SetUpWorldAsync();
        workingCity = w.City.Id;
        Assert.False((await Get<ISlaTargetService>().SetAsync(w.Reviewer.Id, Statuses.SlaTargetPriority.Low, 2, 10)).Succeeded);
        Assert.False((await Get<ISlaTargetService>().SetAsync(w.Resident.Id, Statuses.SlaTargetPriority.Low, 2, 10)).Succeeded);
    }

    [Fact]
    public async Task Manager_rules_follow_the_role_and_the_city()
    {
        var w = await SetUpWorldAsync();
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        Assert.True(CityManagers.Manages(admin, w.City.Id));
        Assert.True(CityManagers.Manages(w.Manager, w.City.Id));
        Assert.False(CityManagers.Manages(w.Manager, w.City.Id + 1));
        Assert.False(CityManagers.Manages(w.Reviewer, w.City.Id));
        Assert.False(CityManagers.Manages(null, w.City.Id));

        Assert.Equal(w.City.Id, CityManagers.CityOf(w.Manager, 99));
        Assert.Equal(99, CityManagers.CityOf(admin, 99));
        Assert.Null(CityManagers.CityOf(admin, null));
        Assert.Null(CityManagers.CityOf(w.Resident, w.City.Id));
    }

    [Theory]
    [InlineData("IR", "32.5556,35.85")]
    [InlineData("am", "31.9539,35.9106")]
    [InlineData("XX", "32.5556,35.85")]   // an unknown city opens on Irbid
    [InlineData(null, "32.5556,35.85")]
    public void Each_city_has_its_map_centre(string? code, string expected) => Assert.Equal(expected, CityCenters.For(code));
}
