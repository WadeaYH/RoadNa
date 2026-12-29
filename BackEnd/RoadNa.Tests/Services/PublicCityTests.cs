using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Cities;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The city menu of the public pages: one city at a time, never two mixed, and "Use my location".</summary>
public class PublicCityTests : ServiceTest
{
    private sealed record Two(World Irbid, World Zarqa, int IrbidReport, int ZarqaReport, int IrbidFixed, int ZarqaFixed);

    private async Task<Two> TwoCitiesAsync()
    {
        var irbid = await SetUpWorldAsync("TA");
        var zarqa = await SetUpWorldAsync("TB");
        await ChangeAsync(db =>
        {
            db.Municipalities.Single(m => m.Id == irbid.City.Id).Name = "Greater Testirbid Municipality";
            db.Municipalities.Single(m => m.Id == zarqa.City.Id).Name = "Greater Testzarqa Municipality";
        });
        var closes = Clock.GetUtcNow().UtcDateTime.AddDays(5);
        foreach (var w in new[] { irbid, zarqa })
            Assert.True((await Get<IProposalService>().PublishAsync(w.Manager.Id, new NewProposal($"What should {w.City.Code} build first?", null, closes, ["A park", "A bridge"]))).Succeeded);
        return new Two(irbid, zarqa, await OpenAsync(irbid, "Open in Irbid"), await OpenAsync(zarqa, "Open in Zarqa"), await FixedAsync(irbid, "Thanks from Irbid."), await FixedAsync(zarqa, "Thanks from Zarqa."));
    }

    private async Task<int> OpenAsync(World w, string title) =>
        (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "The hole is growing every day.", 32.55m, 35.85m, w.Category.Id))).Value.Id;

    private async Task<int> FixedAsync(World w, string comment)
    {
        var (reportId, orderId) = await AssignedJobAsync(w, title: $"Fixed kerb {w.City.Code}");
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.True((await Get<IReportService>().RateAsync(reportId, w.Resident.Id, 5, comment)).Succeeded);
        return reportId;
    }

    private static CityWish Asked(string city) => new(city);

    // About us counts the cities each time: one open city is named, more are counted, and the ones that are not open yet are "prepared".
    [Fact]
    public async Task About_us_counts_the_cities_of_the_database()
    {
        await ChangeAsync(db => { foreach (var m in db.Municipalities) m.Status = Statuses.MunicipalityStatus.Setup; });
        var before = Fresh().Municipalities.Count();
        var irbid = await SetUpWorldAsync("TA");
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == irbid.City.Id).Name = "Greater Testirbid Municipality");
        string Soon(int n) => n switch { 0 => "", 1 => " One more city is prepared.", _ => $" {PublicText.Word(n)} more cities are prepared." };
        Assert.Equal("Testirbid is the first city on RoadNa." + Soon(before), (await Get<IPublicPageService>().GetAboutAsync()).Today);

        var zarqa = await SetUpWorldAsync("TB");
        Assert.Equal("Two cities are open on RoadNa." + Soon(before), (await Get<IPublicPageService>().GetAboutAsync()).Today);
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == zarqa.City.Id).Status = Statuses.MunicipalityStatus.Setup);
        Assert.Equal("Testirbid is the first city on RoadNa." + Soon(before + 1), (await Get<IPublicPageService>().GetAboutAsync()).Today);
    }

    // A guest, a resident of Irbid and Irbid's manager pick Zarqa: everything on both pages is Zarqa's.
    [Theory]
    [InlineData("guest")]
    [InlineData("resident")]
    [InlineData("manager")]
    public async Task Whoever_picks_Zarqa_never_gets_a_row_of_Irbid(string who)
    {
        var two = await TwoCitiesAsync();
        var person = who switch { "resident" => two.Irbid.Resident, "manager" => two.Irbid.Manager, _ => null };
        var service = (person is null ? Services : SignedIn(person)).GetRequiredService<IPublicPageService>();
        int? viewer = who == "resident" ? person!.Id : null;

        var home = await service.GetLandingAsync(person?.MunicipalityId, viewer, Asked("testzarqa"));
        var map = await service.GetMapAsync(person?.MunicipalityId, viewer, null, Asked("testzarqa"));

        Assert.Equal((two.Zarqa.City.Id, "Testzarqa", false), (home.City!.Id, home.City.ShortName, home.City.Own));
        Assert.Equal([two.ZarqaReport, two.ZarqaFixed], home.Near.SelectMany(g => g.Reports).Select(r => r.Id).Order());
        Assert.Equal(1, home.Figures.FixedThisYear);
        Assert.Equal("Thanks from Zarqa.", Assert.Single(home.Quotes).Comment);
        Assert.Equal("What should TB build first?", home.Proposal!.Question);
        Assert.Null(home.Proposal.MyChoiceId);
        Assert.NotNull(home.Kinds.Single(k => k.Name == two.Zarqa.Category.Name).Department);
        Assert.Null(home.Kinds.Single(k => k.Name == two.Irbid.Category.Name).Department);

        Assert.Equal([two.ZarqaReport, two.ZarqaFixed], map.Reports.Select(r => r.Id).Order());
        Assert.Equal([two.ZarqaReport, two.ZarqaFixed], map.Rows.Items.Select(r => r.Id).Order());
        Assert.Equal([two.Zarqa.Category.Name], map.Categories);
    }

    [Fact]
    public async Task What_the_public_gets_of_another_city_holds_no_person_and_no_staff_words()
    {
        var two = await TwoCitiesAsync();
        await ChangeAsync(db => db.Reports.Single(r => r.Id == two.ZarqaReport).AiSummary = "staff only words");
        var service = SignedIn(two.Irbid.Resident).GetRequiredService<IPublicPageService>();

        var page = JsonSerializer.Serialize(new object[]
        {
            await service.GetLandingAsync(two.Irbid.City.Id, two.Irbid.Resident.Id, Asked("testzarqa")),
            await service.GetMapAsync(two.Irbid.City.Id, two.Irbid.Resident.Id, null, Asked("testzarqa")),
        });

        Assert.DoesNotContain("staff only words", page);
        foreach (var person in new[] { two.Zarqa.Reviewer, two.Zarqa.Supervisor, two.Zarqa.Manager, two.Zarqa.Leader, two.Zarqa.Member, two.Zarqa.Resident })
        {
            Assert.DoesNotContain(person.FullName, page);
            Assert.DoesNotContain(person.Email!, page);
        }
        Assert.DoesNotContain($"\"{two.Zarqa.Team.Name}\"", page);
    }

    // The public pages are the only door: the same resident still finds nothing of Zarqa anywhere else.
    [Fact]
    public async Task Everything_else_keeps_the_city_filter()
    {
        var two = await TwoCitiesAsync();
        var mine = SignedIn(two.Irbid.Resident);

        Assert.Null(await mine.GetRequiredService<IReportService>().GetAsync(two.ZarqaReport));
        Assert.False((await mine.GetRequiredService<IReportActivityService>().UpvoteAsync(two.ZarqaReport, two.Irbid.Resident.Id)).Succeeded);
        Assert.False((await mine.GetRequiredService<IReportActivityService>().FollowAsync(two.ZarqaReport, two.Irbid.Resident.Id)).Succeeded);
        var question = (await mine.GetRequiredService<IPublicPageService>().GetLandingAsync(two.Irbid.City.Id, two.Irbid.Resident.Id, Asked("testzarqa"))).Proposal!;
        Assert.False((await mine.GetRequiredService<IProposalService>().VoteAsync(question.Id, two.Irbid.Resident.Id, question.Choices[0].Id)).Succeeded);
    }

    [Fact]
    public async Task The_address_wins_then_the_own_city_then_the_last_choice_and_a_wrong_name_counts_as_none()
    {
        var two = await TwoCitiesAsync();
        await ChangeAsync(db => db.Municipalities.Add(new Municipality { Code = "TC", Name = "Greater Testclosed Municipality", Status = Statuses.MunicipalitySetup }));
        var service = Get<IPublicPageService>();
        async Task<string> City(int? own, CityWish? wish) => (await service.GetLandingAsync(own, null, wish)).City!.Slug;

        Assert.Equal("testzarqa", await City(null, new("testzarqa", "testirbid")));
        Assert.Equal("testzarqa", await City(null, new(null, "testzarqa")));
        Assert.Equal("testirbid", await City(two.Irbid.City.Id, null));
        foreach (var wrong in new[] { "nowhere", "testclosed", "", "../x", "testzarqa'--" })
        {
            Assert.Equal("testirbid", await City(two.Irbid.City.Id, new(wrong)));
            Assert.Equal("testzarqa", await City(null, new(wrong, "testzarqa")));
        }
        Assert.Equal("testzarqa", (await service.GetMapAsync(two.Irbid.City.Id, null, null, new(null, null, two.ZarqaReport))).City!.Slug);      // a shared report
        Assert.Equal("testirbid", (await service.GetMapAsync(two.Irbid.City.Id, null, null, new(null, null, 999_999_999))).City!.Slug);
    }

    [Fact]
    public async Task The_menu_has_only_open_cities_and_names_the_own_one_first()
    {
        var two = await TwoCitiesAsync();
        await ChangeAsync(db => db.Municipalities.Add(new Municipality { Code = "TC", Name = "Greater Testclosed Municipality", Status = Statuses.MunicipalitySetup }));

        var menu = (await Get<IPublicPageService>().GetLandingAsync(two.Zarqa.City.Id)).City!;

        Assert.True(menu.CanChange);
        Assert.Equal(new CityOption("Testzarqa", "testzarqa", Own: true), menu.Open[0]);
        Assert.Contains(menu.Open, c => c is { Slug: "testirbid", Own: false });
        Assert.DoesNotContain(menu.Open, c => c.Slug == "testclosed");
    }

    [Fact]
    public void A_city_name_in_an_address_is_short_and_never_the_same_twice()
    {
        var slugs = CitySlug.For([
            new Municipality { Id = 1, Code = "MN", Name = "Greater Ma'an Municipality" }, new Municipality { Id = 2, Code = "AQ", Name = "Aqaba (ASEZA)" },
            new Municipality { Id = 3, Code = "A1", Name = "Greater New Town Municipality" }, new Municipality { Id = 4, Code = "A2", Name = "New Town" }, new Municipality { Id = 5, Code = "A3", Name = "إربد" }]);
        Assert.Equal(["maan", "aqaba", "new-town", "new-town-a2", "a3"], slugs.OrderBy(s => s.Key).Select(s => s.Value));
    }

    // ----- Use my location -----

    // Two open cities side by side: one from 36.0 to 36.2, the other from 36.2 to 36.4. A third one is not open.
    private async Task<(int West, int East)> NeighboursAsync()
    {
        var west = await AddCityAsync("TA", live: true);
        var east = await AddCityAsync("TB", live: true);
        await ChangeAsync(db =>
        {
            foreach (var c in db.Municipalities) c.Boundary = null;                       // only the borders of this test count
            db.Municipalities.Single(m => m.Id == west.Id).Boundary = Square(30.5, 36.1);
            db.Municipalities.Single(m => m.Id == east.Id).Boundary = Square(30.5, 36.3);
            db.Municipalities.Add(new Municipality { Code = "TC", Name = "Greater Testclosed Municipality", Status = Statuses.MunicipalitySetup, Boundary = Square(29.8, 36.1) });
        });
        return (west.Id, east.Id);
    }

    [Theory]
    [InlineData(30.5, 36.1, 30, "west", true)]             // well inside
    [InlineData(30.5, 36.21, 30, "east", true)]            // a kilometre over the border, a good phone
    [InlineData(30.5, 36.21, 3000, "east,west", false)]    // the same place, but the phone may be 3 km off: both, the likely one first
    [InlineData(30.5, 36.1995, 20, "west,east", false)]    // 50 metres from the border, and the place is rounded
    [InlineData(30.5, 35.995, 600, "west", true)]          // just outside, inside the accuracy: as with a report
    [InlineData(30.5, 36.05, 4000, "west", false)]         // only one fits, but the phone hardly knows: ask
    [InlineData(29.8, 36.1, 30, "", false)]                // a city that is not open yet
    [InlineData(30.0, 38.5, 30, "", false)]                // the desert
    public async Task A_place_gives_its_open_city_and_both_when_it_may_be_two(double lat, double lng, int accuracy, string expected, bool sure)
    {
        var (west, _) = await NeighboursAsync();
        var found = await Get<ICityFinder>().FindAsync((decimal)lat, (decimal)lng, accuracy);
        Assert.Equal(expected, string.Join(',', found.Cities.Select(c => c.Id == west ? "west" : "east")));
        Assert.Equal(sure, found.Sure);
        Assert.Equal((lat, lng) == (29.8, 36.1) ? "Testclosed" : null, found.NotOpen);
    }

    [Fact]
    public async Task The_answer_holds_no_place_and_nothing_is_saved()
    {
        await NeighboursAsync();
        var before = Fresh().ChangeTracker.HasChanges();
        var answer = JsonSerializer.Serialize(await Get<IPublicPageService>().FindCityAsync(30.512m, 36.117m, 30));

        Assert.DoesNotContain("30.5", answer);
        Assert.DoesNotContain("36.1", answer);
        Assert.False(before);
        Assert.Equal(["Cities", "Sure", "NotOpen"], typeof(FoundCity).GetProperties().Where(p => p.Name != "EqualityContract").Select(p => p.Name));
    }

    [Fact]
    public async Task Sign_up_can_ask_for_the_nearest_area_of_the_city_that_was_found()
    {
        var (west, east) = await NeighboursAsync();
        await ChangeAsync(db => db.Areas.AddRange(
            new Area { MunicipalityId = west, Name = "North", CenterLat = 30.58m, CenterLng = 36.1m }, new Area { MunicipalityId = west, Name = "South", CenterLat = 30.42m, CenterLng = 36.1m },
            new Area { MunicipalityId = east, Name = "Other city", CenterLat = 30.44m, CenterLng = 36.12m }));
        Assert.Equal("South", (await Get<ICityFinder>().NearestAreaAsync(west, 30.44m, 36.12m))!.Name);
    }
}
