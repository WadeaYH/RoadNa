using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>
/// A resident reports in another open city. Everybody here is signed in, so the city filter counts as on the site:
/// the report runs through the other city like any report, and nothing else of the two cities mixes.
/// </summary>
public class VisitorReportTests : ServiceTest
{
    private World home = null!, away = null!;
    private Area awayArea = null!;

    // The home city lies around 36.0 east and the other one around 36.5, with land of nobody between them.
    private async Task SetUpAsync()
    {
        home = await SetUpWorldAsync("TA");
        away = await SetUpWorldAsync("TB", respondHours: 7);
        awayArea = new Area { MunicipalityId = away.City.Id, Name = "Away area", CenterLat = 32m, CenterLng = 36.5m };
        await ChangeAsync(db =>
        {
            var a = db.Municipalities.Single(m => m.Id == home.City.Id);
            var b = db.Municipalities.Single(m => m.Id == away.City.Id);
            (a.Name, a.Boundary) = ("Greater Home Municipality", Square());
            (b.Name, b.Boundary) = ("Greater Away Municipality", Square(lng: 36.5));
            db.Users.Single(u => u.Id == home.Resident.Id).FullName = "Amira Khalid";
            db.Areas.Add(awayArea);
        });
    }

    private Task<Result<Report>> SendAsync(IServiceProvider me, decimal lng, int? told, int accuracy = 12) =>
        me.GetRequiredService<IReportService>().CreateAsync(home.Resident.Id,
            Spot("Deep pothole on the road", "The hole is growing.", 32m, lng, away.Category.Id, accuracy: accuracy) with { ToldCityId = told });

    [Fact]
    public async Task A_report_from_another_open_city_goes_to_that_city()
    {
        await SetUpAsync();
        var me = SignedIn(home.Resident);

        var place = (await me.GetRequiredService<IReportService>().FindPlaceAsync(home.Resident.Id, 32m, 36.5m, 12)).Value;
        Assert.Equal(new ReportPlace(away.City.Id, "Greater Away", Elsewhere: true), place);
        var sent = await SendAsync(me, 36.5m, told: place.CityId);

        Assert.True(sent.Succeeded, sent.Error);
        await using var db = Fresh();
        var report = await db.Reports.SingleAsync(r => r.Id == sent.Value.Id);
        Assert.Equal((away.City.Id, home.Resident.Id, (int?)awayArea.Id), (report.MunicipalityId, report.ReporterId, report.AreaId));
        var told = await db.Notifications.Where(n => n.ReportId == report.Id).Select(n => n.UserId).ToListAsync();
        Assert.Equal(new[] { home.Resident.Id, away.Reviewer.Id }.Order(), told.Order());   // and not the reviewer at home
    }

    [Fact]
    public async Task Nobody_sends_to_another_city_without_being_told()
    {
        await SetUpAsync();
        var me = SignedIn(home.Resident);

        Assert.Equal("This place is in Greater Away. Your report goes to that city. Send it again if that is right.", (await SendAsync(me, 36.5m, told: null)).Error);
        Assert.Equal("This place is in Greater Home. Your report goes to that city. Send it again if that is right.", (await SendAsync(me, 36.0m, told: away.City.Id)).Error);
        Assert.Equal(0, await Fresh().Reports.CountAsync(r => r.ReporterId == home.Resident.Id));
    }

    [Fact]
    public async Task The_own_city_comes_first_and_a_closed_city_is_refused()
    {
        await SetUpAsync();
        // The two borders now overlap: 36.05 is inside both.
        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == away.City.Id).Boundary = Square(lng: 36.101));
        var me = SignedIn(home.Resident).GetRequiredService<IReportService>();
        Assert.False((await me.FindPlaceAsync(home.Resident.Id, 32m, 36.05m, 12)).Value.Elsewhere);
        Assert.False((await me.FindPlaceAsync(home.Resident.Id, 32m, 36.1005m, 60)).Value.Elsewhere);   // 47 m outside, sure to 60 m
        Assert.True((await me.FindPlaceAsync(home.Resident.Id, 32m, 36.1005m, 20)).Value.Elsewhere);

        await ChangeAsync(db => db.Municipalities.Single(m => m.Id == away.City.Id).Status = Statuses.MunicipalitySetup);
        var later = SignedIn(home.Resident).GetRequiredService<IReportService>();
        Assert.Equal("This place is outside Greater Home. RoadNa is not open there yet.", (await later.FindPlaceAsync(home.Resident.Id, 32m, 36.15m, 12)).Error);
        Assert.Equal("The place must be inside Jordan.", (await later.FindPlaceAsync(home.Resident.Id, 10m, 36m, 12)).Error);
    }

    [Fact]
    public async Task The_whole_way_through_the_other_city()
    {
        await SetUpAsync();
        var me = SignedIn(home.Resident);
        var id = (await SendAsync(me, 36.5m, told: away.City.Id)).Value.Id;

        // The reviewer there sees the resident's name like that of any resident, but never the account.
        var reviewer = SignedIn(away.Reviewer);
        // The same kind of problem has a department in the city at home too, and it must not be offered here.
        await using (var db0 = As())
        {
            db0.DepartmentCategories.Add(new DepartmentCategory { MunicipalityId = home.City.Id, CategoryId = away.Category.Id, DepartmentId = home.Department.Id });
            await db0.SaveChangesAsync();
        }
        var board = await reviewer.GetRequiredService<IReviewBoardService>().GetAsync();
        Assert.Equal(away.Department.Id, board.Categories.Single(c => c.Id == away.Category.Id).DepartmentId);
        var item = Assert.Single(board.Items, i => i.Report.Id == id);
        Assert.Equal(("Amira K.", "Away area"), (item.ReporterName, item.AreaName));
        Assert.Null(await reviewer.GetRequiredService<ApplicationDbContext>().Users.FindAsync(home.Resident.Id));
        var assigned = await reviewer.GetRequiredService<IReviewService>().AssignAsync(id, away.Reviewer.Id);
        Assert.True(assigned.Succeeded, assigned.Error);
        var orderId = assigned.Value.Order!.Id;

        var leader = SignedIn(away.Leader);
        Assert.NotNull(await leader.GetRequiredService<ITaskBoardService>().GetTaskAsync(orderId, away.Leader.Id, allCrews: false));
        var work = leader.GetRequiredService<IWorkOrderService>();
        foreach (var step in new Func<Task<Result>>[]
        {
            () => work.OnMyWayAsync(orderId, away.Leader.Id), () => work.ArrivedAsync(orderId, away.Leader.Id),
            () => work.AddPhotoAsync(orderId, away.Leader.Id, Statuses.WorkPhotoKind.Before, "/uploads/before.jpg"), () => work.StartWorkAsync(orderId, away.Leader.Id),
        }) { var done = await step(); Assert.True(done.Succeeded, done.Error); }
        Clock.Advance(TimeSpan.FromHours(2));
        Assert.True((await work.AddPhotoAsync(orderId, away.Leader.Id, Statuses.WorkPhotoKind.After, "/uploads/after.jpg")).Succeeded);
        Assert.True((await work.SubmitAsync(orderId, away.Leader.Id)).Succeeded);

        var supervisor = SignedIn(away.Supervisor);
        Assert.True((await supervisor.GetRequiredService<IWorkCheckService>().ApproveAsync(orderId, away.Supervisor.Id)).Succeeded);
        Assert.True((await supervisor.GetRequiredService<IReportActivityService>().AddCommentAsync(id, away.Supervisor.Id, "Drive carefully until it is dry.")).Succeeded);

        // Back to the resident, signed in at home.
        me = SignedIn(home.Resident);
        Assert.True((await me.GetRequiredService<IReportActivityService>().AddCommentAsync(id, home.Resident.Id, "Thank you.")).Succeeded);
        var page = (await me.GetRequiredService<IReportDetailsService>().GetAsync(id, home.Resident.Id))!;
        Assert.Equal(("Greater Away", "/uploads/after.jpg", true, true), (page.OtherCity, page.FixPhotoUrl, page.CanRate, page.CanReopen));
        Assert.Equal(["RoadNa team", "Amira K."], page.Comments.Select(c => c.Author));
        var reports = me.GetRequiredService<IReportService>();
        Assert.True((await reports.RateAsync(id, home.Resident.Id, 4, "Good work")).Succeeded);
        Assert.True((await reports.ReopenAsync(id, home.Resident.Id, "The hole is back.")).Succeeded);

        await using var db = Fresh();
        var again = await db.WorkOrders.SingleAsync(o => o.ReportId == id && o.ReworkOfId == orderId);
        Assert.Equal(Clock.GetUtcNow().UtcDateTime.AddHours(7), again.DueAt);   // the hours of the other city
        Assert.True(await db.Notifications.AnyAsync(n => n.UserId == away.Supervisor.Id && n.Kind == NotificationKinds.Reopened && n.ReportId == id));

        // The crew and the office read who reopened it, by name.
        var task = (await SignedIn(away.Leader).GetRequiredService<ITaskBoardService>().GetTaskAsync(again.Id, away.Leader.Id, allCrews: false))!;
        Assert.Contains(task.History, h => h.By == "Amira Khalid");
        var story = (await SignedIn(away.Manager).GetRequiredService<IOverviewService>().GetHistoryAsync(id))!;
        Assert.Contains(story, h => h.Who == "Amira Khalid");
    }

    [Fact]
    public async Task Only_the_resident_carries_the_report_across_the_border()
    {
        await SetUpAsync();
        var id = (await SendAsync(SignedIn(home.Resident), 36.5m, told: away.City.Id)).Value.Id;
        var neighbour = await AddUserAsync(home.City);
        var category = away.Category;
        var strangers = await AddReportAsync(away.City, away.Resident, category);
        var byStaff = await AddReportAsync(away.City, home.Manager, category);

        var mine = SignedIn(home.Resident);
        Assert.Equal([id], (await mine.GetRequiredService<IReportService>().ListMineAsync(home.Resident.Id)).Select(r => r.Id));
        Assert.Null(await mine.GetRequiredService<IReportDetailsService>().GetAsync(strangers.Id, home.Resident.Id));
        Assert.Null(await SignedIn(neighbour).GetRequiredService<IReportDetailsService>().GetAsync(id, neighbour.Id));

        // Staff numbers do not change, not even for somebody who reported elsewhere.
        var office = SignedIn(home.Manager);
        Assert.Equal(0, await office.GetRequiredService<IOverviewRepository>().CountOpenReportsAsync());
        Assert.Null(await office.GetRequiredService<IReportService>().GetAsync(byStaff.Id));
        // The name read is not a way around the filter: a report the viewer cannot see gives no name.
        Assert.Empty(await office.GetRequiredService<IVisitorReportRepository>().ListReporterNamesAsync([id, strangers.Id]));
    }

    [Fact]
    public async Task Fixed_in_your_city_and_the_public_map_stay_with_one_city()
    {
        await SetUpAsync();
        var report = await AddReportAsync(away.City, home.Resident, away.Category, Statuses.ReportStage.Closed);
        await ChangeAsync(db =>
        {
            db.ReportEvents.Add(new ReportEvent { ReportId = report.Id, ActorId = away.Supervisor.Id, EventType = Statuses.ReportEventEventType.Closed, CreatedAt = DateTime.UtcNow });
            db.Ratings.Add(new Rating { ReportId = report.Id, Stars = 5, Comment = "Very quick.", CreatedAt = DateTime.UtcNow });
        });
        var me = SignedIn(home.Resident);
        var since = DateTime.UtcNow.AddDays(-30);

        Assert.Empty(await me.GetRequiredService<IOverviewService>().ListArchiveAsync(60, home.City.Id));
        Assert.Empty(await me.GetRequiredService<IPublicRepository>().ListReportsAsync(home.City.Id, since, 50));
        // In the other city the words of the rating stay, without a name its residents may not see.
        foreach (var reader in new[] { SignedIn(away.Resident).GetRequiredService<IPublicRepository>(), me.GetRequiredService<IPublicRepository>(), Get<IPublicRepository>() })
        {
            var quote = Assert.Single(await reader.ListQuotesAsync(away.City.Id, 5));
            Assert.Equal(("Very quick.", null), (quote.Comment, quote.FirstName));
        }
    }
}
