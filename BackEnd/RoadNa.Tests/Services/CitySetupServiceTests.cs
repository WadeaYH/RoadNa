using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Data.Seed;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Opening a new city, step by step, and what may be undone.</summary>
public class CitySetupServiceTests : ServiceTest
{
    // Adding an account and its email are tested in AccountServiceTests; here only what the setup asks for matters.
    private sealed class FakeAccounts : IStaffAccountService
    {
        public List<NewStaff> Added { get; } = [];
        public Task<AccountsBoard> GetBoardAsync(string? words, string? who, int page, int crewPage) => throw new NotSupportedException();
        public Task<Result<int>> AddAsync(int adminId, NewStaff request) { Added.Add(request); return Task.FromResult(Result<int>.Ok(1)); }
        public Task<Result> SetActiveAsync(int adminId, int userId, bool active) => throw new NotSupportedException();
    }

    private sealed class FakeAuth(List<string> sent, List<string> first) : IAuthService
    {
        public Task<SignUpPlaces> GetSignUpPlacesAsync() => throw new NotSupportedException();
        public Task<Microsoft.AspNetCore.Identity.IdentityResult> RegisterResidentAsync(RegisterRequest request) => throw new NotSupportedException();
        public Task<SignInOutcome> SignInAsync(string email, string password, bool remember) => throw new NotSupportedException();
        public Task SignOutAsync() => throw new NotSupportedException();
        public Task KeepSignedInAsync(AppUser user) => throw new NotSupportedException();
        public Task<string?> SendPasswordResetAsync(string email) { sent.Add(email); return Task.FromResult<string?>("link"); }
        public Task SendFirstLinkAsync(AppUser person) { first.Add(person.Email!); return Task.CompletedTask; }
        public Task TellPasswordChangedAsync(AppUser user) => throw new NotSupportedException();
        public Task<Microsoft.AspNetCore.Identity.IdentityResult> ResetPasswordAsync(string email, string token, string newPassword) => throw new NotSupportedException();
    }

    private readonly FakeAccounts accounts = new();
    private readonly List<string> sent = [], first = [];

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddSingleton<IStaffAccountService>(accounts);
        services.AddSingleton<IAuthService>(new FakeAuth(sent, first));
    }

    private ICitySetupService Setup => Get<ICitySetupService>();
    private const string SquareJson = """{"type":"Polygon","coordinates":[[[35.9,31.9],[36.1,31.9],[36.1,32.1],[35.9,32.1],[35.9,31.9]]]}""";
    private static readonly List<DeadlineRow> Hours = [new("critical", 2, 5, true), new("high", 4, 72, true), new("medium", 24, 168, true), new("low", 48, 336, true)];

    private Task<AppUser> AdminAsync() => AddUserAsync(null, Statuses.AppUserRole.Admin);

    /// <summary>A city with everything done except opening it. One kind of problem exists.</summary>
    private async Task<(AppUser Admin, int CityId, Category Kind, AppUser Manager)> ReadyAsync(string code = "QA")
    {
        var admin = await AdminAsync();
        var kind = await AddCategoryAsync();
        var id = (await Setup.CreateAsync(admin.Id, code, $"Greater {code} Municipality", "بلدية")).Value;
        Assert.True((await Setup.SetBorderAsync(admin.Id, id, new NewBorder(null, SquareJson, null))).Succeeded);
        Assert.True((await Setup.AddAreaAsync(admin.Id, id, "Centre", 32m, 36m)).Succeeded);
        await ChangeAsync(db =>
        {
            var department = new Department { MunicipalityId = id, Name = "Works" };
            db.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = id, CategoryId = kind.Id, Department = department });
        });
        var manager = await AddUserAsync(await Fresh().Municipalities.SingleAsync(m => m.Id == id), Statuses.AppUserRole.Manager);
        await ChangeAsync(db => db.Users.Single(u => u.Id == manager.Id).LastLoginAt = DateTime.UtcNow);
        return (admin, id, kind, manager);
    }

    [Fact]
    public async Task A_new_city_is_getting_ready_and_its_code_and_name_are_checked()
    {
        var admin = await AdminAsync();
        var made = await Setup.CreateAsync(admin.Id, " qa ", "Greater Qasr Municipality", "بلدية القصر");
        Assert.True(made.Succeeded, made.Error);
        var city = await Fresh().Municipalities.SingleAsync(m => m.Id == made.Value);
        Assert.Equal(("QA", Statuses.MunicipalitySetup, (DateTime?)null), (city.Code, city.Status, city.OpenedAt));

        Assert.Contains("already has the code", (await Setup.CreateAsync(admin.Id, "QA", "Another", "اسم")).Error);
        Assert.Contains("already on RoadNa", (await Setup.CreateAsync(admin.Id, "QB", "Qasr", "اسم")).Error);
        Assert.Contains("2 to 4 English letters", (await Setup.CreateAsync(admin.Id, "QASRR", "Another", "اسم")).Error);
        Assert.Contains("2 to 4 English letters", (await Setup.CreateAsync(admin.Id, "Q1", "Another", "اسم")).Error);
        Assert.Contains("in Arabic", (await Setup.CreateAsync(admin.Id, "QB", "Another", " ")).Error);
    }

    [Fact]
    public async Task Only_the_super_admin_can_do_any_of_it()
    {
        var (_, city, kind, manager) = await ReadyAsync();
        var me = manager.Id;
        Result[] all =
        [
            await Setup.CreateAsync(me, "QB", "Another", "اسم"), await Setup.SetNamesAsync(me, city, "Another", "اسم"),
            await Setup.SetBorderAsync(me, city, new NewBorder("IR", null, null)), await Setup.AddAreaAsync(me, city, "Other", 32m, 36m),
            await Setup.RemoveAreaAsync(me, city, (await Fresh().Areas.FirstAsync(a => a.MunicipalityId == city)).Id),
            await Setup.SetDepartmentsAsync(me, city, new Dictionary<int, string?> { [kind.Id] = "X" }, Hours),
            await Setup.ResendAsync(me, city, me), await Setup.OpenAsync(me, city), await Setup.CloseAsync(me, city),
        ];
        Assert.All(all, r => Assert.Contains("Only the super admin", r.Error));
        Assert.Equal(Statuses.MunicipalitySetup, (await Fresh().Municipalities.SingleAsync(m => m.Id == city)).Status);
    }

    [Fact]
    public async Task A_border_keeps_where_it_came_from()
    {
        var admin = await AdminAsync();
        var city = await AddCityAsync("QA");
        async Task<string?> Source() => (await Fresh().Municipalities.SingleAsync(m => m.Id == city.Id)).BorderSource;

        Assert.True((await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder("ZA", null, null))).Succeeded);
        Assert.Contains("OpenStreetMap", await Source());
        Assert.True((await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder(null, SquareJson, null))).Succeeded);
        Assert.Contains("Drawn", await Source());
        Assert.Contains("where this file comes from", (await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder(null, SquareJson, " "))).Error);
        Assert.True((await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder(null, SquareJson, "City engineering office"))).Succeeded);
        Assert.Equal("City engineering office", await Source());

        Assert.False((await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder("XX", null, null))).Succeeded);
        Assert.False((await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder(null, "nonsense", null))).Succeeded);
        Assert.Equal("City engineering office", await Source());   // a refused border changes nothing
    }

    [Fact]
    public async Task An_area_needs_a_border_a_place_inside_it_and_a_new_name()
    {
        var admin = await AdminAsync();
        var city = await AddCityAsync("QA");
        Assert.Contains("border first", (await Setup.AddAreaAsync(admin.Id, city.Id, "Centre", 32m, 36m)).Error);
        await Setup.SetBorderAsync(admin.Id, city.Id, new NewBorder(null, SquareJson, null));
        Assert.Contains("outside the border", (await Setup.AddAreaAsync(admin.Id, city.Id, "Centre", 32.5m, 36m)).Error);
        Assert.True((await Setup.AddAreaAsync(admin.Id, city.Id, "Centre", 32m, 36m)).Succeeded);
        Assert.Contains("already an area", (await Setup.AddAreaAsync(admin.Id, city.Id, "Centre", 32.01m, 36m)).Error);
    }

    [Fact]
    public async Task An_area_that_is_used_or_belongs_to_another_city_stays()
    {
        var (admin, city, _, _) = await ReadyAsync();
        var area = await Fresh().Areas.SingleAsync(a => a.MunicipalityId == city);
        var other = await AddCityAsync("QB");
        Assert.False((await Setup.RemoveAreaAsync(admin.Id, other.Id, area.Id)).Succeeded);

        var resident = await AddUserAsync(await Fresh().Municipalities.SingleAsync(m => m.Id == city));
        await ChangeAsync(db => db.Users.Single(u => u.Id == resident.Id).HomeAreaId = area.Id);
        Assert.Contains("Residents live in", (await Setup.RemoveAreaAsync(admin.Id, city, area.Id)).Error);

        await ChangeAsync(db => db.Users.Single(u => u.Id == resident.Id).HomeAreaId = null);
        Assert.True((await Setup.RemoveAreaAsync(admin.Id, city, area.Id)).Succeeded);
    }

    [Fact]
    public async Task A_renamed_department_keeps_its_crew_and_is_not_added_again_at_the_next_start()
    {
        var (admin, city, kind, _) = await ReadyAsync();
        var works = await Fresh().Departments.SingleAsync(d => d.MunicipalityId == city);
        var town = await Fresh().Municipalities.SingleAsync(m => m.Id == city);
        await AddTeamAsync(works, await AddUserAsync(town, Statuses.AppUserRole.TeamLeader), await AddUserAsync(town, Statuses.AppUserRole.Supervisor));

        Assert.True((await Setup.SetDepartmentsAsync(admin.Id, city, new Dictionary<int, string?> { [kind.Id] = "City Works" }, Hours)).Succeeded);
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == city).Status = Statuses.MunicipalityLive);
        await new CityDefaultsSeeder().SeedAsync(Get<RoadNa.Web.Data.ApplicationDbContext>());

        var now = await Fresh().Departments.SingleAsync(d => d.MunicipalityId == city);
        Assert.Equal((works.Id, "City Works"), (now.Id, now.Name));
        Assert.Equal(5, (await Fresh().SlaTargets.SingleAsync(t => t.MunicipalityId == city && t.Priority == "critical")).FixHours);
        Assert.Equal(4, await Fresh().SlaTargets.CountAsync(t => t.MunicipalityId == city));
    }

    [Fact]
    public async Task A_department_that_fixes_nothing_any_more_goes_unless_a_crew_belongs_to_it()
    {
        var (admin, city, kind, _) = await ReadyAsync();
        var second = await AddCategoryAsync();
        Dictionary<int, string?> Who(string first, string other) => new() { [kind.Id] = first, [second.Id] = other };
        async Task<string[]> Names() => await Fresh().Departments.Where(d => d.MunicipalityId == city).OrderBy(d => d.Name).Select(d => d.Name).ToArrayAsync();

        Assert.True((await Setup.SetDepartmentsAsync(admin.Id, city, Who("Works", "Water"), Hours)).Succeeded);
        Assert.Equal(["Water", "Works"], await Names());
        Assert.True((await Setup.SetDepartmentsAsync(admin.Id, city, Who("Works", "works"), Hours)).Succeeded);
        Assert.Single(await Names());

        Assert.True((await Setup.SetDepartmentsAsync(admin.Id, city, Who("Works", "Water"), Hours)).Succeeded);
        var town = await Fresh().Municipalities.SingleAsync(m => m.Id == city);
        await AddTeamAsync(await Fresh().Departments.SingleAsync(d => d.MunicipalityId == city && d.Name == "Water"),
            await AddUserAsync(town, Statuses.AppUserRole.TeamLeader), await AddUserAsync(town, Statuses.AppUserRole.Supervisor));
        Assert.True((await Setup.SetDepartmentsAsync(admin.Id, city, Who("Works", "Works"), Hours)).Succeeded);
        Assert.Equal(["Water", "Works"], await Names());
    }

    [Fact]
    public async Task Every_kind_needs_a_department_and_the_hours_must_make_sense()
    {
        var (admin, city, kind, _) = await ReadyAsync();
        var who = new Dictionary<int, string?> { [kind.Id] = "Works" };
        Assert.Contains("Write the department", (await Setup.SetDepartmentsAsync(admin.Id, city, new Dictionary<int, string?>(), Hours)).Error);
        Assert.Contains("Every priority", (await Setup.SetDepartmentsAsync(admin.Id, city, who, Hours.Take(3).ToList())).Error);
        Assert.False((await Setup.SetDepartmentsAsync(admin.Id, city, who, [new("critical", 6, 5, true), .. Hours.Skip(1)])).Succeeded);
        Assert.False((await Setup.SetDepartmentsAsync(admin.Id, city, who, [new("critical", 0, 5, true), .. Hours.Skip(1)])).Succeeded);
        Assert.False(await Fresh().SlaTargets.AnyAsync(t => t.MunicipalityId == city));
    }

    [Fact]
    public async Task Only_city_staff_can_be_added_here_and_the_link_goes_only_to_this_city()
    {
        var (admin, city, _, manager) = await ReadyAsync();
        Assert.False((await Setup.AddPersonAsync(admin.Id, city, "Lina Omari", "l@roadna.test", Statuses.AppUserRole.Admin)).Succeeded);
        Assert.True((await Setup.AddPersonAsync(admin.Id, city, "Lina Omari", "l@roadna.test", Statuses.AppUserRole.Reviewer)).Succeeded);
        Assert.Equal((city, Statuses.AppUserRole.Reviewer), (accounts.Added.Single().MunicipalityId, accounts.Added.Single().Role));

        var other = await AddCityAsync("QB");
        Assert.False((await Setup.ResendAsync(admin.Id, other.Id, manager.Id)).Succeeded);
        Assert.False((await Setup.ResendAsync(admin.Id, city, admin.Id)).Succeeded);
        Assert.Empty(sent.Concat(first));
        Assert.True((await Setup.ResendAsync(admin.Id, city, manager.Id)).Succeeded);   // has signed in before: a normal reset
        Assert.Equal([manager.Email!], sent);
        Assert.Empty(first);

        await ChangeAsync(db => db.Users.Single(u => u.Id == manager.Id).LastLoginAt = null);
        Assert.True((await Setup.ResendAsync(admin.Id, city, manager.Id)).Succeeded);   // still new: the first link again
        Assert.Equal([manager.Email!], first);
        Assert.Single(sent);
    }

    [Theory]
    [InlineData("border", "no border")]
    [InlineData("area", "no areas")]
    [InlineData("outside", "inside the border")]
    [InlineData("route", "No department for")]
    [InlineData("manager", "no manager")]
    [InlineData("signin", "has not signed in")]
    public async Task A_city_with_something_missing_does_not_open_and_says_what(string gone, string reason)
    {
        var (admin, city, _, manager) = await ReadyAsync();
        await ChangeAsync(db =>
        {
            switch (gone)
            {
                case "border": db.Municipalities.Single(m => m.Id == city).Boundary = null; break;
                case "area": db.Areas.RemoveRange(db.Areas.Where(a => a.MunicipalityId == city)); break;
                case "outside": db.Areas.Single(a => a.MunicipalityId == city).CenterLat = 30m; break;
                case "route": db.DepartmentCategories.RemoveRange(db.DepartmentCategories.Where(r => r.MunicipalityId == city)); break;
                case "manager": db.Users.Single(u => u.Id == manager.Id).IsActive = false; break;
                case "signin": db.Users.Single(u => u.Id == manager.Id).LastLoginAt = null; break;
            }
        });
        var opened = await Setup.OpenAsync(admin.Id, city);
        Assert.False(opened.Succeeded);
        Assert.Contains(reason, opened.Error);
        Assert.Equal(Statuses.MunicipalitySetup, (await Fresh().Municipalities.SingleAsync(m => m.Id == city)).Status);
    }

    [Fact]
    public async Task A_critical_report_in_a_city_opened_a_minute_ago_gets_the_right_deadline()
    {
        var (admin, cityId, kind, _) = await ReadyAsync();
        Assert.True((await Setup.OpenAsync(admin.Id, cityId)).Succeeded);
        var city = await Fresh().Municipalities.SingleAsync(m => m.Id == cityId);
        Assert.Equal((Statuses.MunicipalityLive, (int?)admin.Id, (DateTime?)Clock.GetUtcNow().UtcDateTime), (city.Status, city.OpenedById, city.OpenedAt));
        Assert.Contains("already open", (await Setup.OpenAsync(admin.Id, cityId)).Error);

        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(Clock.GetUtcNow().UtcDateTime.AddHours(4), await Get<ISlaService>().FixDueAsync(cityId, Statuses.ReportPriority.Critical));

        var resident = await AddUserAsync(city);
        var report = await Get<IReportService>().CreateAsync(resident.Id, Spot("Deep pothole in the centre", "The hole is growing.", 32m, 36m, kind.Id));
        Assert.True(report.Succeeded, report.Error);
        Assert.Equal((cityId, "Centre"), (report.Value.MunicipalityId, (await Fresh().Areas.SingleAsync(a => a.Id == report.Value.AreaId)).Name));
        Assert.Contains("already has reports", (await Setup.CloseAsync(admin.Id, cityId)).Error);
    }

    [Fact]
    public async Task A_city_without_reports_goes_back_and_keeps_its_setup()
    {
        var (admin, cityId, kind, _) = await ReadyAsync();
        await Setup.OpenAsync(admin.Id, cityId);
        Assert.True((await Setup.CloseAsync(admin.Id, cityId)).Succeeded);
        var city = await Fresh().Municipalities.SingleAsync(m => m.Id == cityId);
        Assert.Equal((Statuses.MunicipalitySetup, (DateTime?)null, (int?)null), (city.Status, city.OpenedAt, city.OpenedById));
        Assert.True((await Get<ICityCheckService>().GetAsync(cityId))!.CanOpen);

        var resident = await AddUserAsync(city);
        var report = await Get<IReportService>().CreateAsync(resident.Id, Spot("Deep pothole in the centre", "The hole is growing.", 32m, 36m, kind.Id));
        Assert.Equal("RoadNa is not open in Greater QA yet.", report.Error);
    }

    [Fact]
    public async Task The_cities_page_says_why_sign_up_is_closed()
    {
        var (admin, cityId, _, manager) = await ReadyAsync();
        await Setup.OpenAsync(admin.Id, cityId);
        async Task<MunicipalityCard> Card() => (await Get<IPlatformService>().ListMunicipalitiesAsync()).Single(c => c.Id == cityId);
        Assert.True((await Card()).SignUpOpen);
        await ChangeAsync(db => db.Users.Single(u => u.Id == manager.Id).IsActive = false);
        var card = await Card();
        Assert.False(card.SignUpOpen);
        Assert.Contains("It has no manager.", card.Missing!);
    }

    [Fact]
    public async Task A_map_opens_on_the_middle_of_the_citys_areas_also_for_a_thirteenth_city()
    {
        var (admin, cityId, _, _) = await ReadyAsync("QZ");
        await Setup.AddAreaAsync(admin.Id, cityId, "North", 32.05m, 36.05m);
        Assert.Equal("32.025,36.025", await Get<ICityMapService>().CenterAsync(cityId));
        var drawn = Assert.Single(await Get<ICityMapService>().ListAsync(cityId));
        Assert.Equal(("QZ", true), (drawn.Code, drawn.Depot is null && drawn.Boundary is not null));
    }
}
