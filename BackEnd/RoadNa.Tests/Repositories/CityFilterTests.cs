using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

/// <summary>A person of one city must never see another city's rows; the super admin and background code see all.</summary>
public class CityFilterTests : RepositoryTest
{
    [Fact]
    public async Task A_person_sees_only_their_own_citys_reports()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var user = await AddUserAsync(a);
        var category = await AddCategoryAsync();
        var inA = await AddReportAsync(a, user, category);
        var inB = await AddReportAsync(b, user, category);

        await using var db = AsCity(a.Id);

        Assert.Equal([inA.Id], await db.Reports.Where(r => r.CategoryId == category.Id).Select(r => r.Id).ToListAsync());
        Assert.Null(await new ReportRepository(db).GetWithDetailsAsync(inB.Id));
    }

    [Fact]
    public async Task The_super_admin_and_code_without_a_user_see_every_city()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var user = await AddUserAsync(a);
        var category = await AddCategoryAsync();
        await AddReportAsync(a, user, category);
        await AddReportAsync(b, user, category);

        await using var noUser = As();
        await using var superAdmin = As(new FakeCurrentUser(null, Statuses.AppUserRole.Admin));

        Assert.Equal(2, await noUser.Reports.CountAsync(r => r.CategoryId == category.Id));
        Assert.Equal(2, await superAdmin.Reports.CountAsync(r => r.CategoryId == category.Id));
    }

    [Fact]
    public async Task Teams_are_filtered_through_their_department()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var leaderA = await AddUserAsync(a, Statuses.AppUserRole.TeamLeader);
        var supervisorA = await AddUserAsync(a, Statuses.AppUserRole.Supervisor);
        var leaderB = await AddUserAsync(b, Statuses.AppUserRole.TeamLeader);
        var supervisorB = await AddUserAsync(b, Statuses.AppUserRole.Supervisor);
        var teamA = await AddTeamAsync(await AddDepartmentAsync(a), leaderA, supervisorA);
        await AddTeamAsync(await AddDepartmentAsync(b), leaderB, supervisorB);

        await using var db = AsCity(a.Id);
        var teams = await db.Teams.Where(t => t.LeaderId == leaderA.Id || t.LeaderId == leaderB.Id).ToListAsync();

        Assert.Equal([teamA.Id], teams.Select(t => t.Id));
    }

    [Fact]
    public async Task Work_orders_are_filtered_through_their_report()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var user = await AddUserAsync(a);
        var manager = await AddUserAsync(a, Statuses.AppUserRole.Reviewer);
        var category = await AddCategoryAsync();
        var leader = await AddUserAsync(b, Statuses.AppUserRole.TeamLeader);
        var supervisor = await AddUserAsync(b, Statuses.AppUserRole.Supervisor);
        var team = await AddTeamAsync(await AddDepartmentAsync(b), leader, supervisor);
        var reportB = await AddReportAsync(b, user, category, Statuses.ReportStage.Assigned);
        var order = await AddWorkOrderAsync(reportB, team, manager, Statuses.WorkOrderStatus.Assigned);

        await using var asA = AsCity(a.Id);
        await using var asB = AsCity(b.Id);

        Assert.Null(await new WorkOrderRepository(asA).FindOpenForReportAsync(reportB.Id));
        Assert.Equal(order.Id, (await new WorkOrderRepository(asB).FindOpenForReportAsync(reportB.Id))?.Id);
    }

    [Fact]
    public async Task A_super_admin_working_in_one_city_sees_that_city_and_their_own_account_only()
    {
        var a = await AddCityAsync("TA");
        var b = await AddCityAsync("TB");
        var inA = await AddUserAsync(a);
        var inB = await AddUserAsync(b);
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        await using var db = As(new FakeCurrentUser(a.Id, Statuses.AppUserRole.Admin, admin.Id));

        Assert.NotNull(await db.Users.FindAsync(admin.Id));   // still themselves, though they belong to no city
        Assert.NotNull(await db.Users.FindAsync(inA.Id));
        Assert.Null(await db.Users.FindAsync(inB.Id));         // the other city is out of reach
    }
}
