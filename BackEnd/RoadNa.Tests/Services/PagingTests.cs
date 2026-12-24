using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>Lists with pages (nothing shows twice or gets lost, a search looks in every page) and the report picker of the volunteers page.</summary>
public class PagingTests : ServiceTest
{
    private DateTime Then => Clock.GetUtcNow().UtcDateTime.AddDays(-30);

    [Fact]
    public async Task Pages_share_no_report_even_when_the_times_are_the_same_and_a_page_past_the_end_is_the_last_one()
    {
        var w = await SetUpWorldAsync();
        var ids = new List<int>();
        for (var i = 0; i < 23; i++) ids.Add((await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Then)).Id);

        var board = Get<IReviewBoardService>();
        var first = await board.GetAsync(new ReviewQuery(ReviewTab.Review));
        var second = await board.GetAsync(new ReviewQuery(ReviewTab.Review, Page: 2));
        var past = await board.GetAsync(new ReviewQuery(ReviewTab.Review, Page: 99));

        Assert.Equal(Paging.Rows, first.Items.Count);
        Assert.Equal(ids.Order(), first.Items.Concat(second.Items).Select(i => i.Report.Id).Order());
        Assert.Equal(2, past.Queue.Page);
        Assert.Equal(second.Items.Select(i => i.Report.Id), past.Items.Select(i => i.Report.Id));
        Assert.Equal(23, first.Counts.Review);
    }

    [Fact]
    public async Task A_search_looks_in_every_page_and_opens_the_tab_that_has_the_report()
    {
        var w = await SetUpWorldAsync();
        for (var i = 0; i < 21; i++) await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Then);
        var newest = await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Then.AddDays(1));
        var waiting = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Waiting, createdAt: Then);

        var board = Get<IReviewBoardService>();
        Assert.DoesNotContain((await board.GetAsync()).Items, i => i.Report.Id == newest.Id);   // the oldest come first: it is on page 2
        Assert.Equal(newest.Id, Assert.Single((await board.GetAsync(new ReviewQuery(Words: newest.Reference))).Items).Report.Id);
        var found = await board.GetAsync(new ReviewQuery(Words: waiting.Reference));
        Assert.Equal(ReviewTab.Waiting, found.Tab);
        Assert.Equal(waiting.Id, Assert.Single(found.Items).Report.Id);
    }

    // ----- the report picker of the volunteers page -----

    private async Task<Report> NamedAsync(World w, string title, DateTime createdAt, string stage = Statuses.ReportStage.Review)
    {
        var report = await AddReportAsync(w.City, w.Resident, w.Category, stage, createdAt: createdAt);
        await ChangeAsync(db => db.Reports.Single(r => r.Id == report.Id).Title = title);
        return report;
    }

    [Fact]
    public async Task The_picker_shows_the_newest_20_open_reports_and_finds_an_older_one_by_number_title_or_area()
    {
        var w = await SetUpWorldAsync();
        var area = new Area { MunicipalityId = w.City.Id, Name = "Al-Husn" };
        await ChangeAsync(db => db.Areas.Add(area));
        var old = await NamedAsync(w, "Broken kerb by the old mill", Then.AddDays(-300));
        await ChangeAsync(db => db.Reports.Single(r => r.Id == old.Id).AreaId = area.Id);
        for (var i = 0; i < 21; i++) await AddReportAsync(w.City, w.Resident, w.Category, createdAt: Then.AddMinutes(i));

        var board = Get<IVolunteerBoardService>();
        var newest = await board.SearchReportsAsync(w.City.Id, null);
        Assert.Equal(20, newest.Count);
        Assert.DoesNotContain(newest, r => r.Id == old.Id);
        foreach (var q in new[] { old.Reference, "old mill", "husn", "al husn", "alhusn", "AL-HUSN" })
            Assert.Equal(old.Id, Assert.Single(await board.SearchReportsAsync(w.City.Id, q)).Id);
        Assert.Equal(20, (await board.SearchReportsAsync(w.City.Id, "o")).Count);   // one letter does not search yet
        Assert.Equal("Al-Husn", (await board.SearchReportsAsync(w.City.Id, "husn"))[0].Area);
    }

    [Fact]
    public async Task The_picker_never_finds_another_citys_report_or_a_finished_one()
    {
        var mine = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        var theirs = await NamedAsync(other, "Fallen sign near the bakery", Then);
        var closed = await NamedAsync(mine, "Flooded corner by the bakery", Then, Statuses.ReportStage.Closed);
        var open = await NamedAsync(mine, "Dark lamp by the bakery", Then);

        var board = Get<IVolunteerBoardService>();
        Assert.Equal(open.Id, Assert.Single(await board.SearchReportsAsync(mine.City.Id, "bakery")).Id);
        Assert.Empty(await board.SearchReportsAsync(mine.City.Id, theirs.Reference));
        Assert.Empty(await board.SearchReportsAsync(mine.City.Id, closed.Reference));
        Assert.DoesNotContain(await board.SearchReportsAsync(mine.City.Id, null), r => r.Id == theirs.Id || r.Id == closed.Id);
    }

    [Fact]
    public async Task An_ad_cannot_be_posted_for_a_report_that_has_closed_meanwhile()
    {
        var w = await SetUpWorldAsync();
        var closed = await NamedAsync(w, "Already repaired", Then, Statuses.ReportStage.Closed);

        var start = Clock.GetUtcNow().UtcDateTime.AddDays(3);
        var result = await Get<IVolunteerAdService>().PostAsync(w.Manager.Id,
            new NewAd(Statuses.VolunteerAdKind.Work, "Paint the railing", "Main street", start, 5, ReportId: closed.Id));

        Assert.False(result.Succeeded);
        Assert.Contains("finished", result.Error);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Manager, true)]
    [InlineData(Statuses.AppUserRole.Supervisor, true)]
    [InlineData(Statuses.AppUserRole.Reviewer, true)]
    [InlineData(Statuses.AppUserRole.Admin, true)]
    [InlineData(Statuses.AppUserRole.Resident, false)]
    [InlineData(Statuses.AppUserRole.TeamLeader, false)]
    [InlineData(Statuses.AppUserRole.TeamMember, false)]
    public void Only_city_staff_may_ask_the_picker_route(string role, bool allowed)
    {
        var rule = typeof(VolunteersController).GetCustomAttribute<RoadNa.Web.Infrastructure.AllowRolesAttribute>()!;
        var route = typeof(VolunteersController).GetMethod(nameof(VolunteersController.Reports))!;

        Assert.Equal(allowed, rule.Roles!.Split(',').Contains(role));
        Assert.Empty(route.GetCustomAttributes<AllowAnonymousAttribute>());
    }
}
