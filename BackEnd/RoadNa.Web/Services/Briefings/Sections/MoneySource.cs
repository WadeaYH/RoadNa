using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Web.Services.Briefings.Sections;

/// <summary>Finance: each department's spending compared with how much of the year has passed, and the dearest repair.</summary>
public sealed class MoneySource(IFinanceService finance) : IBriefingSource
{
    public string Key => BriefingSections.Money;

    public async Task<BriefingFigures> ReadAsync(int municipalityId, DateTime now)
    {
        var today = AmmanTime.ToLocal(now);
        var money = await finance.GetOverviewAsync(today.Year, municipalityId);
        var departments = money.Departments.Where(d => d.Budget > 0).OrderByDescending(d => d.Spent / d.Budget).ToList();
        if (departments.Count == 0 && money.Repairs.Count == 0) return BriefingFigures.None(BriefingSections.Money);

        var yearGone = Say.Percent(today.DayOfYear, DateTime.IsLeapYear(today.Year) ? 366 : 365);
        var steps = new Dictionary<string, string?>();
        if (departments.Count == 0) steps[StepKey.Of(StepKey.SetBudgets, today.Year)] = null;
        foreach (var (d, level) in departments.Select(d => (d, Level(d, yearGone))))
        {
            if (level == BriefingLevel.Urgent) steps[StepKey.Of(StepKey.OverBudget, d.Id)] = null;
            if (level is BriefingLevel.Urgent or BriefingLevel.Watch) steps[StepKey.Of(StepKey.FastSpending, d.Id)] = null;
        }

        var facts = new List<BriefingFact>();
        if (departments.Count == 0) facts.Add(new("M1", BriefingLevel.Watch, $"No department has a budget for {today.Year}, but repairs already have costs.", $"Set the {today.Year} budget of each department", [StepKey.Of(StepKey.SetBudgets, today.Year)]));
        foreach (var (d, i) in departments.Take(5).Select((d, i) => (d, i + 1))) facts.Add(DepartmentFact($"M{i}", d, today.Year, yearGone));
        if (money.Repairs.MaxBy(r => r.Cost) is { } dearest)
            facts.Add(new("M8", BriefingLevel.Info, $"The most expensive repair of {today.Year} is {dearest.Reference} {Say.Title(dearest.Title)}: {Say.Money(dearest.Cost)}."));
        var hours = money.Help.Sum(h => h.Hours);
        if (hours > 0) facts.Add(new("M9", BriefingLevel.Good, $"Volunteers gave {hours:0.#} hours this year, worth about {Say.Money(money.Help.Sum(h => h.Value))} at the crew rate."));

        decimal budget = departments.Sum(d => d.Budget), spent = departments.Sum(d => d.Spent);
        return new(BriefingSections.Money, facts,
            [new("Spent", Say.Money(spent), Number: spent), new("Left", Say.Money(budget - spent), spent > budget ? BriefingLevel.Urgent : BriefingLevel.Info, Number: budget - spent), new("Year gone", $"{yearGone}%", Number: yearGone)],
            "Share of each budget used",
            departments.Take(5).Select(d => new BriefingBar(d.Name, Math.Min(100, Say.Percent(d.Spent, d.Budget)), $"{Say.Percent(d.Spent, d.Budget)}%", Level(d, yearGone))).ToList())
        { Steps = steps };
    }

    // Spending is judged against the calendar: 80% used in May is a problem, in December it is normal.
    private static string Level(FinanceDepartment d, int yearGone)
    {
        var used = Say.Percent(d.Spent, d.Budget);
        return used >= 100 ? BriefingLevel.Urgent : used > yearGone + 10 ? BriefingLevel.Watch : d.Spent == 0 ? BriefingLevel.Info : BriefingLevel.Good;
    }

    private static BriefingFact DepartmentFact(string id, FinanceDepartment d, int year, int yearGone)
    {
        var level = Level(d, yearGone);
        var used = $"{d.Name} has used {Say.Percent(d.Spent, d.Budget)}% of its {year} budget: {Say.Money(d.Spent)} of {Say.Money(d.Budget)}";
        return level switch
        {
            BriefingLevel.Urgent => new(id, level, $"{used}. Nothing is left, and {yearGone}% of the year has passed.", $"Move budget to {d.Name} or stop its new spending", [StepKey.Of(StepKey.OverBudget, d.Id)]),
            BriefingLevel.Watch => new(id, level, $"{used}, faster than the calendar: {yearGone}% of the year has passed and {Say.Money(d.Budget - d.Spent)} is left.", $"Check what {d.Name} still plans to spend this year", [StepKey.Of(StepKey.FastSpending, d.Id)]),
            BriefingLevel.Info => new(id, level, $"{d.Name} has a {year} budget of {Say.Money(d.Budget)} and no recorded spending yet, while {yearGone}% of the year has passed."),
            _ => new(id, level, $"{used}, in line with the calendar: {yearGone}% of the year has passed and {Say.Money(d.Budget - d.Spent)} is left."),
        };
    }
}
