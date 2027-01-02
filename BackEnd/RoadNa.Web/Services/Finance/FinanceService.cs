using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Finance;

/// <summary>A department's money for a year. Remaining is worked out, never stored. Without a budget both are null: nobody set one yet.</summary>
public sealed record DepartmentMoney(int DepartmentId, string Name, int Year, decimal? Budget, decimal Spent)
{
    public decimal? Remaining => Budget - Spent;
}
/// <summary>What the manager typed for one department in "Set the budgets".</summary>
public sealed record BudgetInput(int DepartmentId, string? Amount);

/// <summary>Volunteer hours of a city in a year and what they would have cost at the city's hourly crew rate.</summary>
public sealed record VolunteerHelp(decimal Hours, decimal Value);

/// <summary>One department on the Finance page: its budget (null while there is none), spent so far, and how many different reports that money was for.</summary>
public sealed record FinanceDepartment(int Id, string Name, decimal? Budget, decimal Spent, int Repairs)
{
    /// <summary>What one repair costs here; null while no cost is written down.</summary>
    public decimal? RepairAverage => Repairs > 0 ? Spent / Repairs : null;
    public string Short => BudgetRules.Short(Name);
}
/// <summary>One repair and what it cost in total.</summary>
public sealed record FinanceRepair(int WorkOrderId, string Reference, string Title, int DepartmentId, string Department, string Area, decimal Cost, string Closed, int Days);
/// <summary>Help from volunteers on one job, valued at the city's hourly crew rate.</summary>
public sealed record FinanceHelp(string Title, string Kind, int People, decimal Hours, decimal Value);
/// <summary>Everything the Finance page shows for a year: months so far, every department, the dearest repairs, and volunteer help.</summary>
public sealed record FinanceOverview(
    int Year, int MonthsSoFar, IReadOnlyList<decimal> Monthly, IReadOnlyList<FinanceDepartment> Departments,
    IReadOnlyList<FinanceRepair> Repairs, IReadOnlyList<FinanceHelp> Help, int NewOffers, int RepairsWithCost)
{
    /// <summary>What one repair costs in the whole city: the money of the year over the different reports with a cost in that year. Never the
    /// reports closed in it, because a repair of December can get its cost in January. Null while no cost is written down.</summary>
    public decimal? RepairAverage => RepairsWithCost > 0 ? Departments.Sum(d => d.Spent) / RepairsWithCost : null;
    /// <summary>The page lists no more repairs than this. The Excel file has them all.</summary>
    public const int MostRepairs = 300;
}

/// <summary>One cost of a job as the costs card shows it. <see cref="VoidedAt"/> is set when it was corrected (<see cref="Replaced"/>) or cancelled.
/// <see cref="CorrectsAmount"/> is set on a line that took the place of another one.</summary>
public sealed record JobCost(int Id, string Kind, decimal Amount, string? Note, string WrittenBy, DateTime At,
    DateTime? VoidedAt, string? VoidedBy, string? VoidReason, bool Replaced, decimal? CorrectsAmount, DateTime? CorrectedAt)
{
    public bool Counts => VoidedAt is null;
}

/// <summary>The costs of one job, oldest first; a corrected line stands right before the line that took its place. Total is null when nothing counts: "no costs" is not "0 JOD".</summary>
public sealed record JobCosts(int OrderId, IReadOnlyList<JobCost> Lines)
{
    public decimal? Total => Lines.Any(l => l.Counts) ? Lines.Where(l => l.Counts).Sum(l => l.Amount) : null;
}

/// <summary>What the person typed for a cost.</summary>
public sealed record CostInput(string Kind, decimal Amount, string? Note);

/// <summary>What repairs cost, each department's budget, and the manager moving money between departments.</summary>
public interface IFinanceService
{
    Task<Result> RecordCostAsync(int workOrderId, int personId, string kind, decimal amount, string? note);
    /// <summary>The costs of a job, or null when they are not for this person: only the crew's supervisor and the city manager see them.</summary>
    Task<JobCosts?> GetJobCostsAsync(int workOrderId, int personId);
    /// <summary>A wrong cost: the line stays and stops counting. With <paramref name="right"/> a new line takes its place, on the same date; without it the cost is cancelled.</summary>
    Task<Result> CorrectCostAsync(int costId, int personId, string? reason, CostInput? right);
    Task<Result> SetBudgetAsync(int managerId, int departmentId, int year, decimal amount);
    /// <summary>The budgets of several departments in one save: all of them, or none when one amount is wrong. An empty amount leaves a department without a budget.</summary>
    Task<Result> SetBudgetsAsync(int managerId, int year, IReadOnlyList<BudgetInput> inputs);
    Task<Result> TransferAsync(int managerId, int fromDepartmentId, int toDepartmentId, int year, decimal amount, string reason);
    Task<DepartmentMoney?> GetDepartmentMoneyAsync(int departmentId, int year);
    /// <summary>Every department of the signed-in city, also the ones without a budget.</summary>
    Task<List<DepartmentMoney>> ListMoneyAsync(int year);
    Task<VolunteerHelp> GetVolunteerHelpAsync(int municipalityId, int year);
    /// <summary>All the figures of the Finance page. <paramref name="municipalityId"/> is the person's city (null for the super admin).</summary>
    Task<FinanceOverview> GetOverviewAsync(int year, int? municipalityId);
    /// <summary>The same year of one city as an Excel file, with every repair and every cost.</summary>
    Task<byte[]> ExportAsync(int year, int municipalityId, int personId);
}

public sealed class FinanceService(
    IFigureRepository figures,
    IVolunteerRepository volunteers,
    IWorkOrderRepository workOrders,
    ITeamRepository teams,
    IReportRepository reports,
    IDepartmentRepository departments,
    IMunicipalityRepository municipalities,
    IRepository<AppUser> users,
    IRepository<WorkCost> costs,
    IRepository<Budget> budgets,
    IRepository<BudgetTransfer> transfers,
    IUnitOfWork unitOfWork,
    IRepository<VolunteerOffer> offers,
    TimeProvider clock) : IFinanceService
{
    private const decimal MaxAmount = 100_000_000m;
    private const string WrongBudget = "The budget must be between 0 and 100,000,000.";
    private const string NotYourCosts = "Only the supervisor of the crew or the city manager can record a cost.";
    public const string CostChanged = "Somebody changed this cost a moment ago. Look at the list again.";

    public async Task<Result> RecordCostAsync(int workOrderId, int personId, string kind, decimal amount, string? note)
    {
        var input = new CostInput(kind, amount, note);
        if (await MayWriteCostsAsync(workOrderId, personId) is not { } allowed) return Result.Fail("Job not found.");
        if (!allowed) return Result.Fail(NotYourCosts);
        if (Problem(input) is { } problem) return Result.Fail(problem);

        costs.Add(NewLine(workOrderId, personId, input, clock.GetUtcNow().UtcDateTime));
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<JobCosts?> GetJobCostsAsync(int workOrderId, int personId)
    {
        if (await MayWriteCostsAsync(workOrderId, personId) is not true) return null;
        var rows = (await costs.ListAsync(c => c.WorkOrderId == workOrderId)).OrderBy(c => c.RecordedAt).ThenBy(c => c.Id).ToList();
        var ids = rows.Select(c => c.RecordedById).Concat(rows.Select(c => c.VoidedById ?? 0)).Distinct().ToList();
        var names = (await users.ListAsync(u => ids.Contains(u.Id))).ToDictionary(u => u.Id, u => u.FullName);
        string Name(int id) => names.GetValueOrDefault(id, "Somebody who left the city");
        var replaced = rows.Where(c => c.ReplacedById is not null).ToDictionary(c => c.ReplacedById!.Value);
        var byId = rows.ToDictionary(c => c.Id);

        // Each chain of corrections is read from its first line to the one that counts.
        var lines = new List<JobCost>();
        foreach (var first in rows.Where(c => !replaced.ContainsKey(c.Id)))
            for (var c = first; c is not null; c = c.ReplacedById is int next ? byId.GetValueOrDefault(next) : null)
                lines.Add(new JobCost(c.Id, c.Kind, c.Amount, c.Note, Name(c.RecordedById), c.RecordedAt,
                    c.VoidedAt, c.VoidedById is int by ? Name(by) : null, c.VoidReason, c.ReplacedById is not null,
                    replaced.GetValueOrDefault(c.Id)?.Amount, replaced.GetValueOrDefault(c.Id)?.VoidedAt));
        return new JobCosts(workOrderId, lines);
    }

    public async Task<Result> CorrectCostAsync(int costId, int personId, string? reason, CostInput? right)
    {
        reason = (reason ?? "").Trim();
        if (reason.Length is < 3 or > 200) return Result.Fail("Write why (3 to 200 letters).");
        if (right is not null && Problem(right) is { } problem) return Result.Fail(problem);
        // Two people at the same line: the second one waits here, and then sees that it changed.
        try { return await unitOfWork.LockedAsync($"cost-{costId}", () => CorrectLockedAsync(costId, personId, reason, right)); }
        catch (BusyException) { return Result.Fail("Somebody is changing this cost. Try again in a moment."); }
    }

    private async Task<Result> CorrectLockedAsync(int costId, int personId, string reason, CostInput? right)
    {
        var line = await costs.FindAsync(costId);
        if (line is null || await MayWriteCostsAsync(line.WorkOrderId, personId) is not { } allowed) return Result.Fail("Cost not found.");
        if (!allowed) return Result.Fail(NotYourCosts);
        if (line.VoidedAt is not null) return Result.Fail(CostChanged);
        if (right is not null && right.Kind == line.Kind && right.Amount == line.Amount && Clean(right.Note) == line.Note) return Result.Fail("Nothing is different. Change the kind, the amount or the note.");

        // The new line keeps the date of the old one, so the months stay right; who corrected it and when stands on the old line.
        (line.VoidedAt, line.VoidedById, line.VoidReason) = (clock.GetUtcNow().UtcDateTime, personId, reason);
        if (right is not null) line.ReplacedBy = NewLine(line.WorkOrderId, personId, right, line.RecordedAt);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    // The crew's supervisor and the city manager. Null when there is no such job in this person's city.
    private async Task<bool?> MayWriteCostsAsync(int workOrderId, int personId)
    {
        var order = await workOrders.FindAsync(workOrderId);
        var person = await users.FindAsync(personId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || person is null || team is null || report is null) return null;
        return team.SupervisorId == personId || CityManagers.Manages(person, report.MunicipalityId);
    }

    private static string? Problem(CostInput cost) =>
        !Statuses.WorkCostKind.All.Contains(cost.Kind) ? "A cost is labour, materials or equipment."
        : cost.Amount <= 0 || cost.Amount > MaxAmount ? "The amount must be more than 0."
        : decimal.Round(cost.Amount, 2) != cost.Amount ? MoneyText.Help
        : Clean(cost.Note) is { Length: > 200 } ? "The note is too long (up to 200 characters)." : null;

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static WorkCost NewLine(int orderId, int personId, CostInput cost, DateTime at) =>
        new() { WorkOrderId = orderId, Kind = cost.Kind, Amount = cost.Amount, Note = Clean(cost.Note), RecordedById = personId, RecordedAt = at };

    public async Task<Result> SetBudgetAsync(int managerId, int departmentId, int year, decimal amount)
    {
        if (amount < 0) return Result.Fail(WrongBudget);
        return await SetBudgetsAsync(managerId, year, [new(departmentId, decimal.Round(amount, 2).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))]);
    }

    public async Task<Result> SetBudgetsAsync(int managerId, int year, IReadOnlyList<BudgetInput> inputs)
    {
        if (year < 2000 || year > ThisYear + 1) return Result.Fail("Choose this year or next year.");
        if (inputs.Select(i => i.DepartmentId).Distinct().Count() != inputs.Count) return Result.Fail("Each department can stand here only once.");

        // Everything is checked before anything is saved.
        var typed = new List<(Department Department, decimal? Amount)>();
        foreach (var input in inputs)
        {
            var (department, error) = await ManagerDepartmentAsync(managerId, input.DepartmentId);
            if (department is null) return Result.Fail(error);
            var name = BudgetRules.Short(department.Name);
            if (string.IsNullOrWhiteSpace(input.Amount)) { typed.Add((department, null)); continue; }
            if (MoneyText.Read(input.Amount) is not { } amount) return Result.Fail($"{name}: {MoneyText.Help}");
            if (amount > MaxAmount) return Result.Fail($"{name}: {WrongBudget}");
            typed.Add((department, amount));
        }
        if (typed.Select(t => t.Department.MunicipalityId).Distinct().Count() > 1) return Result.Fail("Set the budgets of one city at a time.");
        if (typed.All(t => t.Amount is null)) return Result.Fail("Write at least one budget.");

        return await MoneyLockedAsync(typed[0].Department.MunicipalityId, year, async () =>
        {
            var now = (await figures.ListDepartmentMoneyAsync(year)).ToDictionary(m => m.DepartmentId, m => m.Budget);
            if (typed.FirstOrDefault(t => t.Amount is null && now.GetValueOrDefault(t.Department.Id) is not null).Department is { } emptied)
                return Result.Fail($"{BudgetRules.Short(emptied.Name)} has a budget already. Write an amount, or 0.");
            foreach (var (department, amount) in typed)
            {
                if (amount is not { } wanted) continue;
                var budget = await budgets.FindAsync(department.Id, (short)year);
                if (budget is null) { budgets.Add(new Budget { DepartmentId = department.Id, Year = (short)year, Amount = wanted }); continue; }
                // The page shows the budget with the money that was moved in and out. The person changes that number, so the moves are not counted twice.
                var moved = (now.GetValueOrDefault(department.Id) ?? budget.Amount) - budget.Amount;
                budget.Amount = wanted - moved;
            }
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
    }

    // Two people at the budgets of one city: the second one waits, and then reads what the first one saved.
    private async Task<Result> MoneyLockedAsync(int cityId, int year, Func<Task<Result>> work)
    {
        try { return await unitOfWork.LockedAsync($"budget-{cityId}-{year}", work); }
        catch (BusyException) { return Result.Fail("Somebody is changing the budgets. Try again in a moment."); }
    }

    public async Task<Result> TransferAsync(int managerId, int fromDepartmentId, int toDepartmentId, int year, decimal amount, string reason)
    {
        if (fromDepartmentId == toDepartmentId) return Result.Fail("Choose two different departments.");
        var (from, error) = await ManagerDepartmentAsync(managerId, fromDepartmentId);
        if (from is null) return Result.Fail(error);
        var (to, error2) = await ManagerDepartmentAsync(managerId, toDepartmentId);
        if (to is null) return Result.Fail(error2);
        reason = reason.Trim();
        if (amount <= 0 || amount > MaxAmount) return Result.Fail("The amount must be more than 0.");
        if (reason.Length is < 5 or > 300) return Result.Fail("Write the reason (5 to 300 characters).");

        return await MoneyLockedAsync(from.MunicipalityId, year, async () =>
        {
            if ((await figures.GetDepartmentMoneyAsync(fromDepartmentId, year))?.Remaining is not { } left) return Result.Fail($"{from.Name} has no budget for {year}.");
            if ((await figures.GetDepartmentMoneyAsync(toDepartmentId, year))?.Budget is null) return Result.Fail($"{to.Name} has no budget for {year}. Set one first.");
            if (left < amount) return Result.Fail($"{from.Name} has only {Math.Max(0, left):N2} left.");

            transfers.Add(new BudgetTransfer
            {
                FromDepartmentId = fromDepartmentId, ToDepartmentId = toDepartmentId, Year = (short)year,
                Amount = decimal.Round(amount, 2), Reason = reason, MovedById = managerId, MovedAt = clock.GetUtcNow().UtcDateTime,
            });
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
    }

    public async Task<DepartmentMoney?> GetDepartmentMoneyAsync(int departmentId, int year)
    {
        var item = await figures.GetDepartmentMoneyAsync(departmentId, year);
        return item is null ? null : new DepartmentMoney(item.DepartmentId, item.Name, item.Year, item.Budget, item.Spent);
    }

    public async Task<List<DepartmentMoney>> ListMoneyAsync(int year) =>
        (await figures.ListDepartmentMoneyAsync(year)).Select(i => new DepartmentMoney(i.DepartmentId, i.Name, i.Year, i.Budget, i.Spent)).ToList();

    public async Task<VolunteerHelp> GetVolunteerHelpAsync(int municipalityId, int year)
    {
        var city = await municipalities.FindAsync(municipalityId);
        var hours = await volunteers.SumHoursAsync(municipalityId, year);
        return new VolunteerHelp(hours, hours * (city?.VolunteerHourValue ?? 0m));
    }

    // The year and the month it is in Jordan.
    private DateOnly Today => AmmanTime.Today(clock.GetUtcNow().UtcDateTime);
    private int ThisYear => Today.Year;
    private int MonthsSoFar(int year) => year < Today.Year ? 12 : year > Today.Year ? 0 : Today.Month;

    public async Task<byte[]> ExportAsync(int year, int municipalityId, int personId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var about = new BudgetFileAbout((await municipalities.FindAsync(municipalityId))?.Name ?? "", year, (await users.FindAsync(personId))?.FullName ?? "", now);
        // Only departments of the city that was asked for, on top of the filter on the tables.
        var own = (await departments.ListAsync(d => d.MunicipalityId == municipalityId)).Select(d => d.Id).ToHashSet();
        return BudgetWorkbook.Build(about, (await figures.ListDepartmentMoneyAsync(year)).Where(m => own.Contains(m.DepartmentId)).ToList(), await figures.ListCostsAsync(municipalityId, year), MonthsSoFar(year));
    }

    public async Task<FinanceOverview> GetOverviewAsync(int year, int? municipalityId)
    {
        var monthsSoFar = MonthsSoFar(year);
        var monthly = (await figures.ListMonthlyCostsAsync(year)).Take(monthsSoFar).ToList();
        var costed = await figures.ListCostedReportsAsync(year);
        var costedBy = costed.GroupBy(c => c.DepartmentId).ToDictionary(g => g.Key, g => g.Count());
        var money = await figures.ListDepartmentMoneyAsync(year);
        var repairs = await figures.ListRepairCostsAsync(year, FinanceOverview.MostRepairs);

        // Volunteer help is counted for the person's own city; the super admin has none (no city).
        var hourValue = municipalityId is int city ? (await municipalities.FindAsync(city))?.VolunteerHourValue ?? 0m : 0m;
        var help = municipalityId is int c ? await volunteers.ListHelpAsync(c, year) : [];
        var newOffers = municipalityId is int c2 ? await offers.CountAsync(o => o.MunicipalityId == c2 && o.Status == Statuses.VolunteerOfferStatus.New) : 0;

        return new FinanceOverview(year, monthsSoFar, monthly,
            money.Select(m => new FinanceDepartment(m.DepartmentId, m.Name, m.Budget, m.Spent, costedBy.GetValueOrDefault(m.DepartmentId))).ToList(),
            repairs.Select(r => new FinanceRepair(r.WorkOrderId, r.Reference, r.Title, r.DepartmentId, BudgetRules.Short(r.Department), r.Area ?? "-", r.Cost, r.ClosedAt?.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) ?? "-", r.Days)).ToList(),
            help.Select(h => new FinanceHelp(h.Title, h.Kind, h.People, h.Hours, h.Hours * hourValue)).ToList(),
            newOffers, costed.Select(c => c.ReportId).Distinct().Count());   // a report that two departments worked on is one repair
    }

    private async Task<(Department? Department, string Error)> ManagerDepartmentAsync(int managerId, int departmentId)
    {
        var manager = await users.FindAsync(managerId);
        var department = await departments.FindAsync(departmentId);
        if (department is null) return (null, "Department not found.");
        if (!CityManagers.Manages(manager, department.MunicipalityId)) return (null, "Only the manager of this city can change its money.");
        return (department, "");
    }
}
