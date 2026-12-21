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
        Assert.Equal(other.Id, page.Recent[0].Id);            // newest first
        Assert.Single(page.Fixed);
        var quote = Assert.Single(page.Quotes);
        Assert.Equal("Fixed in two days, thank you.", quote.Comment);
        Assert.Equal(w.Resident.FullName.Split(' ')[0], quote.FirstName);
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

        Clock.Advance(TimeSpan.FromDays(6));
        Assert.Null((await service.GetLandingAsync(w.City.Id)).Proposal);
    }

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
        Assert.Equal("i-lightbulb", PublicText.Look("Lights & Signals").Icon);
        Assert.Equal("i-water-drop", PublicText.Look("Water & Drains").Icon);
        Assert.Equal("i-construction", PublicText.Look("Roads & Potholes").Icon);
        var now = new DateTime(2098, 3, 10, 12, 0, 0);
        Assert.Equal("Yesterday", PublicText.Ago(now.AddHours(-30), now));
        Assert.Equal("1 hr ago", PublicText.Ago(now.AddMinutes(-70), now));
    }
}
