using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The Work board: whose reports it shows, the same numbers as the dashboard, the order of the cards, and where each card and "more" leads.</summary>
public class WorkBoardTests : ServiceTest
{
    private int places;   // every report at a place of its own
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private static Task<WorkBoard> BoardAsync(IServiceProvider services) => services.GetRequiredService<IWorkBoardService>().GetAsync();

    private async Task<int> ReportAsync(World w, string title, string? priority = null)
    {
        var sent = await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "Please look at it.", 32.5m + ++places / 100m, 35.9m, w.Category.Id));
        Assert.True(sent.Succeeded, sent.Error);
        var report = sent.Value;
        if (priority is not null) await ChangeAsync(db => db.Reports.Single(r => r.Id == report.Id).Priority = priority);
        return report.Id;
    }

    /// <summary>A second crew of the same city, with a supervisor of its own.</summary>
    private async Task<(Team Team, AppUser Supervisor)> SecondCrewAsync(World w)
    {
        var supervisor = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        return (await AddTeamAsync(w.Department, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), supervisor), supervisor);
    }

    private async Task<int> JobAsync(World w, string title, int teamId)
    {
        var id = await ReportAsync(w, title);
        var given = await Get<IReviewService>().AssignAsync(id, w.Reviewer.Id, teamId);
        Assert.True(given.Succeeded, given.Error);
        return given.Value.Order!.Id;
    }

    private async Task ApproveAsync(World w, int orderId)
    {
        await SubmitJobAsync(w, orderId);
        Assert.True((await Get<IWorkCheckService>().ApproveAsync(orderId, w.Supervisor.Id, null)).Succeeded);
    }

    [Fact]
    public async Task The_manager_sees_the_numbers_of_the_dashboard_and_a_supervisor_only_their_crews()
    {
        var w = await SetUpWorldAsync();
        var (other, otherSupervisor) = await SecondCrewAsync(w);
        await ApproveAsync(w, await JobAsync(w, "Done by mine", w.Team.Id));
        await SubmitJobAsync(w, await JobAsync(w, "Sent by mine", w.Team.Id));
        await JobAsync(w, "Given to mine", w.Team.Id);
        await JobAsync(w, "Given to the other", other.Id);
        await ReportAsync(w, "New one");

        var manager = SignedIn(w.Manager);
        var all = await BoardAsync(manager);
        var figures = await manager.GetRequiredService<IDashboardService>().GetFiguresAsync();
        Assert.Equal(new WorkCounts(1, 0, 2, 1, 1), all.Counts);
        Assert.Equal((figures.ToReview, figures.Waiting, figures.InProgress, figures.ToCheck), (all.Counts.ToReview, all.Counts.Waiting, all.Counts.BeingFixed, all.Counts.ToCheck));
        Assert.False(all.OnlyTheirCrews);
        Assert.Equal(all.Counts, (await BoardAsync(SignedIn(w.Reviewer))).Counts);

        var mine = await BoardAsync(SignedIn(w.Supervisor));
        Assert.True(mine.OnlyTheirCrews);
        Assert.Equal(new WorkCounts(1, 0, 1, 1, 1), mine.Counts);
        Assert.Equal("Given to mine", Assert.Single(mine.Cards[WorkColumn.Fixing]).Title);

        var theirs = await BoardAsync(SignedIn(otherSupervisor));
        Assert.Equal(new WorkCounts(1, 0, 1, 0, 0), theirs.Counts);
        Assert.Empty(theirs.Cards[WorkColumn.Check]);
        Assert.Empty(theirs.Cards[WorkColumn.Done]);
    }

    [Fact]
    public async Task Another_city_is_never_on_the_board_not_for_the_super_admin_either()
    {
        var here = await SetUpWorldAsync();
        var there = await SetUpWorldAsync("TB");
        await ReportAsync(here, "Hole here");
        await ReportAsync(there, "Hole there");
        await JobAsync(there, "There too", there.Team.Id);
        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);

        foreach (var services in new[] { SignedIn(here.Manager), SignedInTo(admin, here.City.Id) })
        {
            var board = await BoardAsync(services);
            Assert.Equal(new WorkCounts(1, 0, 0, 0, 0), board.Counts);
            Assert.Equal("Hole here", Assert.Single(board.Cards.Values.SelectMany(c => c)).Title);
        }
    }

    [Fact]
    public async Task Too_long_comes_first_then_critical_then_the_oldest()
    {
        var w = await SetUpWorldAsync(respondHours: 4);
        await ReportAsync(w, "Too long");
        Clock.Advance(TimeSpan.FromHours(5));
        await ReportAsync(w, "The older one");
        Clock.Advance(TimeSpan.FromMinutes(10));
        await ReportAsync(w, "The high one", Statuses.ReportPriority.High);
        Clock.Advance(TimeSpan.FromMinutes(10));
        await ReportAsync(w, "The critical one", Statuses.ReportPriority.Critical);
        await ReportAsync(w, "The newest one");

        var page = WorkBoardPage.From(await BoardAsync(SignedIn(w.Manager)), Statuses.AppUserRole.Manager, null, Now);
        var column = page.Columns[0];
        Assert.Equal(["Too long", "The critical one", "The older one", "The high one"], column.Cards.Select(c => c.Row.Title));
        Assert.Equal((5, ("1 more", "/admin/review-assign?tab=review")), (column.Count, Assert.Single(column.More)));
        Assert.Equal("Waiting 5 h 20 min, too long", column.Cards[0].Time);
        Assert.Equal("Waiting 20 min", column.Cards[2].Time);
        Assert.Equal([true, false, false, false], column.Cards.Select(c => c.Late));
    }

    [Fact]
    public async Task A_late_job_is_late_and_says_so_with_its_crew()
    {
        var w = await SetUpWorldAsync(fixHours: 48);
        await JobAsync(w, "First", w.Team.Id);
        Clock.Advance(TimeSpan.FromHours(10));
        await JobAsync(w, "Second", w.Team.Id);
        Clock.Advance(TimeSpan.FromHours(39));   // the first is 1 h late now

        var cards = WorkBoardPage.From(await BoardAsync(SignedIn(w.Manager)), Statuses.AppUserRole.Manager, null, Now).Columns[2].Cards;
        Assert.Equal([("First", "1 h late", true), ("Second", "Due today, 9:00 pm", false)], cards.Select(c => (c.Row.Title, c.Time, c.Late)).ToArray());
        Assert.All(cards, c => Assert.Equal(w.Team.Name, c.Crew));
        Assert.Equal((await SignedIn(w.Manager).GetRequiredService<IDashboardService>().GetFiguresAsync()).OverdueJobs, cards.Count(c => c.Late));
    }

    [Fact]
    public async Task Done_today_is_the_day_in_Jordan()
    {
        var w = await SetUpWorldAsync();
        await ApproveAsync(w, await JobAsync(w, "Fixed", w.Team.Id));
        var card = Assert.Single(WorkBoardPage.From(await BoardAsync(SignedIn(w.Manager)), Statuses.AppUserRole.Manager, null, Now).Columns[4].Cards);
        Assert.Equal("Closed at 1:00 pm", card.Time);   // 10:00 UTC
        Assert.Equal(3, card.Row.Photos);               // the resident's, before and after
        Assert.Equal("/uploads/after.jpg", card.Row.PhotoUrl);

        Clock.Advance(TimeSpan.FromHours(10.9));        // 11:54 pm in Jordan
        Assert.Equal(1, (await BoardAsync(SignedIn(w.Manager))).Counts.DoneToday);
        Clock.Advance(TimeSpan.FromHours(0.2));         // after midnight there, still the same day in UTC
        var next = await BoardAsync(SignedIn(w.Manager));
        Assert.Equal(0, next.Counts.DoneToday);
        Assert.Empty(next.Cards[WorkColumn.Done]);
        Assert.Equal("Nothing was closed today", WorkBoardPage.From(next, Statuses.AppUserRole.Manager, null, Now).Columns[4].Empty);
    }

    [Fact]
    public async Task The_lists_behind_more_hold_exactly_what_the_column_counts()
    {
        var w = await SetUpWorldAsync();
        var (other, _) = await SecondCrewAsync(w);
        await ApproveAsync(w, await JobAsync(w, "Done by mine", w.Team.Id));
        await SubmitJobAsync(w, await JobAsync(w, "Sent by mine", w.Team.Id));
        await JobAsync(w, "Given to mine", w.Team.Id);
        await JobAsync(w, "Given to the other", other.Id);

        foreach (var (person, supervisor) in new[] { (w.Manager, (int?)null), (w.Supervisor, w.Supervisor.Id) })
        {
            var services = SignedIn(person);
            var counts = (await BoardAsync(services)).Counts;
            var overview = services.GetRequiredService<IOverviewService>();
            Assert.Equal(counts.BeingFixed, (await overview.PageOpenOrdersAsync(null, SlaPage.Fixing, 1, supervisor)).Total);
            Assert.Equal(counts.ToCheck, (await services.GetRequiredService<ICheckBoardService>().GetAsync(supervisor)).Count(Statuses.WorkOrderStatus.Checking));
            Assert.Equal(counts.DoneToday, (await overview.PageArchiveAsync(new ArchiveFilter(Outcome: "fixed", Since: AmmanTime.DayStart(Now), SupervisorId: supervisor), 1)).Total);
        }
        Assert.Equal(0, (await SignedIn(w.Manager).GetRequiredService<IOverviewService>().PageArchiveAsync(new ArchiveFilter(SupervisorId: w.Manager.Id), 1)).Total);
    }

    // Every address leads to a page the role may open: the same rule that guards the page (the role table of Accounts).
    [Theory]
    [InlineData(Statuses.AppUserRole.Reviewer)]
    [InlineData(Statuses.AppUserRole.Supervisor)]
    [InlineData(Statuses.AppUserRole.Manager)]
    [InlineData(Statuses.AppUserRole.Admin)]
    public void Nobody_lands_on_no_access(string role)
    {
        var addresses = WorkColumn.All.SelectMany(c => new[] { WorkBoardLinks.ForCard(c, "RN-2026-0001", 7, role), WorkBoardLinks.ForCard(c, "RN-2026-0001", null, role) }
            .Concat(new[] { 0, 2, 9 }.SelectMany(back => WorkBoardLinks.ForMore(c, 5, 9, back, role)).Select(m => m.Href))).ToList();
        Assert.All(addresses, address =>
        {
            var page = address.Split('?')[0];
            if (page == "/admin/job/7") return;   // the job page is open for all four (JobController)
            Assert.Contains(role, AccountsPage.Screens.Single(s => s.Href == page).Roles);
        });
        Assert.All(WorkColumn.All, c => Assert.Empty(WorkBoardLinks.ForMore(c, 0, 4, 1, role)));
        Assert.Contains(role, AccountsPage.Screens.Single(s => s.Name == "Work board").Roles);
        Assert.DoesNotContain(Statuses.AppUserRole.TeamLeader, AccountsPage.Screens.Single(s => s.Name == "Work board").Roles);
    }

    [Fact]
    public void A_reviewer_finds_the_reports_a_crew_gave_back_on_their_own_tab()
    {
        var links = WorkBoardLinks.ForMore(WorkColumn.Waiting, 5, 9, 2, Statuses.AppUserRole.Reviewer);
        Assert.Equal([("5 more", "/admin/review-assign?tab=waiting"), ("2 given back by a crew", "/admin/review-assign?tab=returned")], links);
        Assert.Equal("/admin/sla-orders?show=none#orders-title", Assert.Single(WorkBoardLinks.ForMore(WorkColumn.Waiting, 5, 9, 2, Statuses.AppUserRole.Manager)).Href);
    }
}
