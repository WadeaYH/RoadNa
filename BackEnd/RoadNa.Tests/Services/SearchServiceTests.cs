using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>
/// The top-bar search: nobody finds another city's rows, each role gets only what it may see, and every link goes
/// to a page that role may open. Each search runs on a database opened as the person searching, so the city filters are on.
/// </summary>
public class SearchServiceTests : ServiceTest
{
    private ISearchService As(AppUser person, int? cityId = null)
    {
        var user = new FakeCurrentUser(cityId ?? person.MunicipalityId, person.Role, person.Id);
        var db = As(user);
        return new SearchService(new SearchRepository(db), new TeamRepository(db), new VehicleRepository(db), user);
    }

    private async Task<Vehicle> GiveVehicleAsync(World w, string plate)
    {
        await using var db = As();
        var vehicle = new Vehicle { DepartmentId = w.Department.Id, Plate = plate, Kind = Statuses.VehicleKind.Patch };
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        (await db.Teams.FindAsync(w.Team.Id))!.VehicleId = vehicle.Id;
        await db.SaveChangesAsync();
        return vehicle;
    }

    private async Task<Report> ReportAsync(World w, string reference, string title, string stage = Statuses.ReportStage.Review)
    {
        var report = await AddReportAsync(w.City, w.Resident, w.Category, stage, reference);
        await using var db = As();
        (await db.Reports.FindAsync(report.Id))!.Title = title;
        await db.SaveChangesAsync();
        return report;
    }

    [Fact]
    public async Task Another_citys_reports_crews_and_plates_are_never_found()
    {
        var here = await SetUpWorldAsync("SA");
        var there = await SetUpWorldAsync("SB");
        await ReportAsync(there, "RN-9999-0001", "Zebra crossing hole");
        await GiveVehicleAsync(there, "88-90001");

        foreach (var person in new[] { here.Reviewer, here.Supervisor, here.Manager, here.Leader, here.Member })
        {
            foreach (var words in new[] { "RN-9999-0001", "Zebra", there.Team.Name, "88-90001" })
            {
                var found = await As(person).FindAsync(words);
                Assert.DoesNotContain(found.Reports, r => r.Detail.Contains("RN-9999-0001"));
                Assert.DoesNotContain(found.Crews, c => c.Title == there.Team.Name);
                Assert.DoesNotContain(found.Vehicles, v => v.Title == "88-90001");
            }
        }
        Assert.Single((await As(there.Manager).FindAsync("RN-9999-0001")).Reports);
    }

    [Fact]
    public async Task Residents_and_guests_find_nothing()
    {
        var w = await SetUpWorldAsync("SC");
        await ReportAsync(w, "RN-9999-0002", "Zebra crossing hole");

        Assert.Equal(SearchResults.None, await As(w.Resident).FindAsync("Zebra"));
        var guest = new FakeCurrentUser(w.City.Id);
        var db = As(guest);
        Assert.Equal(SearchResults.None, await new SearchService(new SearchRepository(db), new TeamRepository(db), new VehicleRepository(db), guest).FindAsync("Zebra"));
    }

    [Fact]
    public async Task A_crew_finds_only_its_own_jobs_and_no_crews_or_plates()
    {
        var w = await SetUpWorldAsync("SD");
        var otherLeader = await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader);
        var other = await AddTeamAsync(w.Department, otherLeader, w.Supervisor, "Other crew");
        await GiveVehicleAsync(w, "77-12345");
        var mine = await ReportAsync(w, "RN-9999-0003", "Zebra near the school", Statuses.ReportStage.Assigned);
        var theirs = await ReportAsync(w, "RN-9999-0004", "Zebra near the park", Statuses.ReportStage.Assigned);
        var order = await AddWorkOrderAsync(mine, w.Team, w.Reviewer, Statuses.WorkOrderStatus.Assigned);
        await AddWorkOrderAsync(theirs, other, w.Reviewer, Statuses.WorkOrderStatus.Assigned);

        foreach (var person in new[] { w.Leader, w.Member })
        {
            var found = await As(person).FindAsync("zebra");
            var hit = Assert.Single(found.Reports);
            Assert.Equal($"/team/task/{order.Id}", hit.Url);
            Assert.Empty(found.Crews);
            Assert.Empty((await As(person).FindAsync("crew")).Crews);
            Assert.Empty((await As(person).FindAsync("77-12345")).Vehicles);
        }
    }

    [Fact]
    public async Task Each_role_is_sent_only_to_a_page_it_may_open()
    {
        var w = await SetUpWorldAsync("SE");
        var otherSupervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        await ReportAsync(w, "RN-9999-0005", "New one");
        var checking = await ReportAsync(w, "RN-9999-0006", "To check", Statuses.ReportStage.Checking);
        await AddWorkOrderAsync(checking, w.Team, w.Reviewer, Statuses.WorkOrderStatus.Checking);
        await ReportAsync(w, "RN-9999-0007", "Done", Statuses.ReportStage.Closed);

        async Task<string?> Link(AppUser person, string reference) => Assert.Single((await As(person).FindAsync(reference)).Reports).Url;

        Assert.Equal("/admin/review-assign?q=RN-9999-0005", await Link(w.Manager, "RN-9999-0005"));
        Assert.Equal("/admin/check-work?q=RN-9999-0006", await Link(w.Supervisor, "RN-9999-0006"));
        Assert.Equal("/admin/check-work?q=RN-9999-0006", await Link(w.Manager, "RN-9999-0006"));
        Assert.Equal("/admin/sla-orders?q=RN-9999-0006", await Link(otherSupervisor, "RN-9999-0006"));
        Assert.Equal("/admin/ops-map?q=RN-9999-0006", await Link(w.Reviewer, "RN-9999-0006"));
        Assert.Equal("/admin/archive?q=RN-9999-0007", await Link(w.Reviewer, "RN-9999-0007"));

        Assert.Equal($"/admin/live-map?crew={w.Team.Id}", Assert.Single((await As(w.Reviewer).FindAsync(w.Team.Name)).Crews).Url);
        Assert.Equal($"/admin/crews/details/{w.Team.Id}", Assert.Single((await As(w.Manager).FindAsync(w.Team.Name)).Crews).Url);
    }

    [Theory]
    [InlineData("66-54321")]
    [InlineData("6654321")]
    [InlineData("66 543")]
    public async Task A_plate_is_found_without_its_spaces_and_dashes(string typed)
    {
        var w = await SetUpWorldAsync("SF");
        await GiveVehicleAsync(w, "66-54321");

        var hit = Assert.Single((await As(w.Manager).FindAsync(typed)).Vehicles);
        Assert.Equal("66-54321", hit.Title);
        Assert.Contains(w.Team.Name, hit.Detail);
    }

    [Fact]
    public async Task A_vehicle_opens_its_own_page_for_people_who_may_see_it()
    {
        var w = await SetUpWorldAsync("SH");
        var parks = await AddDepartmentAsync(w.City);
        var gardener = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        await AddTeamAsync(parks, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), gardener, "Parks crew");
        var vehicle = await GiveVehicleAsync(w, "66-54321");
        await ChangeAsync(db => db.Vehicles.Single(v => v.Id == vehicle.Id).OutOfWorkAt = Clock.GetUtcNow().UtcDateTime);

        async Task<SearchHit> Hit(AppUser person) => Assert.Single((await As(person).FindAsync("66-54321")).Vehicles);

        Assert.Equal($"/admin/vehicles/details/{vehicle.Id}", (await Hit(w.Manager)).Url);
        Assert.Equal($"/admin/vehicles/details/{vehicle.Id}", (await Hit(w.Supervisor)).Url);
        Assert.Equal($"/team/tasks?crew={w.Team.Id}", (await Hit(gardener)).Url);           // another department's vehicle
        Assert.Equal($"/admin/live-map?crew={w.Team.Id}", (await Hit(w.Reviewer)).Url);     // reviewers have no vehicle pages
        Assert.EndsWith("out of work", (await Hit(w.Manager)).Detail);
    }

    [Fact]
    public async Task The_exact_number_comes_first_and_five_is_the_most()
    {
        var w = await SetUpWorldAsync("SG");
        await ReportAsync(w, "RN-9999-1000", "Zebra");
        for (var i = 1; i <= 6; i++) await ReportAsync(w, $"RN-9999-10{i:00}", "Zebra about RN-9999-1000");

        var found = (await As(w.Manager).FindAsync("rn-9999-1000")).Reports;

        Assert.Equal(5, found.Count);
        Assert.StartsWith("RN-9999-1000,", found[0].Detail);
        Assert.Equal(SearchResults.None, await As(w.Manager).FindAsync("z"));
    }
}
