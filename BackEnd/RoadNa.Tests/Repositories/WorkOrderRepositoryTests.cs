using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

public class WorkOrderRepositoryTests : RepositoryTest
{
    // one city, a reviewer, a crew and a report
    private async Task<(Municipality City, AppUser Reviewer, Team Team, Report Report)> SetUpAsync()
    {
        var city = await AddCityAsync("TA");
        var reviewer = await AddUserAsync(city, Statuses.AppUserRole.Reviewer);
        var leader = await AddUserAsync(city, Statuses.AppUserRole.TeamLeader);
        var supervisor = await AddUserAsync(city, Statuses.AppUserRole.Supervisor);
        var team = await AddTeamAsync(await AddDepartmentAsync(city), leader, supervisor);
        var report = await AddReportAsync(city, reviewer, await AddCategoryAsync(), Statuses.ReportStage.Assigned);
        return (city, reviewer, team, report);
    }

    [Fact]
    public async Task NextCode_starts_at_0001_then_continues()
    {
        var (_, reviewer, team, report) = await SetUpAsync();
        await using (var db = As())
            Assert.Equal("WO-2098-0001", await new WorkOrderRepository(db).NextCodeAsync(2098));

        await AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.Assigned, code: "WO-2098-0004");

        await using var again = As();
        Assert.Equal("WO-2098-0005", await new WorkOrderRepository(again).NextCodeAsync(2098));
    }

    [Fact]
    public async Task FindOpenForReport_ignores_finished_orders()
    {
        var (_, reviewer, team, report) = await SetUpAsync();
        await AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.Approved);
        await AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.Returned);

        await using var db = As();
        Assert.Null(await new WorkOrderRepository(db).FindOpenForReportAsync(report.Id));

        var open = await AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.InProgress);
        await using var again = As();
        Assert.Equal(open.Id, (await new WorkOrderRepository(again).FindOpenForReportAsync(report.Id))?.Id);
    }

    [Fact]
    public async Task The_database_allows_only_one_open_order_per_report()
    {
        var (_, reviewer, team, report) = await SetUpAsync();
        await AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.Assigned);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            AddWorkOrderAsync(report, team, reviewer, Statuses.WorkOrderStatus.OnWay));
    }

    [Fact]
    public async Task ListOpenForTeam_is_in_route_order_and_skips_finished_orders()
    {
        var (city, reviewer, team, first) = await SetUpAsync();
        var category = await AddCategoryAsync();
        var second = await AddReportAsync(city, reviewer, category, Statuses.ReportStage.Assigned);
        var third = await AddReportAsync(city, reviewer, category, Statuses.ReportStage.Closed);

        await using (var seed = As())
        {
            seed.WorkOrders.AddRange(
                new WorkOrder { Code = "WO-1999-9002", ReportId = second.Id, TeamId = team.Id, AssignedById = reviewer.Id, Status = Statuses.WorkOrderStatus.Assigned, QueuePosition = 2, DueAt = DateTime.UtcNow.AddDays(1) },
                new WorkOrder { Code = "WO-1999-9001", ReportId = first.Id, TeamId = team.Id, AssignedById = reviewer.Id, Status = Statuses.WorkOrderStatus.OnWay, QueuePosition = 1, DueAt = DateTime.UtcNow.AddDays(1) },
                new WorkOrder { Code = "WO-1999-9003", ReportId = third.Id, TeamId = team.Id, AssignedById = reviewer.Id, Status = Statuses.WorkOrderStatus.Approved, QueuePosition = 3, DueAt = DateTime.UtcNow.AddDays(1) });
            await seed.SaveChangesAsync();
        }

        await using var db = As();
        var list = await new WorkOrderRepository(db).ListOpenForTeamAsync(team.Id);

        Assert.Equal(["WO-1999-9001", "WO-1999-9002"], list.Select(w => w.Code));
    }
}
