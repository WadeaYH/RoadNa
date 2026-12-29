using System.Globalization;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Web.Services.Finance;

/// <summary>One department on the budget page. <see cref="SpentBefore"/> and <see cref="BudgetBefore"/> are of the year before.</summary>
public sealed record BudgetRow(int Id, string Name, decimal? Budget, decimal Spent, MoneyState State, decimal? BudgetBefore = null, decimal SpentBefore = 0)
{
    public string Short => BudgetRules.Short(Name);
    public decimal Left => (Budget ?? 0) - Spent;
    public int Used => BudgetRules.Percent(Spent, Budget ?? 0);
}

public enum NextKind { SetBudgets, MoveMoney, ChangeBudget, SeeSpending, PlanNextYear, AllWell, YearPlanned, YearOver, NoDepartments }
public enum StepMark { Later, Now, Done }
public sealed record YearStep(string Name, string Say, StepMark Mark);
/// <summary>The one thing to do now. <see cref="About"/> is the department it is about, <see cref="From"/> the one that can give money.</summary>
public sealed record NextStep(NextKind Kind, string Title, string Text, IReadOnlyList<YearStep> Steps, BudgetRow? About = null, BudgetRow? From = null);

/// <summary>The top of the budget page: the years to choose, every department of the city, and the next step.</summary>
public sealed record BudgetPlan(int Year, DateOnly Today, IReadOnlyList<int> Years, IReadOnlyList<BudgetRow> Rows, NextStep Next)
{
    public int YearGone => BudgetRules.YearGone(Year, Today);
    public bool IsThisYear => Year == Today.Year;
    private IEnumerable<BudgetRow> Planned => Rows.Where(r => r.Budget is not null);
    public bool HasBudget => Planned.Any();
    public decimal Budget => Planned.Sum(r => r.Budget ?? 0);
    /// <summary>Of every department, with or without a budget.</summary>
    public decimal Spent => Rows.Sum(r => r.Spent);
    /// <summary>Only of departments with a budget: nobody can have something left of nothing.</summary>
    public decimal Left => Planned.Sum(r => r.Left);
    public decimal SpentWithoutBudget => Rows.Where(r => r.Budget is null).Sum(r => r.Spent);
}

public interface IBudgetPlanService
{
    /// <summary>The year that opens when nobody chose one: the year it is in Jordan.</summary>
    int ThisYear { get; }
    Task<BudgetPlan> GetAsync(int year);
}

public sealed class BudgetPlanService(IFigureRepository figures, TimeProvider clock) : IBudgetPlanService
{
    private DateOnly Today => AmmanTime.Today(clock.GetUtcNow().UtcDateTime);
    public int ThisYear => Today.Year;

    public async Task<BudgetPlan> GetAsync(int year)
    {
        var today = Today;
        var years = (await figures.ListMoneyYearsAsync()).Append(today.Year).Append(today.Year + 1).Distinct().Order().ToList();
        if (!years.Contains(year)) year = today.Year;
        var before = (await figures.ListDepartmentMoneyAsync(year - 1)).ToDictionary(m => m.DepartmentId);
        var gone = BudgetRules.YearGone(year, today);
        var rows = (await figures.ListDepartmentMoneyAsync(year))
            .Select(m => new BudgetRow(m.DepartmentId, m.Name, m.Budget, m.Spent, BudgetRules.State(m.Budget, m.Spent, gone), before.GetValueOrDefault(m.DepartmentId)?.Budget, before.GetValueOrDefault(m.DepartmentId)?.Spent ?? 0))
            .OrderBy(r => r.State).ThenByDescending(r => r.State == MoneyState.Over ? -r.Left : r.State == MoneyState.NoBudget ? r.Spent : r.Used).ThenBy(r => r.Name).ToList();
        // Only asked in December: then an empty next year is the next thing to do.
        var nextPlanned = year != today.Year || today.Month != 12 || (await figures.ListDepartmentMoneyAsync(year + 1)).Any(m => m.Budget is not null);
        return new BudgetPlan(year, today, years, rows, Decide(year, today, rows, nextPlanned));
    }

    /// <summary>The next step by fixed rules, the first one that fits. No AI.</summary>
    public static NextStep Decide(int year, DateOnly today, IReadOnlyList<BudgetRow> rows, bool nextYearPlanned)
    {
        var gone = $"{BudgetRules.YearGone(year, today)}% of the year is gone";
        var missing = rows.Where(r => r.Budget is null).ToList();
        string have = $"{rows.Count - missing.Count} of {rows.Count} {(year < today.Year ? "had" : "have")} a budget";
        IReadOnlyList<YearStep> Steps(string plan, StepMark one, string follow, StepMark two, string fix, StepMark three) =>
            [new("Plan the year", plan, one), new("Follow the spending", follow, two), new("Fix what runs out", fix, three)];

        if (rows.Count == 0)
            return new(NextKind.NoDepartments, "This city has no departments yet.", "Budgets belong to departments. They come when the city is set up.", Steps("No departments yet", StepMark.Now, "Nothing yet", StepMark.Later, "Nothing yet", StepMark.Later));

        // A finished year needs nothing any more. It says how it ended.
        if (year < today.Year)
        {
            var left = rows.Where(r => r.Budget is not null).Sum(r => r.Left);
            var end = missing.Count == rows.Count ? "No department had a budget." : left < 0 ? $"The departments spent {BudgetRules.Jod(-left)} more than their budgets." : $"The departments had {BudgetRules.Jod(left)} left of their budgets.";
            return new(NextKind.YearOver, $"{year} is over.", end, Steps(have, StepMark.Done, "The year is over", StepMark.Done, "Nothing to do now", StepMark.Done));
        }

        // a) Somebody has no budget
        if (missing.Count > 0)
            return new(NextKind.SetBudgets, missing.Count == 1 ? $"{missing[0].Short} has no budget yet." : $"{missing.Count} departments have no budget yet.",
                $"Give every department its money for {year}. Then you see here who spends too fast, before it is too late.",
                Steps(have, StepMark.Now, "Starts when all have one", StepMark.Later, "Nothing yet", StepMark.Later));

        // b) Somebody is over the budget
        if (rows.Where(r => r.State == MoneyState.Over).MinBy(r => r.Left) is { } over)
        {
            var steps = Steps(have, StepMark.Done, gone, StepMark.Done, $"{over.Short} needs money", StepMark.Now);
            var title = $"{over.Short} is {BudgetRules.Jod(-over.Left)} over its budget.";
            return Giver(rows, over) is { } giver
                ? new(NextKind.MoveMoney, title, $"{giver.Short} has the most left: {BudgetRules.Jod(giver.Left)}. Move some of it to {over.Short}.", steps, over, giver)
                : new(NextKind.ChangeBudget, title, $"No other department has {BudgetRules.Jod(-over.Left)} left to give. Change the budget of {over.Short}.", steps, over);
        }

        // c) Somebody spends too fast
        if (rows.Where(r => r.State is MoneyState.TooFast or MoneyState.NothingLeft).MaxBy(r => r.Used) is { } fast)
            return new(NextKind.SeeSpending, fast.Left == 0 ? $"{fast.Short} has nothing left." : $"{fast.Short} spends too fast.",
                $"It used {fast.Used}% of its budget, and {gone}. {(fast.Left == 0 ? "Its next repair goes over the budget." : $"It has {BudgetRules.Jod(fast.Left)} left.")}",
                Steps(have, StepMark.Done, fast.Left == 0 ? $"{fast.Short} spent it all" : $"{fast.Short} is too fast", StepMark.Now, "Nothing to fix yet", StepMark.Later), fast);

        // A planned year that did not start
        if (year > today.Year)
            return new(NextKind.YearPlanned, $"{year} is planned.", "Every department has its budget. There is nothing to do before the year starts.", Steps(have, StepMark.Done, $"Starts on 1 January {year}", StepMark.Later, "Nothing yet", StepMark.Later));

        // d) December, and next year is still empty
        if (!nextYearPlanned)
        {
            var days = new DateOnly(year + 1, 1, 1).DayNumber - today.DayNumber;
            return new(NextKind.PlanNextYear, $"Plan {year + 1} before the year ends.", $"{year} ends {(days == 1 ? "today" : $"in {days.ToString(CultureInfo.InvariantCulture)} days")}. Set the {year + 1} budgets now, so January starts with a plan.",
                Steps($"{year + 1} has no budget yet", StepMark.Now, $"{year} is almost done", StepMark.Done, "Nothing to fix", StepMark.Done));
        }

        // e) Nothing
        return new(NextKind.AllWell, "All departments are going well.", "Nobody is over the budget and nobody spends too fast. There is nothing to do now.", Steps(have, StepMark.Done, gone, StepMark.Now, "Nothing to fix", StepMark.Later));
    }

    /// <summary>The department with the most left, when it has enough for what the other one is missing.</summary>
    public static BudgetRow? Giver(IReadOnlyList<BudgetRow> rows, BudgetRow over) =>
        rows.Where(r => r.Id != over.Id && r.Budget is not null).MaxBy(r => r.Left) is { } most && most.Left >= -over.Left ? most : null;
}
