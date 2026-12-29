using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Finance: departments without a budget, each department's spending compared with how much of the year has passed, and the dearest repair.</summary>
public sealed class MoneySource(IFinanceService finance) : IBriefingSource
{
    public string Key => BriefingSections.Money;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var today = AmmanTime.ToLocal(now);
        var money = await finance.GetOverviewAsync(today.Year, municipalityId);
        var planned = money.Departments.Where(d => d.Budget is not null).ToList();
        var missing = money.Departments.Where(d => d.Budget is null).ToList();
        // A budget of 0 is only worth a line when money was spent from it. That one stands first.
        var departments = planned.Where(d => d.Budget > 0 || d.Spent > 0).OrderByDescending(d => d.Budget > 0 ? d.Spent / d.Budget : decimal.MaxValue).ToList();
        if (planned.Count == 0 && money.Repairs.Count == 0) return BriefingFigures.None(BriefingSections.Money);

        var yearGone = BudgetRules.YearGone(today.Year, DateOnly.FromDateTime(today));
        var steps = new Dictionary<string, string?>();
        if (missing.Count > 0) steps[StepKey.Of(StepKey.SetBudgets, today.Year)] = null;
        foreach (var (d, level) in departments.Select(d => (d, Level(d, yearGone))))
        {
            if (level == BriefingLevel.Urgent) steps[StepKey.Of(StepKey.OverBudget, d.Id)] = null;
            if (level is BriefingLevel.Urgent or BriefingLevel.Watch) steps[StepKey.Of(StepKey.FastSpending, d.Id)] = null;
        }

        var facts = new List<BriefingFact>();
        if (missing.Count > 0) facts.Add(new("M0", BriefingLevel.Watch, Missing(missing, planned.Count, today.Year), $"Set the {today.Year} budget of each department", [StepKey.Of(StepKey.SetBudgets, today.Year)]));
        foreach (var (d, i) in departments.Take(5).Select((d, i) => (d, i + 1))) facts.Add(DepartmentFact($"M{i}", d, today.Year, yearGone));
        if (money.Repairs.MaxBy(r => r.Cost) is { } dearest)
            facts.Add(new("M8", BriefingLevel.Info, $"The most expensive repair of {today.Year} is {dearest.Reference} {Say.Title(dearest.Title)}: {Say.Money(dearest.Cost)}."));
        var hours = money.Help.Sum(h => h.Hours);
        if (hours > 0) facts.Add(new("M9", BriefingLevel.Good, $"Volunteers gave {hours:0.#} hours this year, worth about {Say.Money(money.Help.Sum(h => h.Value))} at the crew rate."));

        // Spent is of every department. Left is only of those with a budget.
        decimal spent = money.Departments.Sum(d => d.Spent), left = planned.Sum(d => (d.Budget ?? 0) - d.Spent);
        return new(BriefingSections.Money, facts,
            [new("Spent", Say.Money(spent), Number: spent), .. planned.Count == 0 ? (BriefingMetric[])[] : [new("Left", Say.Money(left), left < 0 ? BriefingLevel.Urgent : BriefingLevel.Info, Number: left)], new("Year gone", $"{yearGone}%", Number: yearGone)],
            "Share of each budget used",
            departments.Take(5).Select(d => new BriefingBar(d.Name, d.Budget > 0 ? Math.Min(100, Used(d)) : 100, d.Budget > 0 ? $"{Used(d)}%" : Say.Money(d.Spent), Level(d, yearGone))).ToList())
        { Steps = steps };
    }

    // Spending is judged against the calendar: 80% used in May is a problem, in December it is normal.
    private static string Level(FinanceDepartment d, int yearGone)
    {
        return BudgetRules.State(d.Budget, d.Spent, yearGone) switch
        {
            MoneyState.Over or MoneyState.NothingLeft => BriefingLevel.Urgent,
            MoneyState.TooFast => BriefingLevel.Watch,
            _ => d.Spent == 0 ? BriefingLevel.Info : BriefingLevel.Good,
        };
    }

    private static int Used(FinanceDepartment d) => BudgetRules.Percent(d.Spent, d.Budget ?? 0);

    // The live answers read this line too, so it has the names and the money: the model never has to count.
    private static string Missing(List<FinanceDepartment> missing, int planned, int year)
    {
        var spent = missing.Sum(d => d.Spent);
        var who = planned == 0 ? $"No department has a budget for {year} yet" : $"{Say.Count(missing.Count, "department has", "departments have")} no budget for {year} yet: {string.Join(", ", missing.Select(d => d.Name))}";
        return spent == 0 ? $"{who}. They have not spent anything." : $"{who}. {(missing.Count == 1 ? "It" : "Together they")} already spent {Say.Money(spent)}.";
    }

    private static BriefingFact DepartmentFact(string id, FinanceDepartment d, int year, int yearGone)
    {
        var level = Level(d, yearGone);
        var budget = d.Budget ?? 0;
        var used = budget == 0 ? $"{d.Name} has a {year} budget of 0 and spent {Say.Money(d.Spent)}" : $"{d.Name} has used {Used(d)}% of its {year} budget: {Say.Money(d.Spent)} of {Say.Money(budget)}";
        return level switch
        {
            BriefingLevel.Urgent => new(id, level, $"{used}. Nothing is left, and {yearGone}% of the year has passed.", $"Move budget to {d.Name} or stop its new spending", [StepKey.Of(StepKey.OverBudget, d.Id)]),
            BriefingLevel.Watch => new(id, level, $"{used}, faster than the calendar: {yearGone}% of the year has passed and {Say.Money(budget - d.Spent)} is left.", $"Check what {d.Name} still plans to spend this year", [StepKey.Of(StepKey.FastSpending, d.Id)]),
            BriefingLevel.Info => new(id, level, $"{d.Name} has a {year} budget of {Say.Money(budget)} and no recorded spending yet, while {yearGone}% of the year has passed."),
            _ => new(id, level, $"{used}, in line with the calendar: {yearGone}% of the year has passed and {Say.Money(budget - d.Spent)} is left."),
        };
    }
}
