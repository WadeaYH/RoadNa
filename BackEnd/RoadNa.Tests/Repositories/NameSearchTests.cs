using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

/// <summary>Every list finds names as the dropdowns do: with or without "Al" and dashes, and with one form of alef.</summary>
public class NameSearchTests : RepositoryTest
{
    private sealed record Named(Municipality City, AppUser Resident, Report Report, Team Team, WorkOrder Order);

    private async Task<Named> SetUpAsync(string title = "Broken kerb", string areaName = "Al-Husn")
    {
        var city = await AddCityAsync("NS");
        var resident = await AddUserAsync(city);
        var supervisor = await AddUserAsync(city, Statuses.AppUserRole.Supervisor);
        var leader = await AddUserAsync(city, Statuses.AppUserRole.TeamLeader);
        var department = await AddDepartmentAsync(city);
        var team = await AddTeamAsync(department, leader, supervisor, "Al-Nuzha crew");
        var report = await AddReportAsync(city, resident, await AddCategoryAsync());
        await using (var db = As())
        {
            var area = new Area { MunicipalityId = city.Id, Name = areaName };
            db.Areas.Add(area);
            await db.SaveChangesAsync();
            var saved = db.Reports.Single(r => r.Id == report.Id);
            saved.Title = title;
            saved.AreaId = area.Id;
            await db.SaveChangesAsync();
        }
        var order = await AddWorkOrderAsync(report, team, supervisor, Statuses.WorkOrderStatus.Checking);
        return new Named(city, resident, report, team, order);
    }

    [Theory]
    [InlineData("husn")]
    [InlineData("al husn")]
    [InlineData("alhusn")]
    [InlineData("AL-HUSN")]
    [InlineData("kerb husn")]   // words of two names
    public async Task Every_report_list_finds_the_area_however_it_is_written(string words)
    {
        var x = await SetUpAsync();
        await using var db = AsCity(x.City.Id);

        Assert.Single((await new ReportRepository(db).PageQueueAsync(Statuses.ReportStage.Review, null, words, 1, 20)).Items);
        Assert.Equal(1, (await new ReportRepository(db).CountForReporterAsync(x.Resident.Id, words)).Values.Sum());
        Assert.Single((await new PublicRepository(db).PageReportsAsync(x.City.Id, DateTime.UtcNow.AddDays(-30), new MapFilter(Words: words.Split(' ')), 1, 20)).Items);
        Assert.Single((await new OverviewRepository(db).PageOpenOrdersAsync(words, null, DateTime.UtcNow, 1, 20)).Items);
        Assert.Single(await new SearchRepository(db).ReportsAsync(words, 5));
    }

    [Fact]
    public async Task The_number_is_still_found_as_typed_and_other_words_find_nothing()
    {
        var x = await SetUpAsync();
        await using var db = AsCity(x.City.Id);
        var reports = new ReportRepository(db);

        Assert.Single((await reports.PageQueueAsync(Statuses.ReportStage.Review, null, x.Report.Reference, 1, 20)).Items);
        Assert.Empty((await reports.PageQueueAsync(Statuses.ReportStage.Review, null, "husn market", 1, 20)).Items);
        Assert.Empty((await reports.PageQueueAsync(Statuses.ReportStage.Review, null, "RN-1980-0001", 1, 20)).Items);
    }

    [Fact]
    public async Task The_archive_the_check_list_and_the_people_find_names_the_same_way()
    {
        var x = await SetUpAsync();
        await using (var db = As())
        {
            db.Users.Single(u => u.Id == x.Resident.Id).FullName = "Someone else";
            db.Users.Single(u => u.Id == x.Team.LeaderId).FullName = "Sami Al-Zoubi";
            await db.SaveChangesAsync();
        }
        await using var city = AsCity(x.City.Id);

        var jobs = new WorkOrderRepository(city);
        Assert.Single((await jobs.PageForCheckAsync(null, Statuses.WorkOrderStatus.Checking, "kerb", 1, 20)).Items);
        var people = new StaffRepository(city);
        Assert.Contains((await people.PagePeopleAsync("zoubi", null, 1, 20)).Items, u => u.Id == x.Team.LeaderId);
        Assert.Contains((await people.PagePeopleAsync("alzoubi", null, 1, 20)).Items, u => u.Id == x.Team.LeaderId);
        Assert.Contains((await people.PagePeopleAsync("nuzha crew", null, 1, 20)).Items, u => u.Id == x.Team.LeaderId);
        Assert.Single(await new SearchRepository(city).CrewsAsync("alnuzha", 5));

        await using (var db = As())
        {
            db.Reports.Single(r => r.Id == x.Report.Id).Stage = Statuses.ReportStage.Closed;
            await db.SaveChangesAsync();
        }
        await using var after = AsCity(x.City.Id);
        var archive = new OverviewRepository(after);
        Assert.Single((await archive.PageArchiveAsync(new ArchiveFilter("alhusn"), 1, 12)).Items);
        Assert.Single((await archive.PageArchiveAsync(new ArchiveFilter("nuzha"), 1, 12)).Items);   // the crew's name
        Assert.Empty((await archive.PageArchiveAsync(new ArchiveFilter("zarqa"), 1, 12)).Items);
    }

    [Theory]
    [InlineData("احياء الاسكان")]
    [InlineData("أحياء الإسكان")]
    [InlineData("الإسكان")]
    public async Task In_Arabic_the_forms_of_alef_are_one_letter(string words)
    {
        var x = await SetUpAsync("حفرة في الطريق", "أحياء الإسكان");
        await using var db = AsCity(x.City.Id);

        Assert.Single((await new ReportRepository(db).PageQueueAsync(Statuses.ReportStage.Review, null, words, 1, 20)).Items);
    }
}
