using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Briefings.Sections;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.LiveRecords;

namespace RoadNa.Tests.Services;

/// <summary>Budget and costs: every department is always there, the next step follows the rules, and the budgets are saved together or not at all.</summary>
public class BudgetPlanTests : ServiceTest
{
    private const int Year = 2098;   // the clock of the tests stands on 10 March 2098: 19% of the year is gone
    private static readonly DateOnly March = new(Year, 3, 10), December = new(Year, 12, 29);

    protected override void AddMoreServices(IServiceCollection services) => new BriefingModule().Register(services, new ConfigurationBuilder().Build());

    private IFinanceService Finance(World w) => SignedIn(w.Manager).GetRequiredService<IFinanceService>();
    private Task<BudgetPlan> PlanAsync(World w, int year = Year) => SignedIn(w.Manager).GetRequiredService<IBudgetPlanService>().GetAsync(year);
    private Task<Result> SetAsync(World w, params (int Department, string? Amount)[] amounts) => SetAsync(w, w.Manager, Year, amounts);
    private Task<Result> SetAsync(World w, AppUser person, int year, params (int Department, string? Amount)[] amounts) =>
        SignedIn(person).GetRequiredService<IFinanceService>().SetBudgetsAsync(person.Id, year, amounts.Select(a => new BudgetInput(a.Department, a.Amount)).ToList());

    private async Task SpendAsync(World w, Department department, decimal amount, DateTime? at = null)
    {
        var (_, order) = await AssignedJobAsync(w, 32.5m + Random.Shared.Next(1, 900) / 10_000m, $"Repair {Guid.NewGuid():N}");
        await ChangeAsync(db =>
        {
            if (department.Id != w.Department.Id)
            {
                var team = new Team { DepartmentId = department.Id, Name = $"Crew {Guid.NewGuid():N}"[..20], LeaderId = w.Leader.Id, SupervisorId = w.Supervisor.Id };
                db.Teams.Add(team); db.SaveChanges();
                db.WorkOrders.Single(o => o.Id == order).TeamId = team.Id;
            }
            db.WorkCosts.Add(new WorkCost { WorkOrderId = order, Kind = Statuses.WorkCostKind.Materials, Amount = amount, RecordedById = w.Supervisor.Id, RecordedAt = at ?? Clock.GetUtcNow().UtcDateTime });
        });
    }

    // ---------- The bug: a department without a budget was not on the page ----------

    [Fact]
    public async Task Two_departments_and_one_budget_shows_both_and_counts_both()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        Assert.True((await SetAsync(w, (w.Department.Id, "10,000"))).Succeeded);
        await SpendAsync(w, w.Department, 1_000m); await SpendAsync(w, parks, 250.50m);

        var plan = await PlanAsync(w);
        Assert.Equal(2, plan.Rows.Count);
        var without = plan.Rows.Single(r => r.Id == parks.Id);
        Assert.Equal((null, 250.50m, MoneyState.NoBudget), (without.Budget, without.Spent, without.State));
        Assert.Equal((10_000m, 1_250.50m, 9_000m, 250.50m), (plan.Budget, plan.Spent, plan.Left, plan.SpentWithoutBudget));

        // The same numbers in the chart, the repairs, the City view and the file
        var overview = await Finance(w).GetOverviewAsync(Year, w.City.Id);
        Assert.Equal((1_250.50m, 1_250.50m, 1_250.50m), (overview.Monthly.Sum(), overview.Departments.Sum(d => d.Spent), overview.Repairs.Sum(r => r.Cost)));
        Assert.Equal(2, overview.Departments.Count);
        Assert.Equal(new[] { BudgetRules.Short(w.Department.Name), BudgetRules.Short(parks.Name) }.Order(), overview.Repairs.Select(r => r.Department).Order());
    }

    // ---------- What one repair costs: the money of a year over the different reports with a cost in that year ----------

    [Fact]
    public async Task A_repair_of_December_that_gets_its_cost_in_January_counts_in_January()
    {
        var w = await SetUpWorldAsync();
        Clock.Advance(new DateTime(Year, 12, 28, 8, 0, 0) - Clock.GetUtcNow().UtcDateTime);
        var (report, order) = await AssignedJobAsync(w);
        await SubmitJobAsync(w, order);
        Assert.True((await Get<RoadNa.Web.Services.Work.IWorkCheckService>().ApproveAsync(order, w.Supervisor.Id)).Succeeded);
        Assert.Equal(Year, Fresh().ReportClosed.Single(c => c.ReportId == report).ClosedAt.Year);   // closed in December
        Clock.Advance(TimeSpan.FromDays(7));
        Assert.True((await Get<IFinanceService>().RecordCostAsync(order, w.Supervisor.Id, Statuses.WorkCostKind.Materials, 300m, null)).Succeeded);
        Assert.True((await Get<IFinanceService>().RecordCostAsync(order, w.Supervisor.Id, Statuses.WorkCostKind.Labour, 100m, null)).Succeeded);

        var (old, january) = (await Finance(w).GetOverviewAsync(Year, w.City.Id), await Finance(w).GetOverviewAsync(Year + 1, w.City.Id));
        Assert.Equal((0, null, null), (old.RepairsWithCost, old.RepairAverage, old.Departments.Single().RepairAverage));   // no cost: no number, never 0 JOD
        Assert.Equal((1, 400m, 400m), (january.RepairsWithCost, january.RepairAverage, january.Departments.Single().RepairAverage));   // two costs, one repair
    }

    [Fact]
    public async Task One_repair_is_counted_once_in_the_city_and_once_in_each_department_that_paid()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        await SpendAsync(w, w.Department, 300m); await SpendAsync(w, parks, 50m);
        var other = await SetUpWorldAsync("TB");
        await SpendAsync(other, other.Department, 9_000m);   // never in the numbers of this city
        // Parks had a job on the first report too, and one cost was cancelled: that one counts nowhere.
        await ChangeAsync(db =>
        {
            var roads = db.WorkOrders.Single(o => o.TeamId == w.Team.Id);
            var second = new WorkOrder { ReportId = roads.ReportId, TeamId = db.Teams.Single(t => t.DepartmentId == parks.Id).Id, Code = "WO-2098-90001", AssignedById = roads.AssignedById, DueAt = roads.DueAt, Status = Statuses.WorkOrderStatus.Approved };
            db.WorkOrders.Add(second); db.SaveChanges();
            db.WorkCosts.Add(new WorkCost { WorkOrderId = second.Id, Kind = Statuses.WorkCostKind.Labour, Amount = 150m, RecordedById = w.Supervisor.Id, RecordedAt = Clock.GetUtcNow().UtcDateTime });
        });
        var (_, cancelled) = await AssignedJobAsync(w, 32.7m, "Cancelled cost");
        Assert.True((await Get<IFinanceService>().RecordCostAsync(cancelled, w.Supervisor.Id, Statuses.WorkCostKind.Materials, 777m, null)).Succeeded);
        var line = Fresh().WorkCosts.Single(c => c.WorkOrderId == cancelled).Id;
        Assert.True((await Get<IFinanceService>().CorrectCostAsync(line, w.Supervisor.Id, "Wrong job", null)).Succeeded);

        var overview = await Finance(w).GetOverviewAsync(Year, w.City.Id);
        Assert.Equal((2, 250m), (overview.RepairsWithCost, overview.RepairAverage));   // 500 JOD over 2 reports, not over 3 jobs
        Assert.Equal((1, 300m), overview.Departments.Where(d => d.Id == w.Department.Id).Select(d => (d.Repairs, d.RepairAverage!.Value)).Single());
        Assert.Equal((2, 100m), overview.Departments.Where(d => d.Id == parks.Id).Select(d => (d.Repairs, d.RepairAverage!.Value)).Single());
    }

    [Fact]
    public async Task The_AI_card_and_the_live_answer_follow_the_same_rule()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        await SetAsync(w, (w.Department.Id, "10000"));
        await SpendAsync(w, w.Department, 1_000m); await SpendAsync(w, parks, 250m);

        var source = SignedIn(w.Manager).GetRequiredService<IEnumerable<IBriefingSource>>().Single(s => s.Key == BriefingSections.Money);
        var card = await source.ReadAsync(w.City.Id, Clock.GetUtcNow().UtcDateTime);
        Assert.Equal((1_250m, 9_000m), (card.Metrics.Single(m => m.Label == "Spent").Number, card.Metrics.Single(m => m.Label == "Left").Number));
        Assert.Contains(card.Facts, f => f.Text == $"1 department has no budget for 2098 yet: {parks.Name}. It already spent 250 JOD.");
        Assert.True(card.Steps!.ContainsKey(StepKey.Of(StepKey.SetBudgets, Year)));

        var live = await SignedIn(w.Manager).GetRequiredService<ILiveRecordService>().ReadAsync(LiveLists.Budget, null, new LiveAsker(w.Manager.Id, w.Manager.Role, w.City.Id));
        Assert.Contains(parks.Name, live!.Text);
        Assert.Contains("Spent by all departments: 1,250 JOD", live.Text);
        Assert.Equal(("9,000", "JOD left"), (live.Card.Big, live.Card.Unit));
        Assert.Contains(live.Card.Parts!, p => p.Name == parks.Name && p.Say == "No budget yet, 250 JOD spent" && p.Percent is null);

        await SetAsync(w, (parks.Id, "0"));
        card = await source.ReadAsync(w.City.Id, Clock.GetUtcNow().UtcDateTime);
        Assert.False(card.Steps!.ContainsKey(StepKey.Of(StepKey.SetBudgets, Year)));
        Assert.Contains(card.Facts, f => f.Level == BriefingLevel.Urgent && f.Text.Contains("a 2098 budget of 0 and spent 250 JOD"));
    }

    [Fact]
    public async Task A_budget_of_0_is_a_budget()
    {
        var w = await SetUpWorldAsync();
        Assert.True((await SetAsync(w, (w.Department.Id, "0"))).Succeeded);
        var row = Assert.Single((await PlanAsync(w)).Rows);
        Assert.Equal((0m, MoneyState.Well), (row.Budget, row.State));
        Assert.NotEqual(NextKind.SetBudgets, (await PlanAsync(w)).Next.Kind);

        await SpendAsync(w, w.Department, 5m);
        Assert.Equal(MoneyState.Over, Assert.Single((await PlanAsync(w)).Rows).State);
    }

    [Fact]
    public async Task Another_citys_departments_never_show_and_cannot_be_changed()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        await SetAsync(other, (other.Department.Id, "500")); await SpendAsync(other, other.Department, 77m, new DateTime(2091, 5, 1, 0, 0, 0, DateTimeKind.Utc));

        var plan = await PlanAsync(w);
        Assert.Equal(w.Department.Id, Assert.Single(plan.Rows).Id);
        Assert.Equal((0m, 0m), (plan.Budget, plan.Spent));
        Assert.DoesNotContain(2091, plan.Years);
        Assert.Contains(2091, (await PlanAsync(other)).Years);

        // One department of somebody else and nothing is saved, not even the own one.
        Assert.False((await SetAsync(w, (w.Department.Id, "100"), (other.Department.Id, "100"))).Succeeded);
        Assert.Null(Assert.Single((await PlanAsync(w)).Rows).Budget);
        Assert.Equal(500m, Assert.Single((await PlanAsync(other)).Rows).Budget);
    }

    // ---------- The next step ----------

    private static BudgetRow Row(int id, string name, decimal? budget, decimal spent, DateOnly? today = null) =>
        new(id, name, budget, spent, BudgetRules.State(budget, spent, BudgetRules.YearGone(Year, today ?? March)));

    private static NextStep Next(DateOnly today, bool nextYearPlanned, params BudgetRow[] rows) => BudgetPlanService.Decide(Year, today, rows, nextYearPlanned);

    [Fact]
    public void Rule_a_a_missing_budget_comes_before_everything_else()
    {
        var next = Next(December, false, Row(1, "Roads Department", 100, 900, December), Row(2, "Parks Department", null, 0), Row(3, "Lighting Division", null, 3));
        Assert.Equal((NextKind.SetBudgets, "2 departments have no budget yet."), (next.Kind, next.Title));
        Assert.Equal(["1 of 3 have a budget", "Starts when all have one", "Nothing yet"], next.Steps.Select(s => s.Say));
        Assert.Equal([StepMark.Now, StepMark.Later, StepMark.Later], next.Steps.Select(s => s.Mark));
        Assert.Equal("Parks has no budget yet.", Next(March, true, Row(2, "Parks Department", null, 0)).Title);
    }

    [Fact]
    public void Rule_b_the_one_most_over_its_budget_gets_money_from_the_one_with_the_most_left()
    {
        BudgetRow roads = Row(1, "Roads Department", 90_000, 94_815), parks = Row(2, "Parks Department", 100, 101), clean = Row(3, "Sanitation Department", 50_000, 25_155), light = Row(4, "Lighting Division", 40_000, 25_155);
        var next = Next(March, true, light, parks, clean, roads);
        Assert.Equal((NextKind.MoveMoney, "Roads is 4,815 JOD over its budget.", "Sanitation has the most left: 24,845 JOD. Move some of it to Roads."), (next.Kind, next.Title, next.Text));
        Assert.Equal((1, 3), (next.About!.Id, next.From!.Id));
        Assert.Equal([StepMark.Done, StepMark.Done, StepMark.Now], next.Steps.Select(s => s.Mark));
    }

    [Theory]
    [InlineData(4_815, NextKind.MoveMoney)]          // exactly enough
    [InlineData(4_814.99, NextKind.ChangeBudget)]
    public void Rule_b_when_nobody_has_enough_left_its_budget_is_changed(decimal left, NextKind expected)
    {
        var next = Next(March, true, Row(1, "Roads Department", 90_000, 94_815), Row(2, "Parks Department", 10_000, 10_000 - left));
        Assert.Equal(expected, next.Kind);
        Assert.Equal(expected == NextKind.MoveMoney, next.From is not null);
    }

    [Theory]
    [InlineData(29, NextKind.AllWell)]        // 19% of the year is gone: 10 points ahead is still well
    [InlineData(30, NextKind.SeeSpending)]    // 11 points is too fast, the same line as on the AI card
    [InlineData(100, NextKind.SeeSpending)]
    public void Rule_c_more_than_10_points_ahead_of_the_year_is_too_fast(decimal spent, NextKind expected)
    {
        Assert.Equal(19, BudgetRules.YearGone(Year, March));
        var next = Next(March, true, Row(1, "Roads Department", 100, 1), Row(2, "Drainage", 100, spent));
        Assert.Equal(expected, next.Kind);
        if (expected == NextKind.SeeSpending) Assert.Equal(spent == 100 ? "Drainage has nothing left." : "Drainage spends too fast.", next.Title);
    }

    [Theory]
    [InlineData(29, false, NextKind.PlanNextYear, "2098 ends in 3 days")]
    [InlineData(31, false, NextKind.PlanNextYear, "2098 ends today")]
    [InlineData(29, true, NextKind.AllWell, "nothing to do now")]
    public void Rule_d_in_December_an_empty_next_year_is_planned(int day, bool planned, NextKind expected, string words)
    {
        var next = Next(new DateOnly(Year, 12, day), planned, Row(1, "Roads Department", 100, 50, December));
        Assert.Equal(expected, next.Kind);
        Assert.Contains(words, next.Text);
    }

    [Fact]
    public async Task Rule_d_looks_at_the_budgets_of_next_year_and_only_in_December()
    {
        var w = await SetUpWorldAsync();
        await SetAsync(w, (w.Department.Id, "100"));
        Assert.Equal(NextKind.AllWell, (await PlanAsync(w)).Next.Kind);
        Clock.Advance(new DateTime(Year, 11, 30, 21, 30, 0, DateTimeKind.Utc) - Clock.GetUtcNow().UtcDateTime);   // 1 December, half past midnight in Jordan
        Assert.Equal(NextKind.PlanNextYear, (await PlanAsync(w)).Next.Kind);
        Assert.True((await SetAsync(w, w.Manager, Year + 1, (w.Department.Id, "120"))).Succeeded);
        Assert.Equal(NextKind.AllWell, (await PlanAsync(w)).Next.Kind);
        Assert.Equal(NextKind.YearPlanned, (await PlanAsync(w, Year + 1)).Next.Kind);
    }

    [Fact]
    public void Rule_e_nothing_to_do_and_a_finished_year_asks_for_nothing()
    {
        var well = Next(March, true, Row(1, "Roads Department", 100, 10));
        Assert.Equal((NextKind.AllWell, "All departments are going well."), (well.Kind, well.Title));
        Assert.Equal([StepMark.Done, StepMark.Now, StepMark.Later], well.Steps.Select(s => s.Mark));
        Assert.Equal(NextKind.YearOver, BudgetPlanService.Decide(Year, new DateOnly(Year + 1, 1, 1), [Row(1, "Roads Department", null, 10)], false).Kind);
        Assert.Equal(NextKind.NoDepartments, Next(March, true).Kind);
    }

    [Fact]
    public async Task The_department_that_needs_something_stands_first()
    {
        var w = await SetUpWorldAsync();
        var rest = new List<Department>(); for (var i = 0; i < 4; i++) rest.Add(await AddDepartmentAsync(w.City));
        await SetAsync(w, (w.Department.Id, "100"), (rest[0].Id, "100"), (rest[1].Id, "100"), (rest[2].Id, "100"));
        await SpendAsync(w, w.Department, 5m); await SpendAsync(w, rest[0], 60m); await SpendAsync(w, rest[1], 130m); await SpendAsync(w, rest[2], 10m);
        Assert.Equal([rest[3].Id, rest[1].Id, rest[0].Id, rest[2].Id, w.Department.Id], (await PlanAsync(w)).Rows.Select(r => r.Id));
    }

    // ---------- Setting the budgets ----------

    [Theory]
    [InlineData("12,5")] [InlineData("-5")] [InlineData("abc")] [InlineData("1.234")] [InlineData("100,000,001")]
    public async Task One_wrong_amount_saves_nothing(string wrong)
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        await SetAsync(w, (w.Department.Id, "700"));
        var result = await SetAsync(w, (w.Department.Id, "900"), (parks.Id, wrong));
        Assert.False(result.Succeeded);
        Assert.StartsWith(BudgetRules.Short(parks.Name) + ":", result.Error);   // it says which one
        Assert.Equal((700m, null), ((await PlanAsync(w)).Rows.Single(r => r.Id == w.Department.Id).Budget, (await PlanAsync(w)).Rows.Single(r => r.Id == parks.Id).Budget));
    }

    [Fact]
    public async Task An_empty_field_stays_no_budget_and_never_takes_one_away()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        Assert.False((await SetAsync(w, (w.Department.Id, ""), (parks.Id, null))).Succeeded);
        Assert.True((await SetAsync(w, (w.Department.Id, "\u0661\u0662\u0660\u0660"), (parks.Id, " "))).Succeeded);   // 1200 in Arabic digits
        Assert.Equal(1_200m, Assert.Single(await Fresh().Budgets.Where(b => b.DepartmentId == w.Department.Id || b.DepartmentId == parks.Id).ToListAsync()).Amount);
        Assert.Contains("has a budget already", (await SetAsync(w, (w.Department.Id, ""), (parks.Id, "5"))).Error);
        Assert.Null((await PlanAsync(w)).Rows.Single(r => r.Id == parks.Id).Budget);
        Assert.False((await SetAsync(w, (parks.Id, "5"), (parks.Id, "6"))).Succeeded);
    }

    [Fact]
    public async Task Only_the_manager_and_the_super_admin_save()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        foreach (var person in new[] { w.Reviewer, w.Supervisor, w.Leader, w.Resident, other.Manager }) Assert.False((await SetAsync(w, person, Year, (w.Department.Id, "5"))).Succeeded);
        Assert.Empty(await Fresh().Budgets.Where(b => b.DepartmentId == w.Department.Id).ToListAsync());
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        Assert.True((await SignedInTo(admin, w.City.Id).GetRequiredService<IFinanceService>().SetBudgetsAsync(admin.Id, Year, [new(w.Department.Id, "5")])).Succeeded);
        Assert.True((await SetAsync(w, (w.Department.Id, "6"))).Succeeded);

        // The door itself: the new address stands in a controller for these two roles only.
        Assert.Equal([Statuses.AppUserRole.Admin, Statuses.AppUserRole.Manager], typeof(FinanceController).GetCustomAttribute<AllowRolesAttribute>()!.Roles!.Split(',', StringSplitOptions.TrimEntries).Order());
        Assert.NotNull(typeof(FinanceController).GetMethod(nameof(FinanceController.SetBudgets))!.GetCustomAttribute<Microsoft.AspNetCore.Mvc.HttpPostAttribute>());
    }

    [Fact]
    public async Task The_amount_a_person_types_is_the_budget_they_see_also_after_money_was_moved()
    {
        var w = await SetUpWorldAsync();
        var parks = await AddDepartmentAsync(w.City);
        await SetAsync(w, (w.Department.Id, "1000"), (parks.Id, "500"));
        Assert.True((await Finance(w).TransferAsync(w.Manager.Id, w.Department.Id, parks.Id, Year, 200m, "Trees for the park")).Succeeded);
        Assert.True((await SetAsync(w, (w.Department.Id, "800"), (parks.Id, "900"))).Succeeded);
        var rows = (await PlanAsync(w)).Rows;
        Assert.Equal((800m, 900m), (rows.Single(r => r.Id == w.Department.Id).Budget, rows.Single(r => r.Id == parks.Id).Budget));
    }

    // ---------- The year is the year in Jordan ----------

    [Fact]
    public async Task On_1_January_in_Jordan_the_new_year_opens_and_a_cost_belongs_to_it()
    {
        var w = await SetUpWorldAsync();
        var midnight = new DateTime(Year, 12, 31, 21, 0, 0, DateTimeKind.Utc);   // 1 January 2099, 0:00 in Jordan
        await SpendAsync(w, w.Department, 10m, midnight.AddMinutes(-1)); await SpendAsync(w, w.Department, 7m, midnight.AddMinutes(1));
        var plans = SignedIn(w.Manager).GetRequiredService<IBudgetPlanService>();

        Clock.Advance(midnight.AddMinutes(-30) - Clock.GetUtcNow().UtcDateTime);
        Assert.Equal(Year, plans.ThisYear);
        Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(Year + 1, plans.ThisYear);

        var (old, now) = (await PlanAsync(w), await PlanAsync(w, Year + 1));
        Assert.Equal((10m, 7m, 10m), (old.Spent, now.Spent, now.Rows[0].SpentBefore));
        Assert.Equal([Year, Year + 1, Year + 2], now.Years);
        Assert.Equal((NextKind.YearOver, NextKind.SetBudgets), (old.Next.Kind, now.Next.Kind));
        var (before, after) = (await Finance(w).GetOverviewAsync(Year, w.City.Id), await Finance(w).GetOverviewAsync(Year + 1, w.City.Id));
        Assert.Equal((12, 10m, 1, 7m), (before.MonthsSoFar, before.Monthly[11], after.MonthsSoFar, after.Monthly[0]));
        Assert.Equal((10m, 7m), (before.Repairs.Sum(r => r.Cost), after.Repairs.Sum(r => r.Cost)));
        Assert.True((await SetAsync(w, w.Manager, Year + 2, (w.Department.Id, "5"))).Succeeded);    // next year moved on too
        Assert.False((await SetAsync(w, w.Manager, Year + 3, (w.Department.Id, "5"))).Succeeded);
    }

    [Fact]
    public async Task The_switch_has_the_years_with_data_and_next_year()
    {
        var w = await SetUpWorldAsync();
        Assert.Equal([Year, Year + 1], (await PlanAsync(w)).Years);
        await SetAsync(w, w.Manager, 2095, (w.Department.Id, "5"));
        Assert.Equal([2095, Year, Year + 1], (await PlanAsync(w)).Years);
        Assert.Equal(Year, (await PlanAsync(w, 1800)).Year);   // a year without data opens this one
    }
}
