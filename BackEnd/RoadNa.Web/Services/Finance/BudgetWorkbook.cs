using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Export;

namespace RoadNa.Web.Services.Finance;

/// <summary>Whose budget the file is, for which year, and who made it when.</summary>
public sealed record BudgetFileAbout(string City, int Year, string MadeBy, DateTime MadeAtUtc);

/// <summary>
/// The budget of one city and one year as an Excel file. "Each cost" adds up to "Repairs", and "Repairs" adds up to the money
/// its department spent on the page. A corrected or cancelled cost stands in "Each cost" too, with its amount in a column of its own, so it is in no sum. A cost no repair of this city can be found for is one row of its own, so nothing is ever missing.
/// It has the names of the staff who wrote the costs, and no name of a resident.
/// </summary>
public static class BudgetWorkbook
{
    public const string NoCosts = "No costs yet", NoRepair = "Costs that belong to no repair", LeftCity = "Not in this city any more";

    private static readonly ExcelColumn[] DepartmentColumns = [new("Department", 30), new("Budget (JOD)", 16), new("Spent (JOD)", 16), new("Left (JOD)", 16), new("Used (%)", 11)];
    private static readonly ExcelColumn[] MonthColumns = [new("Month", 32), new("Spent (JOD)", 16)];
    private static readonly ExcelColumn[] RepairColumns =
    [
        new("Number", 16), new("Report", 46), new("Area", 22), new("Department", 26), new("Job", 16), new("Closed (Jordan time)", 24), new("Days until closed", 18), new("Cost (JOD)", 14),
    ];
    private static readonly ExcelColumn[] CostColumns =
    [
        new("Number", 16), new("Report", 46), new("Department", 26), new("Job", 16), new("Kind", 14), new("Cost (JOD)", 14), new("Note", 46), new("Written by", 28), new("Counts from (Jordan time)", 26),
        new("State", 14), new("Does not count (JOD)", 20), new("Corrected or cancelled by", 28), new("On (Jordan time)", 22), new("Why", 46),
    ];

    /// <param name="money">The departments as the page shows them. A department without a budget is not on the page, but its costs are in the file.</param>
    public static byte[] Build(BudgetFileAbout about, IReadOnlyList<DepartmentMoneyItem> money, IReadOnlyList<CostLine> lines, int monthsSoFar)
    {
        var costs = lines.Where(c => c.Counts).ToList();   // every sum below; the others are only shown in "Each cost"
        var spentOnPage = money.ToDictionary(m => m.DepartmentId, m => m.Spent);
        var names = money.Select(m => (m.DepartmentId, m.Name)).Concat(costs.Select(c => (c.DepartmentId, Name: c.Department))).DistinctBy(d => d.DepartmentId).OrderBy(d => d.Name).ToList();
        var written = costs.GroupBy(c => c.DepartmentId).ToDictionary(g => g.Key, g => g.Sum(c => c.Amount));
        // What the page counts for a department and no repair explains.
        var loose = names.Select(d => (d.Name, Amount: spentOnPage.GetValueOrDefault(d.DepartmentId) - written.GetValueOrDefault(d.DepartmentId))).Where(d => d.Amount > 0).ToList();

        var departments = names.Select(d =>
        {
            var spent = Math.Max(spentOnPage.GetValueOrDefault(d.DepartmentId), written.GetValueOrDefault(d.DepartmentId));
            return (IReadOnlyList<object?>)(money.FirstOrDefault(m => m.DepartmentId == d.DepartmentId) is { } m
                ? [d.Name, m.Budget, spent, m.Budget - spent, m.Budget > 0 ? Math.Round((double)(spent / m.Budget) * 100, 1) : null]
                : [d.Name, "No budget yet", spent, null, null]);
        });
        var months = costs.Count == 0 && loose.Count == 0 ? [] : Enumerable.Range(1, monthsSoFar)
            .Select(n => (IReadOnlyList<object?>)[MonthName(n), costs.Where(c => c.WrittenAt.Month == n).Sum(c => c.Amount)])
            .Concat(loose.Count == 0 ? [] : [[NoRepair, loose.Sum(d => d.Amount)]]);
        var repairs = costs.GroupBy(c => c.WorkOrderId).Select(g => (First: g.First(), Cost: g.Sum(c => c.Amount))).OrderByDescending(r => r.Cost).ThenBy(r => r.First.Reference)
            .Select(r => (IReadOnlyList<object?>)
            [
                r.First.Reference, r.First.Report, r.First.Area, r.First.Department, r.First.Job,
                r.First.ClosedAt is DateTime closed ? Local(closed) : null, r.First.ClosedAt is DateTime end ? Math.Max(0, (int)Math.Round((end - r.First.ReportedAt).TotalDays)) : null, r.Cost,
            ])
            .Concat(loose.Select(d => (IReadOnlyList<object?>)[null, NoRepair, null, d.Name, null, null, null, d.Amount]));
        var each = lines.OrderBy(c => c.WrittenAt).ThenBy(c => c.Id)
            .Select(c => (IReadOnlyList<object?>)
            [
                c.Reference, c.Report, c.Department, c.Job, Capital(c.Kind), c.Counts ? c.Amount : null, c.Note, c.WrittenBy ?? LeftCity, Local(c.WrittenAt),
                c.Counts ? "Counts" : CostRules.Word(c.Replaced), c.Counts ? null : c.Amount, c.Counts ? null : c.VoidedBy ?? LeftCity,
                c.VoidedAt is DateTime voided ? Local(voided) : null, c.VoidReason,
            ])
            .Concat(loose.Select(d => (IReadOnlyList<object?>)[null, NoRepair, d.Name, null, null, d.Amount, null, null, null, null, null, null, null, null]));

        return ExcelFile.Write(
            new ExcelSheet("Departments", DepartmentColumns, OrNone(departments)),
            new ExcelSheet("Months", MonthColumns, OrNone(months)),
            new ExcelSheet("Repairs", RepairColumns, OrNone(repairs)),
            new ExcelSheet("Each cost", CostColumns, OrNone(each)),
            new ExcelSheet("About this file", [new("What", 28), new("Value", 60)],
            [
                ["City", about.City], ["Year", about.Year], ["Made on (Jordan time)", Local(about.MadeAtUtc)], ["Made by", about.MadeBy],
                ["Spent in this file (JOD)", costs.Sum(c => c.Amount) + loose.Sum(d => d.Amount)],
                // The database counts in UTC, so a cost written in the first three hours of a month belongs to the month before, here and on the page.
                ["A month starts at", "3:00 am Jordan time, the same as on the page"],
            ]));
    }

    private static List<IReadOnlyList<object?>> OrNone(IEnumerable<IReadOnlyList<object?>> rows) => rows.ToList() is { Count: > 0 } some ? some : [[NoCosts]];

    private static string MonthName(int month) => System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);

    // Whole seconds: Excel shows no more.
    private static DateTime Local(DateTime utc)
    {
        var at = AmmanTime.ToLocal(utc);
        return at.AddTicks(-(at.Ticks % TimeSpan.TicksPerSecond));
    }

    private static string Capital(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
