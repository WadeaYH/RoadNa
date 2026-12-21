using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The crew screens (Today, Crew): who is in a crew, their main job, and the counts in the crew shell.</summary>
public class CrewServiceTests : ServiceTest
{
    private async Task NameAsync(AppUser user, string name, string? phone = null) =>
        await ChangeAsync(db => { var u = db.Users.Single(x => x.Id == user.Id); u.FullName = name; u.PhoneNumber = phone; });

    private async Task JobAsync(AppUser user, string? job) =>
        await ChangeAsync(db => db.StaffMembers.Add(new StaffMember { UserId = user.Id, JobTitle = job }));

    [Fact]
    public async Task A_crew_member_sees_their_crew_with_the_leader_first_and_each_main_job()
    {
        var w = await SetUpWorldAsync();
        await NameAsync(w.Leader, "Omar Haddad", "0791234567");
        await NameAsync(w.Member, "Khaled Al-Momani");
        await NameAsync(w.Supervisor, "Eng. Rana Al-Khatib", "0797654321");
        await JobAsync(w.Leader, "Road repair foreman");
        await JobAsync(w.Member, Statuses.AppUserRole.TeamMember);   // a role code is not a main job: it is not shown

        var crews = await Get<ICrewService>().GetCrewsAsync(w.Member.Id, Statuses.AppUserRole.TeamMember, w.City.Id);

        var crew = Assert.Single(crews);
        Assert.Equal(w.Team.Id, crew.TeamId);
        Assert.Equal(w.Department.Name, crew.DepartmentName);
        Assert.Equal(["Omar Haddad", "Khaled Al-Momani"], crew.People.Select(p => p.Name));
        Assert.True(crew.People[0].IsLeader);
        Assert.Equal("Road repair foreman", crew.Leader!.JobTitle);
        Assert.Null(crew.People[1].JobTitle);
        Assert.Equal("Eng. Rana Al-Khatib", crew.Supervisor!.Name);
        Assert.Equal("RK", crew.Supervisor.Initials);
        Assert.Equal("0797654321", crew.Supervisor.Phone);
    }

    [Fact]
    public async Task A_supervisor_sees_the_crews_they_check_and_a_reviewer_sees_none()
    {
        var w = await SetUpWorldAsync();
        var service = Get<ICrewService>();

        Assert.Equal([w.Team.Id], (await service.GetCrewsAsync(w.Supervisor.Id, Statuses.AppUserRole.Supervisor, w.City.Id)).Select(c => c.TeamId));
        Assert.Equal([w.Team.Id], (await service.GetCrewsAsync(w.Manager.Id, Statuses.AppUserRole.Manager, w.City.Id)).Select(c => c.TeamId));
        Assert.Empty(await service.GetCrewsAsync(w.Reviewer.Id, Statuses.AppUserRole.Reviewer, w.City.Id));
    }

    [Fact]
    public async Task The_crew_shell_counts_open_jobs_and_sent_back_jobs_and_only_the_crew_can_act()
    {
        var w = await SetUpWorldAsync();
        await AssignedJobAsync(w);
        var (_, second) = await AssignedJobAsync(w, lat: 32.5601m, title: "Broken kerb near the school");
        await SubmitJobAsync(w, second);
        Assert.True((await Get<IWorkCheckService>().SendBackAsync(second, w.Supervisor.Id, "The edge of the patch is still loose.")).Succeeded);
        var service = Get<ICrewService>();

        var shell = await service.GetShellAsync(w.Member.Id, Statuses.AppUserRole.TeamMember);
        Assert.Equal(w.Team.Name, shell.TeamName);
        Assert.Equal(2, shell.Todo);
        Assert.Equal(1, shell.SentBack);
        Assert.True(shell.CanAct);

        var looking = await service.GetShellAsync(w.Supervisor.Id, Statuses.AppUserRole.Supervisor);
        Assert.False(looking.CanAct);
        Assert.Equal(0, looking.Todo);
    }
}

/// <summary>The small text helpers of the crew screens.</summary>
public class CrewTextTests
{
    [Theory]
    [InlineData("Eng. Rana Al-Khatib", "RK")]
    [InlineData("Khaled Al-Momani", "KM")]
    [InlineData("Yousef Bani Hani", "YB")]
    [InlineData("Omar", "O")]
    [InlineData("", "")]
    public void Initials_skip_titles_and_use_the_first_two_names(string name, string initials) => Assert.Equal(initials, CrewText.Initials(name));

    [Theory]
    [InlineData("Asphalt layer", "Asphalt layer")]
    [InlineData("team_member", null)]
    [InlineData("supervisor", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void A_job_title_is_shown_only_when_it_is_a_real_job(string? stored, string? shown) => Assert.Equal(shown, CrewText.JobTitle(stored));

    [Fact]
    public void Statuses_and_priorities_read_as_words()
    {
        Assert.Equal("Waiting for check", CrewText.Status(Statuses.WorkOrderStatus.Checking));
        Assert.Equal("sent-back", CrewText.Chip(Statuses.WorkOrderStatus.SentBack));
        Assert.Equal("Medium", CrewText.Priority(""));
        Assert.Equal("Critical", CrewText.Priority(Statuses.ReportPriority.Critical));
    }

    [Fact]
    public void Directions_use_a_dot_whatever_the_server_culture()
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.Contains("32.5568,35.8469", CrewText.Directions(32.5568m, 35.8469m));
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = before; }
    }

    [Theory]
    [InlineData("University St, near the mosque", "Al-Nuzha", "University St")]
    [InlineData(null, "Al-Nuzha", "Al-Nuzha")]
    [InlineData(null, "", "No place given")]
    public void A_short_place_is_the_street_then_the_area(string? address, string area, string shown) => Assert.Equal(shown, CrewText.ShortPlace(address, area));
}
