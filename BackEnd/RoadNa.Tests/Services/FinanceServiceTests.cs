using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

public class FinanceServiceTests : ServiceTest
{
    [Fact]
    public async Task A_cost_is_recorded_by_the_supervisor_or_manager_only_and_lowers_the_money_left()
    {
        var w = await SetUpWorldAsync();
        var finance = Get<IFinanceService>();
        var (_, orderId) = await AssignedJobAsync(w);
        await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, 10_000m);

        Assert.False((await finance.RecordCostAsync(orderId, w.Leader.Id, Statuses.WorkCostKind.Materials, 100m, null)).Succeeded);
        Assert.False((await finance.RecordCostAsync(orderId, w.Supervisor.Id, "gold", 100m, null)).Succeeded);
        Assert.False((await finance.RecordCostAsync(orderId, w.Supervisor.Id, Statuses.WorkCostKind.Materials, 0m, null)).Succeeded);
        Assert.True((await finance.RecordCostAsync(orderId, w.Supervisor.Id, Statuses.WorkCostKind.Materials, 250.50m, "Asphalt, 2 bags")).Succeeded);
        Assert.True((await finance.RecordCostAsync(orderId, w.Manager.Id, Statuses.WorkCostKind.Labour, 120m, null)).Succeeded);

        var money = await finance.GetDepartmentMoneyAsync(w.Department.Id, 2098);

        Assert.NotNull(money);
        Assert.Equal(10_000m, money.Budget);
        Assert.Equal(370.50m, money.Spent);
        Assert.Equal(9_629.50m, money.Remaining);
    }

    [Fact]
    public async Task Only_a_manager_of_the_city_sets_a_budget_and_setting_it_again_changes_it()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var finance = Get<IFinanceService>();

        Assert.False((await finance.SetBudgetAsync(w.Reviewer.Id, w.Department.Id, 2098, 5000m)).Succeeded);
        Assert.False((await finance.SetBudgetAsync(other.Manager.Id, w.Department.Id, 2098, 5000m)).Succeeded); // another city's manager
        Assert.False((await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, -1m)).Succeeded);
        Assert.False((await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2100, 5000m)).Succeeded);       // two years ahead
        Assert.True((await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, 5000m)).Succeeded);
        Assert.True((await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, 7000m)).Succeeded);

        Assert.Equal(7000m, (await finance.GetDepartmentMoneyAsync(w.Department.Id, 2098))!.Budget);
        Assert.Equal(1, await Fresh().Budgets.CountAsync(b => b.DepartmentId == w.Department.Id));
    }

    [Fact]
    public async Task Money_moves_between_departments_of_the_same_city_when_there_is_enough_left()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        var finance = Get<IFinanceService>();
        await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, 10_000m);
        await finance.SetBudgetAsync(w.Manager.Id, parks.Id, 2098, 2_000m);
        var (_, orderId) = await AssignedJobAsync(w);
        await finance.RecordCostAsync(orderId, w.Supervisor.Id, Statuses.WorkCostKind.Equipment, 4_000m, null);

        Assert.False((await finance.TransferAsync(w.Manager.Id, w.Department.Id, w.Department.Id, 2098, 100m, "Same place")).Succeeded);
        var tooMuch = await finance.TransferAsync(w.Manager.Id, w.Department.Id, parks.Id, 2098, 7_000m, "Trees for the new park");
        Assert.False(tooMuch.Succeeded);                 // only 6,000 is left
        Assert.Contains("left", tooMuch.Error);
        Assert.False((await finance.TransferAsync(w.Manager.Id, w.Department.Id, parks.Id, 2098, 1_000m, "no")).Succeeded);
        Assert.True((await finance.TransferAsync(w.Manager.Id, w.Department.Id, parks.Id, 2098, 1_500m, "Trees for the new park")).Succeeded);

        var roads = await finance.GetDepartmentMoneyAsync(w.Department.Id, 2098);
        var park = await finance.GetDepartmentMoneyAsync(parks.Id, 2098);
        Assert.Equal(8_500m, roads!.Budget);
        Assert.Equal(4_500m, roads.Remaining);
        Assert.Equal(3_500m, park!.Budget);
        Assert.Equal(2, (await finance.ListMoneyAsync(2098)).Count);
    }

    [Fact]
    public async Task A_transfer_to_a_department_without_a_budget_is_refused()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        var finance = Get<IFinanceService>();
        await finance.SetBudgetAsync(w.Manager.Id, w.Department.Id, 2098, 10_000m);

        var result = await finance.TransferAsync(w.Manager.Id, w.Department.Id, parks.Id, 2098, 500m, "Trees for the new park");

        Assert.False(result.Succeeded);
        Assert.Contains("budget", result.Error);
    }

    [Fact]
    public async Task Volunteer_hours_are_valued_at_the_citys_hourly_rate()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == w.City.Id).VolunteerHourValue = 10m);
        var policy = Get<RoadNa.Web.Services.Volunteers.IVolunteerPolicyService>();
        var ads = Get<RoadNa.Web.Services.Volunteers.IVolunteerAdService>();
        await policy.PublishAsync(w.Manager.Id, "Volunteers work unpaid, wear the vest and follow the crew leader.", null);
        await policy.SignAsync(w.Resident.Id, "Lina Obeidat", null);
        var ad = (await ads.PostAsync(w.Manager.Id, new RoadNa.Web.Services.Volunteers.NewAd(Statuses.VolunteerAdKind.Work, "Plant trees in the park", "Al-Nuzha park", Clock.GetUtcNow().UtcDateTime.AddDays(1), 5))).Value;
        var application = (await ads.ApplyAsync(w.Resident.Id, ad.Id, null)).Value;
        await ads.AcceptAsync(application.Id, w.Manager.Id);
        Clock.Advance(TimeSpan.FromDays(2));
        await ads.RecordHoursAsync(application.Id, w.Manager.Id, 4.5m);

        var help = await Get<IFinanceService>().GetVolunteerHelpAsync(w.City.Id, 2098);

        Assert.Equal(4.5m, help.Hours);
        Assert.Equal(45m, help.Value);
    }
}
