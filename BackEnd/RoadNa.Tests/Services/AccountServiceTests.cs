using RoadNa.Web.Services.Work;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Repositories;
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
        public Task<SignUpPlaces> GetSignUpPlacesAsync() => Task.FromResult(new SignUpPlaces([], []));
        public Task<IdentityResult> RegisterResidentAsync(RegisterRequest request) => throw new NotSupportedException();
        public Task<SignInOutcome> SignInAsync(string email, string password, bool remember) => throw new NotSupportedException();
        public Task SignOutAsync() => Task.CompletedTask;
        public List<int> KeptIn { get; } = [];
        public Task KeepSignedInAsync(AppUser user) { KeptIn.Add(user.Id); return Task.CompletedTask; }
        public Task<string?> SendPasswordResetAsync(string email) { Reset.Add(email); return Task.FromResult<string?>("link"); }
        public List<string> FirstLink { get; } = [];
        public Task SendFirstLinkAsync(AppUser person) { FirstLink.Add(person.Email!); return Task.CompletedTask; }
        public List<int> Told { get; } = [];
        public Task TellPasswordChangedAsync(AppUser user) { Told.Add(user.Id); return Task.CompletedTask; }
        public Task<IdentityResult> ResetPasswordAsync(string email, string token, string newPassword) => throw new NotSupportedException();
    }

    private readonly FakeAuth auth = new();

    protected override void AddMoreServices(IServiceCollection services)
    {
        services.AddLogging();
        services.AddIdentityCore<AppUser>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 8; }).AddEntityFrameworkStores<ApplicationDbContext>();
        services.AddSingleton<IAuthService>(auth);
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IStaffAccountService, StaffAccountService>();
        services.AddMemoryCache();
        services.AddSingleton<INameChecks, NameChecks>();
        services.AddScoped<IProfileService, ProfileService>();
    }

    private async Task<AppUser> SuperAdminAsync() => await AddUserAsync(null, Statuses.AppUserRole.Admin);

    private static NewStaff Reviewer(World w, string email = "new.reviewer@roadna.test") => new("Hala Bani Yaseen", email, Statuses.AppUserRole.Reviewer, w.City.Id, w.Department.Id);

    // ---- staff accounts ----

    [Fact]
    public async Task A_supervisor_who_must_check_work_of_a_closed_crew_cannot_be_turned_off()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var (reportId, orderId) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.True((await Get<ICrewAdminService>().CloseAsync(w.Manager.Id, w.Team.Id, 0)).Succeeded);
        Assert.True((await Get<IReportService>().ReopenAsync(reportId, w.Resident.Id, "The hole is back again.")).Succeeded);
        var again = await Fresh().WorkOrders.SingleAsync(o => o.ReportId == reportId && o.ReworkOfId == orderId);

        var refused = await Get<IStaffAccountService>().SetActiveAsync(admin.Id, w.Supervisor.Id, false);
        Assert.False(refused.Succeeded);
        Assert.Contains(again.Code, refused.Error);
        Assert.Contains(w.Team.Name, refused.Error);

        Assert.True((await Get<IWorkCheckService>().ApproveAsync(again.Id, w.Supervisor.Id)).Succeeded);
        var off = await Get<IStaffAccountService>().SetActiveAsync(admin.Id, w.Supervisor.Id, false);
        Assert.True(off.Succeeded, off.Error);
    }

    [Fact]
    public async Task Only_the_super_admin_adds_staff_and_the_person_is_emailed_a_link()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var service = Get<IStaffAccountService>();

        Assert.False((await service.AddAsync(w.Manager.Id, Reviewer(w))).Succeeded);   // a city manager cannot
        var added = await service.AddAsync(admin.Id, Reviewer(w));

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal(["new.reviewer@roadna.test"], auth.FirstLink);
        Assert.Empty(auth.Reset);   // not the email of a forgotten password: that one says "ignore this message"
        var made = await Fresh().Users.SingleAsync(u => u.Id == added.Value);
        Assert.Equal(Statuses.AppUserRole.Reviewer, made.Role);
        Assert.Equal(w.City.Id, made.MunicipalityId);
        Assert.Equal(w.Department.Id, (await Fresh().StaffMembers.SingleAsync(s => s.UserId == added.Value)).DepartmentId);
    }

    [Fact]
    public async Task A_new_staff_account_keeps_the_main_job_it_was_given()
    {
        var w = await SetUpWorldAsync();
        var admin = await SuperAdminAsync();
        var service = Get<IStaffAccountService>();

        Assert.False((await service.AddAsync(admin.Id, Reviewer(w) with { JobTitle = new string('x', 81) })).Succeeded);
        var added = await service.AddAsync(admin.Id, Reviewer(w, "layer@roadna.test") with { Role = Statuses.AppUserRole.TeamMember, DepartmentId = null, JobTitle = "  Asphalt layer " });

        Assert.True(added.Succeeded, added.Error);
        Assert.Equal("Asphalt layer", (await Fresh().StaffMembers.SingleAsync(s => s.UserId == added.Value)).JobTitle);
        Assert.Equal("Asphalt layer", (await service.GetBoardAsync()).Staff.Items.Single(r => r.Id == added.Value).JobTitle);
    }

    [Fact]
    public async Task A_staff_profile_shows_the_crew_the_department_and_the_main_job()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.StaffMembers.Add(new StaffMember { UserId = w.Member.Id, DepartmentId = w.Department.Id, JobTitle = "Asphalt layer" }));
        var profile = Get<IProfileService>();

        var member = await profile.GetStaffAsync(w.Member.Id);
        Assert.NotNull(member);
        Assert.Equal("Team member", member.RoleLabel);
        Assert.Equal("Asphalt layer", member.JobTitle);
        Assert.Equal($"{w.City.Name}, {w.Team.Name}, {w.Department.Name}", member.Line);
        Assert.Equal(0, member.Passkeys);

        Assert.Equal("Team leader", (await profile.GetStaffAsync(w.Leader.Id))!.RoleLabel);
        Assert.Empty(member.Crews);
        Assert.Equal([w.Team.Name], (await profile.GetStaffAsync(w.Supervisor.Id))!.Crews.Select(c => c.Name));   // the crews a supervisor looks after
        Assert.Null(await profile.GetStaffAsync(w.Resident.Id));   // residents have their own profile page
    }

    [Fact]
    public async Task Staff_change_their_name_and_phone_but_not_their_email()
    {
        var w = await SetUpWorldAsync();
        var profile = Get<IProfileService>();

        Assert.False((await profile.UpdateStaffDetailsAsync(w.Member.Id, "Kh", null)).Succeeded);
        Assert.Empty(auth.KeptIn);
        Assert.True((await profile.UpdateStaffDetailsAsync(w.Member.Id, "Khaled Al-Momani", "0791234567")).Succeeded);
        Assert.Equal([w.Member.Id], auth.KeptIn);   // the bar shows the new name at once
        Assert.True((await profile.UpdateStaffDetailsAsync(w.Member.Id, "Khaled Al-Momani", "0791234567")).Succeeded);
        Assert.Single(auth.KeptIn);                 // the same name again: nothing to renew

        var saved = await Fresh().Users.SingleAsync(u => u.Id == w.Member.Id);
        Assert.Equal("Khaled Al-Momani", saved.FullName);
        Assert.Equal("+962791234567", saved.PhoneNumber);   // stored in the international form
        Assert.Equal(w.Member.Email, saved.Email);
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

        // A closed crew keeps its leader and supervisor in the records, but holds nobody back.
        await ChangeAsync(db => db.Teams.Single(t => t.Id == w.Team.Id).ClosedAt = Clock.GetUtcNow().UtcDateTime);
        Assert.True((await service.SetActiveAsync(admin.Id, w.Leader.Id, false)).Succeeded);
        Assert.True((await service.SetActiveAsync(admin.Id, w.Leader.Id, true)).Succeeded);

        var before = (await Fresh().Users.SingleAsync(u => u.Id == w.Reviewer.Id)).SecurityStamp;
        Assert.True((await service.SetActiveAsync(admin.Id, w.Reviewer.Id, false)).Succeeded);
        var off = await Fresh().Users.SingleAsync(u => u.Id == w.Reviewer.Id);
        Assert.False(off.IsActive);
        Assert.False(string.IsNullOrEmpty(off.SecurityStamp));
        Assert.NotEqual(before, off.SecurityStamp);   // the sessions that are open now end too
        Assert.True((await service.SetActiveAsync(admin.Id, w.Reviewer.Id, true)).Succeeded);
        Assert.True((await Fresh().Users.SingleAsync(u => u.Id == w.Reviewer.Id)).IsActive);
    }

    [Fact]
    public async Task The_accounts_board_lists_staff_teams_and_departments_but_no_residents()
    {
        var w = await SetUpWorldAsync();

        var board = await Get<IStaffAccountService>().GetBoardAsync();

        Assert.Contains(board.Staff.Items, s => s.Id == w.Leader.Id && s.Team.StartsWith("Crew"));
        Assert.Contains(board.Staff.Items, s => s.Id == w.Member.Id && s.Team.StartsWith("Crew"));
        Assert.DoesNotContain(board.Staff.Items, s => s.Id == w.Resident.Id);
        var team = Assert.Single(board.Teams.Items, t => t.Id == w.Team.Id);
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
        Assert.Empty(auth.KeptIn);
        Assert.Empty(auth.Told);
        Assert.True((await service.ChangePasswordAsync(w.Resident.Id, "Old-password-1", "New-password-2")).Succeeded);
        Assert.Equal([w.Resident.Id], auth.KeptIn);   // this browser stays signed in
        Assert.Equal([w.Resident.Id], auth.Told);
        Assert.True(await users.CheckPasswordAsync((await users.FindByIdAsync(w.Resident.Id.ToString()))!, "New-password-2"));
    }

    [Fact]
    public async Task The_accounts_say_the_day_each_person_was_last_here()
    {
        var w = await SetUpWorldAsync();
        var now = Clock.GetUtcNow().UtcDateTime;
        await ChangeAsync(db =>
        {
            db.Users.Single(u => u.Id == w.Reviewer.Id).LastLoginAt = new DateTime(2097, 12, 11, 22, 0, 0, DateTimeKind.Utc);   // 1 am on the 12th in Jordan
            db.Users.Single(u => u.Id == w.Leader.Id).LastLoginAt = now.AddDays(-20);
        });
        await Get<IStaffRepository>().MarkSeenAsync(w.Leader.Id, new DateOnly(2098, 3, 9));

        Get<ApplicationDbContext>().ChangeTracker.Clear();
        var rows = (await Get<IStaffAccountService>().GetBoardAsync(w.City.Name)).Staff.Items.ToDictionary(r => r.Id, r => r.LastSeen);
        Assert.Equal(("12 Dec 2097", "Yesterday", "Never signed in"), (rows[w.Reviewer.Id], rows[w.Leader.Id], rows[w.Manager.Id]));
        Assert.False(rows.ContainsKey(w.Resident.Id));
    }
}
