using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

public class TeamRepositoryTests : RepositoryTest
{
    [Fact]
    public async Task A_team_with_a_job_on_the_road_is_not_free_but_one_that_only_has_a_queued_job_is()
    {
        var city = await AddCityAsync("TA");
        var department = await AddDepartmentAsync(city);
        var reviewer = await AddUserAsync(city, Statuses.AppUserRole.Reviewer);
        var supervisor = await AddUserAsync(city, Statuses.AppUserRole.Supervisor);
        var busyTeam = await AddTeamAsync(department, await AddUserAsync(city, Statuses.AppUserRole.TeamLeader), supervisor, "Busy");
        var queuedTeam = await AddTeamAsync(department, await AddUserAsync(city, Statuses.AppUserRole.TeamLeader), supervisor, "Queued");
        var idleTeam = await AddTeamAsync(department, await AddUserAsync(city, Statuses.AppUserRole.TeamLeader), supervisor, "Idle");
        var category = await AddCategoryAsync();
        await AddWorkOrderAsync(await AddReportAsync(city, reviewer, category, Statuses.ReportStage.InProgress), busyTeam, reviewer, Statuses.WorkOrderStatus.OnWay);
        await AddWorkOrderAsync(await AddReportAsync(city, reviewer, category, Statuses.ReportStage.Assigned), queuedTeam, reviewer, Statuses.WorkOrderStatus.Assigned);

        await using var db = As();
        var free = await new TeamRepository(db).ListFreeForDepartmentAsync(department.Id);

        Assert.Equal(new[] { idleTeam.Id, queuedTeam.Id }.Order(), free.Select(t => t.Id).Order());
        Assert.DoesNotContain(free, t => t.Id == busyTeam.Id);
    }

    [Fact]
    public async Task FindForMember_returns_the_team_of_that_person()
    {
        var city = await AddCityAsync("TA");
        var department = await AddDepartmentAsync(city);
        var leader = await AddUserAsync(city, Statuses.AppUserRole.TeamLeader);
        var supervisor = await AddUserAsync(city, Statuses.AppUserRole.Supervisor);
        var member = await AddUserAsync(city, Statuses.AppUserRole.TeamMember);
        var stranger = await AddUserAsync(city, Statuses.AppUserRole.TeamMember);
        var team = await AddTeamAsync(department, leader, supervisor);
        await using (var seed = As())
        {
            seed.TeamMembers.Add(new RoadNa.Web.Data.Entities.TeamMember { TeamId = team.Id, UserId = member.Id });
            await seed.SaveChangesAsync();
        }

        await using var db = As();
        var repository = new TeamRepository(db);

        Assert.Equal(team.Id, (await repository.FindForMemberAsync(member.Id))?.Id);
        Assert.Null(await repository.FindForMemberAsync(stranger.Id));
    }
}
