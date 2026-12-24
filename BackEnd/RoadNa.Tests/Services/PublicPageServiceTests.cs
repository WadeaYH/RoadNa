using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Community;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The public landing page and public map show the city's real reports, and only what the public may see.</summary>
public class PublicPageServiceTests : ServiceTest
{
    /// <summary>A report that went all the way: assigned, fixed, approved, then rated by the resident.</summary>
    private async Task<int> FixedAndRatedAsync(World w, string comment)
    {
        var (reportId, orderId) = await AssignedJobAsync(w, title: "Broken kerb by the school");
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id)).Succeeded);
        Assert.True((await Get<IReportService>().RateAsync(reportId, w.Resident.Id, 5, comment)).Succeeded);
        return reportId;
    }

    [Fact]
    public async Task The_map_shows_open_and_fixed_reports_of_the_city_but_never_withdrawn_ones()
    {
        var w = await SetUpWorldAsync();
        var reports = Get<IReportService>();
        var open = (await reports.CreateAsync(w.Resident.Id, Spot("Deep pothole by the bakery", "The hole is growing every day.", 32.55m, 35.85m, w.Category.Id))).Value;
        var gone = (await reports.CreateAsync(w.Resident.Id, Spot("Streetlight out on the corner", "It has been dark for a week.", 32.56m, 35.86m, w.Category.Id))).Value;
        Assert.True((await reports.WithdrawAsync(gone.Id, w.Resident.Id)).Succeeded);
        var fixedId = await FixedAndRatedAsync(w, "Fixed in two days, thank you.");

        var page = await Get<IPublicPageService>().GetMapAsync(w.City.Id);

        Assert.Equal(w.City.Id, page.City!.Id);
        var ids = page.Reports.Select(r => r.Id).ToList();
        Assert.Contains(open.Id, ids);
        Assert.Contains(fixedId, ids);
        Assert.DoesNotContain(gone.Id, ids);
        Assert.Equal("Received", PublicText.Status(page.Reports.Single(r => r.Id == open.Id).Stage).Label);
        Assert.Equal("Fixed", PublicText.Status(page.Reports.Single(r => r.Id == fixedId).Stage).Label);
        Assert.Equal([w.Category.Name], page.Categories);
    }

    [Fact]
    public async Task A_fix_leaves_the_map_after_thirty_days()
    {
        var w = await SetUpWorldAsync();
        var fixedId = await FixedAndRatedAsync(w, "Good work.");

        Clock.Advance(TimeSpan.FromDays(PublicPageService.FixedDaysOnMap + 1));
        var page = await Get<IPublicPageService>().GetMapAsync(w.City.Id);

        Assert.DoesNotContain(page.Reports, r => r.Id == fixedId);
    }

    [Fact]
    public async Task The_landing_page_counts_this_years_fixes_ratings_and_voters()
    {
        var w = await SetUpWorldAsync();
        await FixedAndRatedAsync(w, "Fixed in two days, thank you.");
        var other = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Blocked drain by the mosque", "Water stands after rain.", 32.55m, 35.85m, w.Category.Id))).Value;
        var neighbour = await AddUserAsync(w.City);
        Assert.True((await Get<IReportActivityService>().UpvoteAsync(other.Id, neighbour.Id)).Succeeded);

        var page = await Get<IPublicPageService>().GetLandingAsync(w.City.Id);

        Assert.Equal(1, page.Figures.FixedThisYear);
        Assert.NotNull(page.Figures.AverageFixDays);
        Assert.Equal(100, page.Figures.GoodRatingPercent);
        Assert.Equal(1, page.Figures.Voters);
        // Near you: the finished repair and the new report, each under the word the public sees.
        Assert.Equal(["Fixed", "Received"], page.Near.Select(g => g.Label));
        Assert.Equal(other.Id, Assert.Single(page.Near[1].Reports).Id);
        var quote = Assert.Single(page.Quotes);
        Assert.Equal("Fixed in two days, thank you.", quote.Comment);
        Assert.Equal(w.Resident.FullName.Split(' ')[0], quote.FirstName);
    }

    [Fact]
    public async Task A_report_closed_before_it_was_created_is_left_out_of_the_average_days()
    {
        var w = await SetUpWorldAsync();
        var fixedId = await FixedAndRatedAsync(w, "Good work.");
        await ChangeAsync(db => db.Reports.Single(r => r.Id == fixedId).CreatedAt = Clock.GetUtcNow().UtcDateTime.AddDays(2));

        var page = await Get<IPublicPageService>().GetLandingAsync(w.City.Id);

        Assert.Equal(1, page.Figures.FixedThisYear);
        Assert.Null(page.Figures.AverageFixDays);
    }

    [Fact]
    public async Task The_home_page_names_the_city_department_and_truck_of_each_kind_of_problem()
    {
        var w = await SetUpWorldAsync();
        var bare = await AddCityAsync("TB");

        var page = await Get<IPublicPageService>().GetLandingAsync(w.City.Id);
        var kind = page.Kinds.Single(k => k.Name == w.Category.Name);
        Assert.False(string.IsNullOrEmpty(kind.Department));
        Assert.False(string.IsNullOrEmpty(kind.Vehicle));

        // A city that has not decided who fixes what gets no invented team.
        var empty = (await Get<IPublicPageService>().GetLandingAsync(bare.Id)).Kinds.Single(k => k.Name == w.Category.Name);
        Assert.Null(empty.Department);
        Assert.Null(empty.Vehicle);
    }

    [Fact]
    public async Task The_road_of_cities_says_live_only_for_live_cities()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Municipalities.AddRange(
            new Municipality { Code = "AQ", Name = "Aqaba (ASEZA)", Status = Statuses.MunicipalityLive },
            new Municipality { Code = "KA", Name = "Greater Karak Municipality", Status = Statuses.MunicipalitySetup }));

        var road = (await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Cities;
        var names = road.Select(c => c.Name).ToList();

        Assert.False(road.Single(c => c.Name == "Karak").Live);
        Assert.True(road.Single(c => c.Name == "Aqaba").Live);
        Assert.True(names.IndexOf("Karak") < names.IndexOf("Aqaba"));      // north to south
    }

    [Fact]
    public async Task A_resident_who_hides_their_name_is_quoted_without_it()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.UserSettings.Add(new UserSetting { UserId = w.Resident.Id, ShowFirstName = false }));
        await FixedAndRatedAsync(w, "Quick and tidy repair.");

        var quote = Assert.Single((await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Quotes);

        Assert.Null(quote.FirstName);
    }

    [Fact]
    public async Task The_landing_page_shows_the_open_question_until_it_closes()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IPublicPageService>();
        Assert.Null((await service.GetLandingAsync(w.City.Id)).Proposal);

        var closes = Clock.GetUtcNow().UtcDateTime.AddDays(5);
        Assert.True((await Get<IProposalService>().PublishAsync(w.Manager.Id,
            new NewProposal("Should we plant trees along Al-Nuzha street?", null, closes, ["Yes, plant them", "Not now"]))).Succeeded);

        var proposal = (await service.GetLandingAsync(w.City.Id)).Proposal;
        Assert.NotNull(proposal);
        Assert.Equal(["Yes, plant them", "Not now"], proposal.Choices.Select(c => c.Label));

        // A resident who voted sees their own choice; a guest sees none.
        var first = proposal.Choices[0].Id;
        Assert.True((await Get<IProposalService>().VoteAsync(proposal.Id, w.Resident.Id, first)).Succeeded);
        Assert.Equal(first, (await service.GetLandingAsync(w.City.Id, w.Resident.Id)).Proposal!.MyChoiceId);
        Assert.Null((await service.GetLandingAsync(w.City.Id)).Proposal!.MyChoiceId);

        Clock.Advance(TimeSpan.FromDays(6));
        Assert.Null((await service.GetLandingAsync(w.City.Id)).Proposal);
    }

    [Fact]
    public async Task The_map_knows_which_reports_a_resident_sent_or_voted_for()
    {
        var w = await SetUpWorldAsync();
        var report = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot("Deep pothole by the bakery", "The hole is growing every day.", 32.55m, 35.85m, w.Category.Id))).Value;
        var neighbour = await AddUserAsync(w.City);
        Assert.True((await Get<IReportActivityService>().UpvoteAsync(report.Id, neighbour.Id)).Succeeded);
        var service = Get<IPublicPageService>();

        var mine = (await service.GetMapAsync(w.City.Id, w.Resident.Id)).Viewer;
        var theirs = (await service.GetMapAsync(w.City.Id, neighbour.Id)).Viewer;
        var guest = (await service.GetMapAsync(w.City.Id)).Viewer;

        Assert.Contains(report.Id, mine.Sent);
        Assert.Empty(mine.Voted);
        Assert.Contains(report.Id, theirs.Voted);
        Assert.Empty(theirs.Sent);
        Assert.Empty(guest.Sent);
        Assert.Empty(guest.Voted);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Resident, "/resident/profile")]
    [InlineData(Statuses.AppUserRole.TeamMember, "/team/profile")]
    [InlineData(Statuses.AppUserRole.TeamLeader, "/team/profile")]
    [InlineData(Statuses.AppUserRole.Reviewer, "/admin/profile")]
    [InlineData(Statuses.AppUserRole.Supervisor, "/admin/profile")]
    [InlineData(Statuses.AppUserRole.Manager, "/admin/profile")]
    [InlineData(Statuses.AppUserRole.Admin, "/admin/municipalities")]
    public void Back_on_the_face_page_goes_to_the_right_place_for_each_role(string role, string address) =>
        Assert.Equal(address, RoadNa.Web.Services.Auth.RoleHome.BackFromSecurity(role).Href);

    [Fact]
    public async Task The_landing_page_shows_the_crews_photos_of_the_newest_fix()
    {
        var w = await SetUpWorldAsync();
        Assert.Null((await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Photos);

        var fixedId = await FixedAndRatedAsync(w, "Neat work.");
        var photos = (await Get<IPublicPageService>().GetLandingAsync(w.City.Id)).Photos;

        Assert.NotNull(photos);
        Assert.Equal(fixedId, photos.ReportId);
        Assert.Equal("/uploads/before.jpg", photos.BeforeUrl);
        Assert.Equal("/uploads/after.jpg", photos.AfterUrl);
    }

    [Fact]
    public void Statuses_and_category_looks_read_the_way_residents_expect()
    {
        Assert.Equal(("submitted", "Received"), PublicText.Status(Statuses.ReportStage.Waiting));
        Assert.Equal(("progress", "In progress"), PublicText.Status(Statuses.ReportStage.Checking));
        Assert.Equal("green", PublicText.Tone(Statuses.ReportStage.Closed));
        Assert.Equal("teal", PublicText.Tone(Statuses.ReportStage.Waiting));
        Assert.Equal("amber", PublicText.Tone(Statuses.ReportStage.Checking));
        Assert.Equal("lights", PublicText.Example("Lights & Signals").Picture);
        Assert.Equal("drains", PublicText.Example("Water & Drains").Picture);
        Assert.Equal("roads", PublicText.Example("Roads & Potholes").Picture);
        var now = new DateTime(2098, 3, 10, 12, 0, 0);
        Assert.Equal("Yesterday", PublicText.Ago(now.AddHours(-30), now));
        Assert.Equal("1 hr ago", PublicText.Ago(now.AddMinutes(-70), now));
    }
}
