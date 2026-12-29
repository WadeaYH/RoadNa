using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Finance;

namespace RoadNa.Tests.Services;

/// <summary>The budget as an Excel file: the sheets add up to each other and to the page, and nothing of another city or year is in it.</summary>
public class BudgetExcelTests : ServiceTest
{
    private const int Year = 2098;
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private sealed record Cell(string Text, string? Type, string? Style);
    private enum Sheet { Departments = 1, Months, Repairs, Each, About }

    private static List<Dictionary<string, Cell>> Read(byte[] file, Sheet sheet)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var stream = zip.GetEntry($"xl/worksheets/sheet{(int)sheet}.xml")!.Open();
        return XDocument.Load(stream).Descendants(Main + "row").Select(row => row.Elements(Main + "c").ToDictionary(
            c => ((string)c.Attribute("r")!).TrimEnd("0123456789".ToCharArray()),
            c => new Cell(string.Concat(c.Descendants().Where(e => !e.HasElements).Select(e => e.Value)), (string?)c.Attribute("t"), (string?)c.Attribute("s")))).ToList();
    }

    private static decimal Money(Cell cell) { Assert.Null(cell.Type); return decimal.Parse(cell.Text, NumberStyles.Float, CultureInfo.InvariantCulture); }
    private static decimal Sum(IEnumerable<Dictionary<string, Cell>> rows, string column) => rows.Sum(r => Money(r[column]));
    private Task<byte[]> FileAsync(World w, int year = Year) => SignedIn(w.Manager).GetRequiredService<IFinanceService>().ExportAsync(year, w.City.Id, w.Manager.Id);
    private async Task CostAsync(World w, int orderId, decimal amount, string? note = null, string kind = Statuses.WorkCostKind.Materials) =>
        Assert.True((await Get<IFinanceService>().RecordCostAsync(orderId, w.Supervisor.Id, kind, amount, note)).Succeeded);

    [Fact]
    public async Task Each_cost_adds_up_to_Repairs_and_Repairs_to_the_spent_money_of_its_department()
    {
        var w = await SetUpWorldAsync();
        await Get<IFinanceService>().SetBudgetAsync(w.Manager.Id, w.Department.Id, Year, 10_000m);
        var (_, first) = await AssignedJobAsync(w);
        var (_, second) = await AssignedJobAsync(w, 32.6m, "Broken kerb");
        await CostAsync(w, first, 250.55m); await CostAsync(w, first, 120.10m, kind: Statuses.WorkCostKind.Labour); await CostAsync(w, second, 99.35m);

        var file = await FileAsync(w);
        var each = Read(file, Sheet.Each).Skip(1).ToList(); var repairs = Read(file, Sheet.Repairs).Skip(1).ToList(); var departments = Read(file, Sheet.Departments).Skip(1).ToList();
        var page = (await SignedIn(w.Manager).GetRequiredService<IFinanceService>().GetDepartmentMoneyAsync(w.Department.Id, Year))!;

        Assert.Equal((3, 2), (each.Count, repairs.Count));
        foreach (var repair in repairs) Assert.Equal(Money(repair["H"]), Sum(each.Where(c => c["A"].Text == repair["A"].Text && c["D"].Text == repair["E"].Text), "F"));
        foreach (var d in departments) Assert.Equal(Money(d["C"]), Sum(repairs.Where(r => r["D"].Text == d["A"].Text), "H"));
        var mine = Assert.Single(departments);
        Assert.Equal((w.Department.Name, page.Budget, page.Spent, page.Remaining), (mine["A"].Text, Money(mine["B"]), Money(mine["C"]), Money(mine["D"])));
        Assert.Equal(470.00m, page.Spent);
        Assert.Equal(470.00m, Sum(Read(file, Sheet.Months).Skip(1), "B"));
        Assert.DoesNotContain(repairs, r => r["B"].Text == BudgetWorkbook.NoRepair);
        Assert.All(each, r => Assert.Equal(w.Supervisor.FullName, r["H"].Text));
    }

    [Fact]
    public async Task The_view_the_page_and_the_file_agree_after_a_correction_and_after_a_cancel()
    {
        var w = await SetUpWorldAsync();
        await Get<IFinanceService>().SetBudgetAsync(w.Manager.Id, w.Department.Id, Year, 10_000m);
        var (_, order) = await AssignedJobAsync(w);
        await CostAsync(w, order, 220m); await CostAsync(w, order, 60m); await CostAsync(w, order, 15.50m);
        var ids = Fresh().WorkCosts.Where(c => c.WorkOrderId == order).OrderBy(c => c.Id).Select(c => c.Id).ToList();

        async Task AgreeAsync(decimal sum)
        {
            var finance = SignedIn(w.Manager).GetRequiredService<IFinanceService>();
            var file = await FileAsync(w);
            var page = await finance.GetOverviewAsync(Year, w.City.Id);
            Assert.Equal(sum, Fresh().DepartmentMoney.Single(m => m.DepartmentId == w.Department.Id && m.Year == Year).Spent);   // the view in the database
            Assert.Equal((sum, sum, sum), (page.Departments.Single().Spent, page.Monthly.Sum(), page.Repairs.Sum(r => r.Cost)));
            Assert.Equal(sum, Money(Assert.Single(Read(file, Sheet.Departments).Skip(1))["C"]));
            Assert.Equal(sum, Sum(Read(file, Sheet.Months).Skip(1), "B"));
            Assert.Equal(sum, Sum(Read(file, Sheet.Repairs).Skip(1), "H"));
            Assert.Equal(sum, Sum(Read(file, Sheet.Each).Skip(1).Where(r => r.TryGetValue("F", out var c) && c.Text != ""), "F"));
            Assert.Equal(sum, (await finance.GetJobCostsAsync(order, w.Manager.Id))!.Total);
        }
        await AgreeAsync(295.50m);

        Assert.True((await Get<IFinanceService>().CorrectCostAsync(ids[0], w.Manager.Id, "Typed 220, it was 202", new CostInput(Statuses.WorkCostKind.Materials, 202m, null))).Succeeded);
        await AgreeAsync(277.50m);
        Assert.True((await Get<IFinanceService>().CorrectCostAsync(ids[1], w.Supervisor.Id, "Wrong job", null)).Succeeded);
        await AgreeAsync(217.50m);

        var rows = Read(await FileAsync(w), Sheet.Each).Skip(1).ToList();
        Assert.Equal(["Cancelled", "Corrected", "Counts", "Counts"], rows.Select(r => r["J"].Text).Order());
        var old = rows.Single(r => r["J"].Text == "Corrected");
        Assert.Equal((220m, w.Manager.FullName, "Typed 220, it was 202"), (Money(old["K"]), old["L"].Text, old["N"].Text));
    }

    [Fact]
    public async Task A_cost_that_belongs_to_no_repair_of_the_city_is_one_row_and_not_a_difference()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        await Get<IFinanceService>().SetBudgetAsync(w.Manager.Id, w.Department.Id, Year, 10_000m);
        var (_, kept) = await AssignedJobAsync(w);
        var (lost, order) = await AssignedJobAsync(w, 32.6m, "Moved away");
        await CostAsync(w, kept, 100m); await CostAsync(w, order, 40m);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == lost).MunicipalityId = other.City.Id);   // the page still counts the 40 for the crew's department

        var file = await FileAsync(w);
        foreach (var (sheet, name, money) in new[] { (Sheet.Repairs, "B", "H"), (Sheet.Each, "B", "F"), (Sheet.Months, "A", "B") })
        {
            var rows = Read(file, sheet).Skip(1).ToList();
            Assert.Equal(40m, Money(Assert.Single(rows, r => r[name].Text == BudgetWorkbook.NoRepair)[money]));
            Assert.Equal(140m, Sum(rows, money));
        }
        Assert.Equal(140m, Money(Assert.Single(Read(file, Sheet.Departments).Skip(1))["C"]));
        Assert.DoesNotContain("Moved away", string.Concat(Read(file, Sheet.Each).SelectMany(r => r.Values).Select(c => c.Text)));
    }

    [Fact]
    public async Task A_note_stays_text_and_a_date_is_a_real_date_in_Jordan_time()
    {
        var w = await SetUpWorldAsync();
        var (_, order) = await AssignedJobAsync(w);
        string[] notes = ["=1+1", "+962 7", "-5 bags", "@SUM(A1)"];
        foreach (var note in notes) await CostAsync(w, order, 1m, note);

        var file = await FileAsync(w);
        var each = Read(file, Sheet.Each).Skip(1).ToList();
        Assert.Equal(notes, each.Select(r => r["G"].Text));
        Assert.All(each, r => Assert.NotNull(r["G"].Type));                 // a text cell
        Assert.All(each, r => Assert.Equal((null, "2"), (r["I"].Type, r["I"].Style)));
        var written = DateTime.FromOADate(double.Parse(each[0]["I"].Text, CultureInfo.InvariantCulture));
        Assert.InRange((written - AmmanTime.ToLocal(Clock.GetUtcNow().UtcDateTime)).Duration(), TimeSpan.Zero, TimeSpan.FromMinutes(1));
        using var zip = new ZipArchive(new MemoryStream(file));
        foreach (var part in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/")))
        {
            using var stream = part.Open();
            Assert.Empty(XDocument.Load(stream).Descendants(Main + "f"));
        }
        Assert.Equal("No budget yet", Assert.Single(Read(file, Sheet.Departments).Skip(1))["B"].Text);   // spent money without a budget is not hidden
    }

    [Fact]
    public async Task A_year_without_costs_still_gives_a_file()
    {
        var w = await SetUpWorldAsync();
        var file = await FileAsync(w, 2097);

        Assert.Equal((w.Department.Name, "No budget yet"), (Read(file, Sheet.Departments)[1]["A"].Text, Read(file, Sheet.Departments)[1]["B"].Text));   // every department, always
        foreach (var sheet in new[] { Sheet.Months, Sheet.Repairs, Sheet.Each })
        {
            var rows = Read(file, sheet);
            Assert.Equal(2, rows.Count);
            Assert.True(rows[0].Count > 1);
            Assert.Equal(BudgetWorkbook.NoCosts, rows[1]["A"].Text);
        }
        var about = Read(file, Sheet.About).ToDictionary(r => r["A"].Text, r => r["B"].Text);
        Assert.Equal((w.City.Name, "2097", w.Manager.FullName), (about["City"], about["Year"], about["Made by"]));
        Assert.True(about.ContainsKey("Made on (Jordan time)"));
    }

    [Fact]
    public async Task Another_city_and_another_year_are_never_in_the_file()
    {
        var home = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var (_, mine) = await AssignedJobAsync(home);
        var (_, theirs) = await AssignedJobAsync(other, title: "Theirs");
        await CostAsync(home, mine, 10m); await CostAsync(other, theirs, 500m, "Secret note");
        await ChangeAsync(db => db.WorkCosts.Add(new WorkCost { WorkOrderId = mine, Kind = "labour", Amount = 7m, RecordedById = home.Supervisor.Id, RecordedAt = new DateTime(2097, 12, 1, 0, 0, 0, DateTimeKind.Utc) }));
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        // The super admin works in one city at a time, and the file is of that city only.
        foreach (var file in new[] { await FileAsync(home), await SignedInTo(admin, home.City.Id).GetRequiredService<IFinanceService>().ExportAsync(Year, home.City.Id, admin.Id) })
        {
            Assert.Equal(10m, Sum(Read(file, Sheet.Each).Skip(1), "F"));
            Assert.DoesNotContain("Secret note", string.Concat(Read(file, Sheet.Each).SelectMany(r => r.Values).Select(c => c.Text)));
        }
        // Asking for a city that is not yours gives nothing of it.
        var asked = await SignedIn(home.Manager).GetRequiredService<IFinanceService>().ExportAsync(Year, other.City.Id, home.Manager.Id);
        Assert.Equal(BudgetWorkbook.NoCosts, Read(asked, Sheet.Each)[1]["A"].Text);
    }

    [Fact]
    public void Only_a_manager_and_the_super_admin_get_the_file()
    {
        var rule = typeof(FinanceController).GetCustomAttribute<AllowRolesAttribute>()!;
        Assert.Equal([Statuses.AppUserRole.Admin, Statuses.AppUserRole.Manager], rule.Roles!.Split(',', StringSplitOptions.TrimEntries).Order());
        Assert.Null(typeof(FinanceController).GetMethod(nameof(FinanceController.Export))!.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>());
    }
}
