using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;

namespace RoadNa.Web.Services.Finance;

/// <summary>A department's money for a year. Remaining is worked out, never stored.</summary>
public sealed record DepartmentMoney(int DepartmentId, string Name, int Year, decimal Budget, decimal Spent)
{
    public decimal Remaining => Budget - Spent;
}

/// <summary>Volunteer hours of a city in a year and what they would have cost at the city's hourly crew rate.</summary>
public sealed record VolunteerHelp(decimal Hours, decimal Value);

/// <summary>One department on the Finance page: budget, spent so far and how many reports it fixed this year.</summary>
public sealed record FinanceDepartment(int Id, string Name, decimal Budget, decimal Spent, int Fixed);
/// <summary>One repair and what it cost in total.</summary>
public sealed record FinanceRepair(int WorkOrderId, string Reference, string Title, int DepartmentId, string Area, decimal Cost, string Closed, int Days);
/// <summary>Help from volunteers on one job, valued at the city's hourly crew rate.</summary>
public sealed record FinanceHelp(string Title, string Kind, int People, decimal Hours, decimal Value);
public sealed record DepartmentChoice(int Id, string Name);
/// <summary>Everything the Finance page shows for a year: months so far, departments, the dearest repairs, and volunteer help.</summary>
public sealed record FinanceOverview(
    int Year, int MonthsSoFar, IReadOnlyList<decimal> Monthly, IReadOnlyList<FinanceDepartment> Departments,
    IReadOnlyList<FinanceRepair> Repairs, IReadOnlyList<FinanceHelp> Help, int NewOffers, IReadOnlyList<DepartmentChoice> AllDepartments);

/// <summary>What repairs cost, each department's budget, and the manager moving money between departments.</summary>
public interface IFinanceService
{
    Task<Result> RecordCostAsync(int workOrderId, int personId, string kind, decimal amount, string? note);
    Task<Result> SetBudgetAsync(int managerId, int departmentId, int year, decimal amount);
    Task<Result> TransferAsync(int managerId, int fromDepartmentId, int toDepartmentId, int year, decimal amount, string reason);
    Task<DepartmentMoney?> GetDepartmentMoneyAsync(int departmentId, int year);
    /// <summary>Every department of the signed-in city that has a budget for the year.</summary>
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

    public async Task<Result> RecordCostAsync(int workOrderId, int personId, string kind, decimal amount, string? note)
    {
        var order = await workOrders.FindAsync(workOrderId);
        var person = await users.FindAsync(personId);
        var team = order is null ? null : await teams.FindAsync(order.TeamId);
        var report = order is null ? null : await reports.FindAsync(order.ReportId);
        if (order is null || person is null || team is null || report is null) return Result.Fail("Job not found.");

        // The crew's supervisor writes the cost down; the city manager may too.
        var allowed = team.SupervisorId == personId || CityManagers.Manages(person, report.MunicipalityId);
        if (!allowed) return Result.Fail("Only the supervisor of the crew or the city manager can record a cost.");
        if (!Statuses.WorkCostKind.All.Contains(kind)) return Result.Fail("A cost is labour, materials or equipment.");
        if (amount <= 0 || amount > MaxAmount) return Result.Fail("The amount must be more than 0.");
        if (note is { Length: > 200 }) return Result.Fail("The note is too long (up to 200 characters).");

        costs.Add(new WorkCost { WorkOrderId = workOrderId, Kind = kind, Amount = decimal.Round(amount, 2), Note = note?.Trim(), RecordedById = personId, RecordedAt = clock.GetUtcNow().UtcDateTime });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> SetBudgetAsync(int managerId, int departmentId, int year, decimal amount)
    {
        var (department, error) = await ManagerDepartmentAsync(managerId, departmentId);
        if (department is null) return Result.Fail(error);
        if (year < 2000 || year > clock.GetUtcNow().Year + 1) return Result.Fail("Choose this year or next year.");
        if (amount < 0 || amount > MaxAmount) return Result.Fail("The budget must be between 0 and 100,000,000.");

        var budget = await budgets.FindAsync(departmentId, (short)year);
        if (budget is null) budgets.Add(new Budget { DepartmentId = departmentId, Year = (short)year, Amount = decimal.Round(amount, 2) });
        else budget.Amount = decimal.Round(amount, 2);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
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

        var source = await figures.GetDepartmentMoneyAsync(fromDepartmentId, year);
        if (source is null) return Result.Fail($"{from.Name} has no budget for {year}.");
        if (await figures.GetDepartmentMoneyAsync(toDepartmentId, year) is null) return Result.Fail($"{to.Name} has no budget for {year}. Set one first.");
        if (source.Remaining < amount) return Result.Fail($"{from.Name} has only {source.Remaining:N2} left.");

        transfers.Add(new BudgetTransfer
        {
            FromDepartmentId = fromDepartmentId, ToDepartmentId = toDepartmentId, Year = (short)year,
            Amount = decimal.Round(amount, 2), Reason = reason, MovedById = managerId, MovedAt = clock.GetUtcNow().UtcDateTime,
        });
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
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

    private static int MonthsSoFar(int year, DateTime now) => year < now.Year ? 12 : year > now.Year ? 0 : now.Month;

    public async Task<byte[]> ExportAsync(int year, int municipalityId, int personId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var about = new BudgetFileAbout((await municipalities.FindAsync(municipalityId))?.Name ?? "", year, (await users.FindAsync(personId))?.FullName ?? "", now);
        return BudgetWorkbook.Build(about, await figures.ListDepartmentMoneyAsync(year), await figures.ListCostsAsync(municipalityId, year), MonthsSoFar(year, now));
    }

    public async Task<FinanceOverview> GetOverviewAsync(int year, int? municipalityId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var monthsSoFar = MonthsSoFar(year, now);
        var monthly = (await figures.ListMonthlyCostsAsync(year)).Take(monthsSoFar).ToList();
        var fixedBy = await figures.CountFixedByDepartmentAsync(year);
        var money = await figures.ListDepartmentMoneyAsync(year);
        var repairs = await figures.ListRepairCostsAsync(year, 60);

        // Volunteer help is counted for the person's own city; the super admin has none (no city).
        var hourValue = municipalityId is int city ? (await municipalities.FindAsync(city))?.VolunteerHourValue ?? 0m : 0m;
        var help = municipalityId is int c ? await volunteers.ListHelpAsync(c, year) : [];
        var newOffers = municipalityId is int c2 ? await offers.CountAsync(o => o.MunicipalityId == c2 && o.Status == Statuses.VolunteerOfferStatus.New) : 0;

        return new FinanceOverview(year, monthsSoFar, monthly,
            money.Select(m => new FinanceDepartment(m.DepartmentId, m.Name, m.Budget, m.Spent, fixedBy.GetValueOrDefault(m.DepartmentId))).ToList(),
            repairs.Select(r => new FinanceRepair(r.WorkOrderId, r.Reference, r.Title, r.DepartmentId, r.Area ?? "-", r.Cost, r.ClosedAt?.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) ?? "-", r.Days)).ToList(),
            help.Select(h => new FinanceHelp(h.Title, h.Kind, h.People, h.Hours, h.Hours * hourValue)).ToList(),
            newOffers,
            (await departments.ListAsync()).OrderBy(d => d.Name).Select(d => new DepartmentChoice(d.Id, d.Name)).ToList());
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
