using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Figures;

namespace RoadNa.Tests.Services;

/// <summary>"How the day ended" and the numbers of one crew. The clock stands on Monday 10 March 2098, 11 am in Jordan (8:00 UTC).</summary>
public class DayEndTests : ServiceTest
{
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private static readonly DateOnly Monday = new(2098, 3, 10);

    /// <summary>A job of a crew, approved at a moment, with so many minutes left to its deadline (less than nothing: late).</summary>
    private async Task<WorkOrder> FinishedAsync(World w, DateTime at, int spare = 60, Team? team = null, string title = "Pothole", bool sentBack = false, byte? stars = null, string? words = null)
    {
        var report = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Closed, createdAt: at.AddDays(-1));
        var order = await AddWorkOrderAsync(report, team ?? w.Team, w.Reviewer, Statuses.WorkOrderStatus.Approved);
        await using var db = As();
        db.Reports.Single(r => r.Id == report.Id).Title = title;
        db.WorkOrders.Single(o => o.Id == order.Id).DueAt = at.AddMinutes(spare);
        if (sentBack) db.WorkChecks.Add(new WorkCheck { WorkOrderId = order.Id, SupervisorId = w.Supervisor.Id, Decision = Statuses.WorkCheckDecision.SentBack, Reason = "Not flat.", CheckedAt = at.AddHours(-1) });
        db.WorkChecks.Add(new WorkCheck { WorkOrderId = order.Id, SupervisorId = w.Supervisor.Id, Decision = Statuses.WorkCheckDecision.Approved, CheckedAt = at });
        if (stars is byte s) db.Ratings.Add(new Rating { ReportId = report.Id, Stars = s, Comment = words, CreatedAt = at.AddMinutes(5) });
        await db.SaveChangesAsync();
        return order;
    }

    private Task<DayEnd> DayAsync(AppUser who, DateOnly? day = null) => SignedIn(who).GetRequiredService<IDayEndService>().GetAsync(who.Id, who.Role, day);

    private async Task<Team> OtherCrewAsync(World w)
    {
        var boss = await AddUserAsync(w.City, Statuses.AppUserRole.Supervisor);
        return await AddTeamAsync(w.Department, await AddUserAsync(w.City, Statuses.AppUserRole.TeamLeader), boss, "Other crew");
    }

    [Fact]
    public async Task A_day_starts_and_ends_at_midnight_in_jordan()
    {
        var w = await SetUpWorldAsync();
        var midnight = new DateTime(2098, 3, 9, 21, 0, 0);              // 10 March, 12:00 am in Jordan
        await FinishedAsync(w, midnight.AddMinutes(-1), title: "Last of Sunday");
        await FinishedAsync(w, Now, title: "Second");
        await FinishedAsync(w, midnight, title: "First of Monday");

        Assert.Equal(["First of Monday", "Second"], (await DayAsync(w.Manager)).Jobs.Select(j => j.Title));
        var sunday = await DayAsync(w.Manager, Monday.AddDays(-1));
        Assert.Equal("Last of Sunday", Assert.Single(sunday.Jobs).Title);
        Assert.False(sunday.IsToday);
    }

    [Theory]
    [InlineData(2098, 3, 11)]     // tomorrow
    [InlineData(1, 1, 1)]         // the first day there is: must not break the clock
    public async Task A_day_that_cannot_be_shown_is_today(int year, int month, int day)
    {
        var w = await SetUpWorldAsync();
        Assert.Equal(Monday, (await DayAsync(w.Manager, new DateOnly(year, month, day))).Day);
    }

    [Fact]
    public async Task Only_approved_jobs_of_the_working_city_are_on_the_road()
    {
        var w = await SetUpWorldAsync();
        var other = await SetUpWorldAsync("TB");
        await FinishedAsync(other, Now, title: "Another city", stars: 5, words: "From another city.");
        var open = await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Checking);
        await AddWorkOrderAsync(open, w.Team, w.Reviewer, Statuses.WorkOrderStatus.Checking);

        var day = await DayAsync(w.Manager);
        Assert.Equal((0, 0, 1), (day.Total, day.CameBack, day.StillOpen));
        Assert.Null(day.Words);
        Assert.Null(day.Save);

        var admin = await AddUserAsync(null, Statuses.AppUserRole.Admin);
        var there = await SignedInTo(admin, other.City.Id).GetRequiredService<IDayEndService>().GetAsync(admin.Id, admin.Role, null);
        Assert.Equal("Another city", Assert.Single(there.Jobs).Title);
    }

    [Fact]
    public async Task A_supervisor_gets_only_their_own_crews_in_every_part_of_the_page()
    {
        var w = await SetUpWorldAsync();
        var theirs = await OtherCrewAsync(w);
        await FinishedAsync(w, Now.AddHours(-2), 30, title: "Mine");
        await FinishedAsync(w, Now.AddHours(-1), 5, theirs, "Theirs", sentBack: true, stars: 5, words: "Thank you.");
        await AddWorkOrderAsync(await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Assigned), theirs, w.Reviewer, Statuses.WorkOrderStatus.Assigned);

        var mine = await DayAsync(w.Supervisor);
        Assert.True(mine.OwnCrews);
        Assert.Equal("Mine", Assert.Single(mine.Jobs).Title);
        Assert.Equal("Mine", mine.Save!.Title);
        Assert.Equal((0, 0), (mine.CameBack, mine.StillOpen));
        Assert.Null(mine.Words);
        Assert.Empty(mine.Tomorrow);

        var all = await DayAsync(w.Manager);
        Assert.False(all.OwnCrews);
        Assert.Equal((2, 1, 1), (all.Total, all.CameBack, all.StillOpen));
        Assert.Equal("Theirs", all.Save!.Title);
        Assert.Equal("Thank you.", all.Words!.Comment);
        Assert.Single(all.Tomorrow);
    }

    [Fact]
    public async Task The_biggest_save_is_the_job_closest_to_its_real_deadline_and_never_a_late_one()
    {
        var w = await SetUpWorldAsync();
        await FinishedAsync(w, Now.AddHours(-3), 600, title: "Early");
        await FinishedAsync(w, Now.AddHours(-1), -1, title: "Late");
        Assert.Equal("Early", (await DayAsync(w.Manager)).Save!.Title);
        var close = await FinishedAsync(w, Now.AddHours(-2), -10, title: "Moved");          // late, but it got more time
        await ChangeAsync(db => db.DeadlineExtensions.Add(new DeadlineExtension { WorkOrderId = close.Id, ExtendedById = w.Supervisor.Id, Reason = Statuses.DeadlineExtensionReason.Weather, NewDueAt = Now.AddHours(-2).AddMinutes(31), CreatedAt = Now.AddHours(-5) }));

        var day = await DayAsync(w.Manager);
        Assert.Equal((3, 1), (day.Total, day.Late));
        Assert.Equal("31 min before its deadline", DayEndPage.Spare(day.Save!));
    }

    [Fact]
    public async Task The_words_need_a_comment_of_that_day_and_show_a_first_name_only_when_allowed()
    {
        var w = await SetUpWorldAsync();
        await ChangeAsync(db => db.Users.Single(u => u.Id == w.Resident.Id).FullName = "Lina Al-Omari");
        await FinishedAsync(w, Now.AddHours(-1), stars: 5);
        await FinishedAsync(w, Now.AddHours(-1), stars: 4, words: "   ");
        await FinishedAsync(w, Now.AddDays(-1), stars: 5, words: "Yesterday.");
        Assert.Null((await DayAsync(w.Manager)).Words);

        await FinishedAsync(w, Now.AddMinutes(-30), stars: 2, words: " It took too long. ");
        Assert.Equal(new ResidentWords("It took too long.", 2, "Lina", w.Team.Name), (await DayAsync(w.Manager)).Words);

        await ChangeAsync(db => db.UserSettings.Add(new UserSetting { UserId = w.Resident.Id, ShowFirstName = false }));
        Assert.Null((await DayAsync(w.Manager)).Words!.Name);
    }

    [Fact]
    public async Task The_road_takes_twenty_and_tomorrow_starts_with_the_nearest_deadlines()
    {
        var w = await SetUpWorldAsync();
        for (var i = 0; i < 22; i++) await FinishedAsync(w, Now.AddMinutes(-i));
        foreach (var hours in new[] { 30, -2, 5, 60 })
        {
            var order = await AddWorkOrderAsync(await AddReportAsync(w.City, w.Resident, w.Category, Statuses.ReportStage.Assigned), w.Team, w.Reviewer, Statuses.WorkOrderStatus.Assigned);
            await ChangeAsync(db => db.WorkOrders.Single(o => o.Id == order.Id).DueAt = Now.AddHours(hours));
        }

        var day = await DayAsync(w.Manager);
        Assert.Equal((20, 22, 2), (day.Jobs.Count, day.Total, day.More));
        Assert.Equal([-2.0, 5, 30], day.Tomorrow.Select(j => (j.DueAt - Now).TotalHours));
        Assert.Equal(4, day.StillOpen);
        var page = new DayEndPage(day, "Test", Now);
        Assert.Equal(("Late", "by 2 h", true), page.Due(day.Tomorrow[0]));
        Assert.Equal(("4:00 pm", "today", false), page.Due(day.Tomorrow[1]));
        Assert.Equal("Next deadlines", page.NextTitle);                                    // one is due at 4 pm today
        Assert.Equal("First thing tomorrow", new DayEndPage(day with { Tomorrow = [day.Tomorrow[0], day.Tomorrow[2]] }, "Test", Now).NextTitle);   // a late job changes nothing
        Assert.Equal("22 jobs finished today", page.Title);
        Assert.Equal("/admin/archive?outcome=fixed&days=1", page.Archive);
        Assert.Null(page.After);

        var old = new DayEndPage(await DayAsync(w.Supervisor, Monday.AddDays(-31)), "Test", Now);
        Assert.Equal("No jobs finished on 7 February", old.Title);
        Assert.Equal("/admin/archive?outcome=fixed&days=90&crews=mine", old.Archive);
        Assert.Equal("/admin/day-end?date=2098-02-08", old.After);
        Assert.Empty(old.Data.Tomorrow);
        Assert.Null(old.Data.StillOpen);
    }

    [Theory]
    [InlineData(1, 180, "M-30 76H193.5")]
    [InlineData(5, 180, "M-30 76H1070.7")]
    [InlineData(6, 330, "M-30 76H1130A75 75 0 0 1 1130 226H1070.7")]
    [InlineData(14, 480, "M-30 76H1130A75 75 0 0 1 1130 226H150A75 75 0 0 0 150 376H851.4")]
    public void The_road_goes_there_and_back_until_the_last_job(int jobs, int height, string road)
    {
        var drawn = new DayRoad(jobs);
        Assert.Equal((height, road), (drawn.Height, drawn.Done));
    }

    // ---- the numbers of one crew ----

    [Fact]
    public async Task Under_five_jobs_there_is_no_percent_for_the_crew_and_none_for_the_city()
    {
        var w = await SetUpWorldAsync();
        var other = await OtherCrewAsync(w);
        for (var i = 0; i < 4; i++) await FinishedAsync(w, Now.AddDays(-i), stars: 5);
        await FinishedAsync(w, Now.AddDays(-31));                                      // too old

        async Task<CrewFigures> Crew(Team t) => await SignedIn(w.Manager).GetRequiredService<ICrewFigureService>().GetAsync(t.Id);
        var few = await Crew(w.Team);
        Assert.Equal((4, null, null), (few.OnTime.Total, few.OnTime.Percent, few.CityOnTime.Percent));
        Assert.Equal((4, null), (few.Rating.Total, few.Rating.Average));
        Assert.False(few.Times.Enough);

        await FinishedAsync(w, Now, -5, other, sentBack: true, stars: 1);
        few = await Crew(w.Team);
        Assert.Null(few.OnTime.Percent);                                                // still four of this crew
        Assert.Equal((80, 80), (few.CityOnTime.Percent, few.CityFirstTime.Percent));   // and five in the city
        Assert.Equal(4.2, few.CityRating.Average);

        await FinishedAsync(w, Now, -5);
        var enough = await Crew(w.Team);
        Assert.Equal((80, 100), (enough.OnTime.Percent, enough.FirstTime.Percent));
        Assert.Equal((14, 5), (enough.Days.Count, enough.Finished));
        Assert.Equal([1, 1, 1, 2], enough.Days.TakeLast(4).Select(d => d.Jobs));
        var dashboard = await SignedIn(w.Manager).GetRequiredService<IDashboardService>().GetFiguresAsync();
        Assert.Equal(Math.Round(dashboard.OnTimePercent!.Value, MidpointRounding.AwayFromZero), enough.CityOnTime.Percent!.Value);
    }

    private static SavedStep Step(string step, int minute) => new(1, step, new DateTime(2098, 3, 10).AddMinutes(minute));

    [Fact]
    public void The_time_of_a_job_counts_saved_steps_only()
    {
        // Set out, paused for an emergency, set out again, worked, sent back, corrected.
        var times = CrewFigureService.TimesOf([Step("assigned", 0), Step("on_way", 10), Step("reassigned", 40), Step("on_way", 100), Step("arrived", 115), Step("in_progress", 121),
            Step("submitted", 181), Step("in_progress", 300), Step("submitted", 320), Step("submitted", 900)])!;
        Assert.Equal((15, 6, 80), (times.OnTheWay.TotalMinutes, times.OnSite.TotalMinutes, times.Working.TotalMinutes));

        Assert.Null(CrewFigureService.TimesOf([Step("on_way", 0), Step("in_progress", 20), Step("submitted", 60)]));   // "Arrived" was never saved
    }

    [Fact]
    public async Task The_usual_time_is_the_middle_job()
    {
        var w = await SetUpWorldAsync();
        foreach (var work in new[] { 30, 40, 50, 60, 900 })
        {
            var order = await FinishedAsync(w, Now.AddHours(-1));
            await ChangeAsync(db =>
            {
                var at = Now.AddDays(-1);
                foreach (var (step, minute) in new[] { ("on_way", 0), ("arrived", 20), ("in_progress", 25), ("submitted", 25 + work) })
                    db.WorkOrderEvents.Add(new WorkOrderEvent { WorkOrderId = order.Id, ActorId = w.Leader.Id, Step = step, CreatedAt = at.AddMinutes(minute) });
            });
        }
        var times = (await Get<ICrewFigureService>().GetAsync(w.Team.Id)).Times;
        Assert.True(times.Enough);
        Assert.Equal((5, 20, 5, 50), (times.Jobs, times.OnTheWay.TotalMinutes, times.OnSite.TotalMinutes, times.Working.TotalMinutes));
    }
}
