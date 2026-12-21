using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;

namespace RoadNa.Web.Data.Seed;

/// <summary>
/// One test account per role, so every screen can be tried by signing in. Runs only when SEED_TEST_USERS=true in .env,
/// and the password is SEED_TEST_PASSWORD (it must follow the password rules). Also makes one crew from the staff.
/// </summary>
public sealed class TestUserSeeder(UserManager<AppUser> users, IOptions<SeedOptions> options, ILogger<TestUserSeeder> logger) : ISeeder
{
    private const string Domain = "roadna.test";

    // email name, full name, role, belongs to Irbid?, works in the Roads department?
    private static readonly (string Login, string Name, string Role, bool InCity, bool InRoads)[] People =
    [
        ("resident", "Lina Obeidat", Statuses.AppUserRole.Resident, true, false),
        ("reviewer", "Hala Bani Yaseen", Statuses.AppUserRole.Reviewer, true, true),
        ("member", "Khaled Al-Momani", Statuses.AppUserRole.TeamMember, true, true),
        ("leader", "Omar Haddad", Statuses.AppUserRole.TeamLeader, true, true),
        ("supervisor", "Eng. Rana Al-Khatib", Statuses.AppUserRole.Supervisor, true, true),
        ("manager", "Eng. Sami Al-Zoubi", Statuses.AppUserRole.Manager, true, false),
        ("admin", "Dana Qasem", Statuses.AppUserRole.Admin, false, false),
    ];

    public async Task SeedAsync(ApplicationDbContext db)
    {
        if (!options.Value.TestUsers) return;
        var password = options.Value.TestPassword;
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SEED_TEST_USERS is on but SEED_TEST_PASSWORD is empty. No test accounts were created.");
            return;
        }

        var irbid = await db.Municipalities.FirstAsync(m => m.Code == "IR");
        var roads = await db.Departments.FirstAsync(d => d.MunicipalityId == irbid.Id && d.Name == "Roads Department");
        var home = await db.Areas.FirstOrDefaultAsync(a => a.MunicipalityId == irbid.Id && a.Name == "Al-Nuzha");

        foreach (var (login, name, role, inCity, inRoads) in People)
        {
            var email = $"{login}@{Domain}";
            if (await users.FindByEmailAsync(email) is not null) continue;

            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = name,
                Role = role,
                MunicipalityId = inCity ? irbid.Id : null,
                HomeAreaId = role == Statuses.AppUserRole.Resident ? home?.Id : null,
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Test account {Email} was not created: {Errors}", email, string.Join(" ", result.Errors.Select(e => e.Description)));
                return;
            }

            db.UserSettings.Add(new UserSetting { UserId = user.Id });
            if (role != Statuses.AppUserRole.Resident && role != Statuses.AppUserRole.Admin)
                db.StaffMembers.Add(new StaffMember { UserId = user.Id, DepartmentId = inRoads ? roads.Id : null, JobTitle = Trades.GetValueOrDefault(role) });
            await db.SaveChangesAsync();
        }

        await FixTradesAsync(db);
        await AddCrewAsync(db, roads);
    }

    // Each test person's main job (their trade). A task is what their crew is given; this is what they do for a living.
    private static readonly Dictionary<string, string> Trades = new()
    {
        [Statuses.AppUserRole.Reviewer] = "Report reviewer",
        [Statuses.AppUserRole.TeamMember] = "Asphalt layer",
        [Statuses.AppUserRole.TeamLeader] = "Road repair foreman",
        [Statuses.AppUserRole.Supervisor] = "Roads engineer",
        [Statuses.AppUserRole.Manager] = "City operations manager",
    };

    // Accounts seeded before 2026-12-16 got the role code ("team_member") as their main job: give them the trade instead.
    private static async Task FixTradesAsync(ApplicationDbContext db)
    {
        var codes = Trades.Keys.ToList();
        var roleCoded = await db.StaffMembers.Where(s => s.JobTitle != null && codes.Contains(s.JobTitle)).ToListAsync();
        foreach (var s in roleCoded) s.JobTitle = Trades[s.JobTitle!];
        if (roleCoded.Count > 0) await db.SaveChangesAsync();
    }

    // "Roads Crew 4": the team leader, a team member, and the supervisor who checks their work.
    private async Task AddCrewAsync(ApplicationDbContext db, Department roads)
    {
        if (await db.Teams.AnyAsync(t => t.DepartmentId == roads.Id)) return;

        var leader = await users.FindByEmailAsync($"leader@{Domain}");
        var member = await users.FindByEmailAsync($"member@{Domain}");
        var supervisor = await users.FindByEmailAsync($"supervisor@{Domain}");
        if (leader is null || member is null || supervisor is null) return;

        var team = new Team { DepartmentId = roads.Id, LeaderId = leader.Id, SupervisorId = supervisor.Id, Name = "Roads Crew 4" };
        db.Teams.Add(team);
        await db.SaveChangesAsync();

        db.TeamMembers.Add(new TeamMember { TeamId = team.Id, UserId = leader.Id });
        db.TeamMembers.Add(new TeamMember { TeamId = team.Id, UserId = member.Id });
        await db.SaveChangesAsync();
    }
}
