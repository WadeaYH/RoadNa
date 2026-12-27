using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>Writing down what a repair cost, and correcting it: nothing is deleted, and only the right people see or change it.</summary>
public class CostCorrectionTests : ServiceTest
{
    private IFinanceService Finance => Get<IFinanceService>();
    private static CostInput Right(decimal amount) => new(Statuses.WorkCostKind.Labour, amount, "Two hours");

    private async Task<(World W, int Order, int Cost)> CostAsync()
    {
        var w = await SetUpWorldAsync();
        var (_, order) = await AssignedJobAsync(w);
        Assert.True((await Finance.RecordCostAsync(order, w.Supervisor.Id, Statuses.WorkCostKind.Materials, 220m, " Asphalt ")).Succeeded);
        return (w, order, Fresh().WorkCosts.Single(c => c.WorkOrderId == order).Id);
    }

    [Fact]
    public async Task A_corrected_line_stays_with_who_when_and_why_and_the_new_one_keeps_its_date()
    {
        var (w, order, id) = await CostAsync();
        var written = Clock.GetUtcNow().UtcDateTime;
        Clock.Advance(TimeSpan.FromDays(400));   // next year
        Assert.True((await Finance.CorrectCostAsync(id, w.Manager.Id, " Wrong bill ", Right(202.5m))).Succeeded);

        var lines = (await Finance.GetJobCostsAsync(order, w.Supervisor.Id))!.Lines;
        Assert.Equal([false, true], lines.Select(l => l.Counts));
        var (old, next) = (lines[0], lines[1]);
        Assert.Equal((220m, "Asphalt", w.Supervisor.FullName, w.Manager.FullName, "Wrong bill", true), (old.Amount, old.Note, old.WrittenBy, old.VoidedBy, old.VoidReason, old.Replaced));
        Assert.Equal(Clock.GetUtcNow().UtcDateTime, old.VoidedAt);
        Assert.Equal((202.5m, written, w.Manager.FullName, 220m), (next.Amount, next.At, next.WrittenBy, next.CorrectsAmount!.Value));
        Assert.Equal(old.VoidedAt, next.CorrectedAt);
        Assert.Equal(202.5m, (await Finance.GetOverviewAsync(written.Year, w.City.Id)).Monthly.Sum());
        Assert.Equal(0m, (await Finance.GetOverviewAsync(written.Year + 1, w.City.Id)).Monthly.Sum());
    }

    [Fact]
    public async Task A_line_is_corrected_once_and_the_new_line_can_be_corrected_again()
    {
        var (w, order, id) = await CostAsync();
        Assert.True((await Finance.CorrectCostAsync(id, w.Supervisor.Id, "First", Right(100m))).Succeeded);
        Assert.Equal(FinanceService.CostChanged, (await Finance.CorrectCostAsync(id, w.Manager.Id, "Second", Right(90m))).Error);
        Assert.Equal(FinanceService.CostChanged, (await Finance.CorrectCostAsync(id, w.Manager.Id, "Second", null)).Error);

        var newest = Fresh().WorkCosts.OrderByDescending(c => c.Id).First(c => c.WorkOrderId == order).Id;
        Assert.True((await Finance.CorrectCostAsync(newest, w.Manager.Id, "Third", Right(80m))).Succeeded);
        var costs = (await Finance.GetJobCostsAsync(order, w.Manager.Id))!;
        Assert.Equal([220m, 100m, 80m], costs.Lines.Select(l => l.Amount));
        Assert.Equal(80m, costs.Total);
    }

    [Fact]
    public async Task A_cancelled_cost_leaves_no_total_and_not_zero()
    {
        var (w, order, id) = await CostAsync();
        Assert.True((await Finance.CorrectCostAsync(id, w.Supervisor.Id, "Wrong job", null)).Succeeded);
        var costs = (await Finance.GetJobCostsAsync(order, w.Supervisor.Id))!;
        Assert.Null(costs.Total);
        Assert.False(Assert.Single(costs.Lines).Replaced);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("ab", 10)]
    [InlineData("A good reason", 0)]
    [InlineData("A good reason", -5)]
    [InlineData("A good reason", 10.005)]
    public async Task A_reason_and_a_real_amount_are_needed(string reason, double amount)
    {
        var (w, order, id) = await CostAsync();
        Assert.False((await Finance.CorrectCostAsync(id, w.Supervisor.Id, reason, Right((decimal)amount))).Succeeded);
        Assert.False((await Finance.CorrectCostAsync(id, w.Supervisor.Id, new string('a', 201), Right(10m))).Succeeded);
        Assert.False((await Finance.CorrectCostAsync(id, w.Supervisor.Id, "Nothing new", new CostInput(Statuses.WorkCostKind.Materials, 220m, "Asphalt"))).Succeeded);
        Assert.Equal(220m, (await Finance.GetJobCostsAsync(order, w.Supervisor.Id))!.Total);
    }

    [Fact]
    public async Task Only_the_crews_supervisor_and_the_city_manager_see_and_change_costs()
    {
        var (w, order, id) = await CostAsync();
        var otherSupervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        var otherCity = await SetUpWorldAsync("TB");
        foreach (var person in new[] { w.Reviewer, w.Leader, w.Member, w.Resident, otherSupervisor, otherCity.Manager })
        {
            var finance = SignedIn(person).GetRequiredService<IFinanceService>();
            Assert.Null(await finance.GetJobCostsAsync(order, person.Id));
            Assert.False((await finance.RecordCostAsync(order, person.Id, Statuses.WorkCostKind.Labour, 5m, null)).Succeeded);
            Assert.False((await finance.CorrectCostAsync(id, person.Id, "Not mine", null)).Succeeded);
        }
        foreach (var person in new[] { w.Supervisor, w.Manager })
            Assert.Equal(220m, (await SignedIn(person).GetRequiredService<IFinanceService>().GetJobCostsAsync(order, person.Id))!.Total);

        // The job page gets nothing to draw for the others.
        Assert.Null((await SignedIn(w.Reviewer).GetRequiredService<IJobPageService>().GetAsync(order, w.Reviewer.Id, w.Reviewer.Role))!.Costs);
        Assert.NotNull((await SignedIn(w.Manager).GetRequiredService<IJobPageService>().GetAsync(order, w.Manager.Id, w.Manager.Role))!.Costs);
    }

    [Theory]
    [InlineData("1250", 1250)]
    [InlineData("1,250", 1250)]
    [InlineData(" 1,250.50 ", 1250.50)]
    [InlineData("45.5", 45.5)]
    [InlineData("12,500", 12500)]
    [InlineData("\u0661\u0662\u0665\u0660", 1250)]
    public void An_amount_is_read_as_people_type_it(string text, double amount) => Assert.Equal((decimal)amount, MoneyText.Read(text));

    [Theory]
    [InlineData("")]
    [InlineData("12,5")]
    [InlineData("1.255")]
    [InlineData("-5")]
    [InlineData("1,25,000")]
    [InlineData("12 JOD")]
    [InlineData("1e3")]
    public void Anything_else_is_not_an_amount(string text) => Assert.Null(MoneyText.Read(text));
}
