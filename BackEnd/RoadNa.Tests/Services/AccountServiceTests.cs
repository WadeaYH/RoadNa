using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;

namespace RoadNa.Tests.Services;

/// <summary>Staff accounts (the super admin) and a resident's own profile. These need ASP.NET Identity, so the test adds it.</summary>
public class AccountServiceTests : ServiceTest
{
    private sealed class FakeAuth : IAuthService
    {
        public List<string> Reset { get; } = [];
        public Task<List<string>> GetSignUpAreaNamesAsync() => Task.FromResult(new List<string>());
        public Task<IdentityResult> RegisterResidentAsync(RegisterRequest request) => throw new NotSupportedException();
        public Task<SignInOutcome> SignInAsync(string email, string password, bool remember) => throw new NotSupportedException();
        public Task SignOutAsync() => Task.CompletedTask;
        public Task<string?> SendPasswordResetAsync(string email) { Reset.Add(email); return Task.FromResult<string?>("link"); }
        public Task<IdentityResult> ResetPasswordAsync(string email, string token, string newPassword) => throw new NotSupportedException();
    }

    private readonly FakeAuth auth = new();

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddIdentityCore<AppUser>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 8; }).AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddSingleton<IAuthService>(auth);
        services.AddScoped<IStaffAccountService, StaffAccountService>();
        services.AddScoped<IProfileService, ProfileService>();
    }

    private async Task<AppUser> SuperAdminAsync() => await AddUserAsync(null, Statuses.AppUserRole.Admin);

    private static NewStaff Reviewer(World w, string email = "new.reviewer@roadna.test") => new("Hala Bani Yaseen", email, Statuses.AppUserRole.Reviewer, w.City.Id, w.Department.Id);

    // ---- staff accounts ----

    [Fact]
    public async Task Only_the_super_admin_adds_staff_and_the_person_is_emailed_a_link()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var service = Get<IStaffAccountService>();

        Assert.False((await service.AddAsync(w.Manager.Id, Reviewer(w))).Succeeded);   // a city manager cannot
        var added = await service.AddAsync(admin.Id, Reviewer(w));

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal(["new.reviewer@roadna.test"], auth.Reset);
        var made = await Fresh().Users.SingleAsync(u => u.Id == added.Value);
        Assert.Equal(Statuses.AppUserRole.Reviewer, made.Role);
        Assert.Equal(w.City.Id, made.MunicipalityId);
        Assert.Equal(w.Department.Id, (await Fresh().StaffMembers.SingleAsync(s => s.UserId == added.Value)).DepartmentId);
    }

    [Fact]
    public async Task A_new_staff_account_is_checked()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var other = await AddCityAsync("TB");
        var otherDepartment = await AddDepartmentAsync(other);
        var service = Get<IStaffAccountService>();

        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { Role = Statuses.AppUserRole.Admin })).Succeeded);       // no new super admins
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { Role = Statuses.AppUserRole.Resident })).Succeeded);
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { Email = "not-an-email" })).Succeeded);
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { FullName = "Hi" })).Succeeded);
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { MunicipalityId = int.MaxValue })).Succeeded);
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { DepartmentId = otherDepartment.Id })).Succeeded);       // department of another city
        Assert.True((await service.AddAsync(admin.Id, Reviewer(w))).Succeeded);
        Assert.False((await service.AddAsync(admin.Id, Reviewer(w))).Succeeded);                                                  // same email twice
    }

    [Fact]
    public async Task Turning_an_account_off_needs_the_super_admin_and_a_team_is_handed_over_first()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var service = Get<IStaffAccountService>();

        Assert.False((await service.SetActiveAsync(w.Manager.Id, w.Reviewer.Id, false)).Succeeded);
        Assert.False((await service.SetActiveAsync(admin.Id, admin.Id, false)).Succeeded);                  // not yourself
        Assert.False((await service.SetActiveAsync(admin.Id, w.Resident.Id, false)).Succeeded);             // residents are not staff
        Assert.False((await service.SetActiveAsync(admin.Id, w.Leader.Id, false)).Succeeded);               // leads a team
        Assert.False((await service.SetActiveAsync(admin.Id, w.Supervisor.Id, false)).Succeeded);           // supervises a team

        Assert.True((await service.SetActiveAsync(admin.Id, w.Reviewer.Id, false)).Succeeded);
        Assert.False((await Fresh().Users.SingleAsync(u => u.Id == w.Reviewer.Id)).IsActive);
        Assert.True((await service.SetActiveAsync(admin.Id, w.Reviewer.Id, true)).Succeeded);
        Assert.True((await Fresh().Users.SingleAsync(u => u.Id == w.Reviewer.Id)).IsActive);
    }

    [Fact]
    public async Task The_accounts_board_lists_staff_teams_and_departments_but_no_residents()
    {
        var w = await SetUpWorldAsync();

        var board = await Get<IStaffAccountService>().GetBoardAsync();

        Assert.Contains(board.Staff, s => s.Id == w.Leader.Id && s.Team.StartsWith("Crew"));
        Assert.Contains(board.Staff, s => s.Id == w.Member.Id && s.Team.StartsWith("Crew"));
        Assert.DoesNotContain(board.Staff, s => s.Id == w.Resident.Id);
        var team = Assert.Single(board.Teams, t => t.Id == w.Team.Id);
        Assert.Equal(1, team.Members);
        Assert.Contains(board.Departments, d => d.Id == w.Department.Id && d.Teams == 1);
        Assert.Contains(board.Cities, c => c.Id == w.City.Id);
    }

    // ---- profile ----

    [Fact]
    public async Task A_resident_changes_their_details_and_home_area()
    {
        var w = await SetUpWorldAsync();
        var area = new Area { MunicipalityId = w.City.Id, Name = "Downtown", CenterLat = 32.55m, CenterLng = 35.85m };
        await ChangeAsync(db => db.Areas.Add(area));
        var service = Get<IProfileService>();

        Assert.False((await service.UpdateDetailsAsync(w.Resident.Id, "Li", null, null)).Succeeded);
        Assert.False((await service.UpdateDetailsAsync(w.Resident.Id, "Lina Obeidat", "123", null)).Succeeded);
        Assert.False((await service.UpdateDetailsAsync(w.Resident.Id, "Lina Obeidat", null, int.MaxValue)).Succeeded);
        Assert.True((await service.UpdateDetailsAsync(w.Resident.Id, "Lina Obeidat", "079 123 4567", area.Id)).Succeeded);

        var view = (await service.GetAsync(w.Resident.Id))!;
        Assert.Equal("Lina Obeidat", view.FullName);
        Assert.Equal("+962791234567", view.Phone);
        Assert.Equal("Downtown", view.HomeArea);
        Assert.Equal("LO", view.Initials);
        Assert.Contains(view.Areas, a => a.Name == "Downtown");
    }

    [Fact]
    public async Task The_privacy_switches_are_saved_and_the_counts_follow_the_reports()
    {
        var w = await SetUpWorldAsync();
        await AddReportAsync(w.City, w.Resident, w.Category);
        await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed);
        var service = Get<IProfileService>();

        Assert.True((await service.GetAsync(w.Resident.Id))!.ShowFirstName);   // defaults: on
        Assert.True((await service.SetPrivacyAsync(w.Resident.Id, showFirstName: false, allowContact: false)).Succeeded);

        var view = (await service.GetAsync(w.Resident.Id))!;
        Assert.False(view.ShowFirstName);
        Assert.False(view.AllowContact);
        Assert.Equal(2, view.Reports);
        Assert.Equal(1, view.Fixed);
        Assert.Null(await service.GetAsync(int.MaxValue));
    }

    [Fact]
    public async Task Changing_a_password_needs_the_current_one_and_a_valid_new_one()
    {
        var w = await SetUpWorldAsync();
        var users = Get<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(w.Resident.Id.ToString());
        Assert.True((await users.AddPasswordAsync(user!, "Old-password-1")).Succeeded);
        var service = Get<IProfileService>();

        Assert.False((await service.ChangePasswordAsync(w.Resident.Id, "wrong", "New-password-2")).Succeeded);
        Assert.False((await service.ChangePasswordAsync(w.Resident.Id, "Old-password-1", "short")).Succeeded);
        Assert.True((await service.ChangePasswordAsync(w.Resident.Id, "Old-password-1", "New-password-2")).Succeeded);
        Assert.True(await users.CheckPasswordAsync((await users.FindByIdAsync(w.Resident.Id.ToString()))!, "New-password-2"));
    }
}
