using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Export;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>The archive as an Excel file: what is in it, what never is, and that a title can never run as a formula.</summary>
public class ArchiveExcelTests : ServiceTest
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private sealed record Cell(string Text, string? Type, string? Style);

    /// <summary>Reads a sheet back: every row as its cells by column letter.</summary>
    private static List<Dictionary<string, Cell>> Read(byte[] file, int sheet = 1)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var stream = zip.GetEntry($"xl/worksheets/sheet{sheet}.xml")!.Open();
        return XDocument.Load(stream).Descendants(Main + "row").Select(row => row.Elements(Main + "c").ToDictionary(
            c => ((string)c.Attribute("r")!).TrimEnd("0123456789".ToCharArray()),
            c => new Cell(string.Concat(c.Descendants().Where(e => !e.HasElements).Select(e => e.Value)), (string?)c.Attribute("t"), (string?)c.Attribute("s")))).ToList();
    }

    private static DateTime When(Cell cell) => DateTime.FromOADate(double.Parse(cell.Text, CultureInfo.InvariantCulture));

    private Task CloseAsync(int reportId, string stage = Statuses.ReportStage.Closed) => ChangeAsync(db => db.Reports.Single(r => r.Id == reportId).Stage = stage);

    [Fact]
    public async Task Every_closed_report_is_a_row_with_real_dates_in_Jordan_time_and_nobodys_name()
    {
        var w = await SetUpWorldAsync();
        var (id, _) = await AssignedJobAsync(w, title: "حفرة عميقة في شارع النزهة");
        await CloseAsync(id);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == id).Description = "Call me on 0791234567");

        var file = await Get<IOverviewService>().ExportArchiveAsync(new ArchiveFilter());
        var rows = Read(file);

        Assert.Equal(["Number", "Report", "Kind", "Area", "How it ended", "Priority", "Department", "Crew", "Reported (Jordan time)", "Closed (Jordan time)", "Hours open", "Rating out of 5"],
            rows[0].Values.Select(c => c.Text));
        var row = Assert.Single(rows.Skip(1), r => r["B"].Text == "حفرة عميقة في شارع النزهة");
        Assert.Equal(("Fixed", w.Team.Name, w.Department.Name), (row["E"].Text, row["H"].Text, row["G"].Text));
        // A number with the date style, not a word: Excel sorts and filters it as a date.
        Assert.Equal((null, "2"), (row["I"].Type, row["I"].Style));
        Assert.InRange((When(row["I"]) - AmmanTime.ToLocal(Clock.GetUtcNow().UtcDateTime)).Duration(), TimeSpan.Zero, TimeSpan.FromMinutes(1));

        var everything = string.Join("\n", Read(file).Concat(Read(file, 2)).SelectMany(r => r.Values).Select(c => c.Text));
        foreach (var secret in new[] { w.Resident.FullName, w.Resident.Email!, "0791234567" }) Assert.DoesNotContain(secret, everything);
    }

    [Fact]
    public async Task The_file_follows_the_filters_and_holds_more_than_one_page()
    {
        var w = await SetUpWorldAsync();
        for (var i = 0; i < Paging.Cards + 2; i++) await CloseAsync((await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime)).Id);
        await CloseAsync((await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime)).Id, Statuses.ReportStage.Withdrawn);
        var overview = Get<IOverviewService>();

        Assert.Equal(Paging.Cards + 3, Read(await overview.ExportArchiveAsync(new ArchiveFilter(CityId: w.City.Id))).Count - 1);
        var withdrawn = await overview.ExportArchiveAsync(new ArchiveFilter(Outcome: "withdrawn", CityId: w.City.Id));
        Assert.Equal("Withdrawn", Assert.Single(Read(withdrawn).Skip(1))["E"].Text);
        Assert.Contains(Read(withdrawn, 2), r => r["A"].Text == "How it ended" && r["B"].Text == "Withdrawn");
        var sent = await overview.ExportArchiveAsync(new ArchiveFilter(Outcome: "withdrawn", CityId: w.City.Id, SentIn: new DateOnly(2098, 2, 1)));
        Assert.Empty(Read(sent).Skip(1));
        Assert.Contains(Read(sent, 2), r => r["A"].Text == "Sent in" && r["B"].Text == "February 2098");
    }

    [Theory]
    [InlineData(Statuses.ReportStage.Closed, "fixed", "Fixed")]
    [InlineData(Statuses.ReportStage.Rejected, "rejected", "Rejected")]
    [InlineData(Statuses.ReportStage.Merged, "merged", "Same as another")]
    [InlineData(Statuses.ReportStage.Withdrawn, "withdrawn", "Withdrawn")]
    public async Task The_list_and_the_file_say_the_same_words_for_how_it_ended(string stage, string outcome, string words)
    {
        var w = await SetUpWorldAsync();
        await CloseAsync((await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Clock.GetUtcNow().UtcDateTime)).Id, stage);
        var overview = Get<IOverviewService>();
        var filter = new ArchiveFilter(Outcome: outcome, CityId: w.City.Id);

        Assert.Equal(words, new ArchiveLine(Assert.Single((await overview.PageArchiveAsync(filter, 1)).Items)).OutcomeLabel);
        var file = await overview.ExportArchiveAsync(filter);
        Assert.Equal(words, Assert.Single(Read(file).Skip(1))["E"].Text);
        Assert.Contains(Read(file, 2), r => r["A"].Text == "How it ended" && r["B"].Text == words);
    }

    [Fact]
    public async Task A_city_never_gets_the_reports_of_another_city()
    {
        var home = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var (id, _) = await AssignedJobAsync(home);
        await CloseAsync(id);

        Assert.Single(Read(await SignedIn(home.Manager).GetRequiredService<IOverviewService>().ExportArchiveAsync(new ArchiveFilter())).Skip(1));
        Assert.Empty(Read(await SignedIn(other.Manager).GetRequiredService<IOverviewService>().ExportArchiveAsync(new ArchiveFilter())).Skip(1));
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://bad.example\",\"Open\")")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    [InlineData("  =1+1")]
    public void Text_that_looks_like_a_formula_stays_text(string text)
    {
        var file = ExcelFile.Write(new ExcelSheet("Test", [new("Title", 10)], [[text]]));

        Assert.Equal(new Cell(text, "inlineStr", "3"), Read(file)[1]["A"]);
        using var zip = new ZipArchive(new MemoryStream(file));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        Assert.DoesNotContain("<f", reader.ReadToEnd());
    }

    [Fact]
    public void Letters_that_XML_refuses_are_left_out_and_the_rest_is_kept()
    {
        var file = ExcelFile.Write(new ExcelSheet("Test", [new("Title", 10)], [["a\u0001b\uD83D <c> & \"d\" 🚧 _x0041_", 4, 2.5, null, new DateTime(2026, 12, 25, 18, 0, 0)]]));

        var row = Read(file)[1];
        Assert.Equal("ab <c> & \"d\" 🚧 _x005F_x0041_", row["A"].Text);
        Assert.Equal(("4", "2.5"), (row["B"].Text, row["C"].Text));
        Assert.False(row.ContainsKey("D"));
        Assert.Equal(new DateTime(2026, 12, 25, 18, 0, 0), When(row["E"]));
    }

    [Fact]
    public void With_too_many_reports_the_file_says_what_is_missing()
    {
        var row = new ArchiveRow(1, "RN-1", "Pothole", "Roads", null, Statuses.ReportStage.Closed, "high", null, Clock.GetUtcNow().UtcDateTime, null, null, null, null, null, 0, 0);
        var file = ArchiveWorkbook.Build(new Paged<ArchiveRow>([row], ArchiveWorkbook.MaxRows + 2_345, 1, ArchiveWorkbook.MaxRows), new ArchiveFilter(), Clock.GetUtcNow().UtcDateTime);

        Assert.Contains(Read(file, 2), r => r["A"].Text == "Not in this file" && r["B"].Text.StartsWith("12,344 older reports"));
    }
}
