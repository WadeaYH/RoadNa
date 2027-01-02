using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Figures;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Work;

namespace RoadNa.Tests.Services;

/// <summary>The daily analysis: one saved text per city, shown in parts, so no two cards can disagree.</summary>
public class BriefingServiceTests : ServiceTest
{
    // The services work inside one city as one role, like a signed-in person (set before the first Get).
    private ICurrentUser me = new FakeCurrentUser();

    protected override void AddMoreServices(IServiceCollection services)
    {
        new BriefingModule().Register(services, new ConfigurationBuilder().Build());
        services.AddSingleton(As(me));
        services.AddScoped<ICurrentUser>(_ => me);
    }

    private async Task<World> WorldAsync(string role = Statuses.AppUserRole.Manager)
    {
        var w = await SetUpWorldAsync();
        me = new FakeCurrentUser(w.City.Id, role, w.Manager.Id);
        return w;
    }

    private IBriefingService Briefings => Get<IBriefingService>();

    private static AiBriefingReply Reply(params AiBriefingStep[] steps) => new(true, "local-test",
        new()
        {
            ["operations"] = new("One crew is behind", "The queue waits for the only crew."),
            ["deadlines"] = new("The pothole is late", "The job passed its deadline."),
        }, [.. steps]);

    [Fact]
    public async Task A_city_without_data_does_not_call_the_model_and_says_so()
    {
        var w = await WorldAsync();
        Assert.Equal(BriefingState.Preparing, (await Briefings.GetCardAsync(BriefingSections.Operations))!.State);

        await Briefings.WriteAsync(w.City.Id);

        Assert.Null(Ai.LastBriefing);
        foreach (var s in BriefingSections.All) Assert.Equal(BriefingState.NoData, (await Briefings.GetCardAsync(s.Key))!.State);
    }

    [Fact]
    public async Task A_late_job_is_urgent_and_the_step_matches_its_real_status()
    {
        var w = await WorldAsync();
        var job = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));

        await Briefings.WriteAsync(w.City.Id);

        var facts = Ai.LastBriefing!.Sections.Single(s => s.Key == "deadlines").Facts;
        Assert.Contains("The only open job is past its deadline.", facts[0].Text);
        Assert.Equal(BriefingLevel.Urgent, facts[1].Level);
        Assert.Contains("already assigned to", facts[1].Text);
        Assert.StartsWith("Finish RN-", facts[1].Next);

        await SubmitJobAsync(w, job.OrderId);
        await Briefings.WriteAsync(w.City.Id);
        Assert.StartsWith("Check the finished work", Ai.LastBriefing!.Sections.Single(s => s.Key == "deadlines").Facts[1].Next);
    }

    [Fact]
    public async Task Two_cards_show_the_same_step_with_the_same_words()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        Ai.Briefing = Reply(new AiBriefingStep("ignored", "Residents were promised a repair.", "this_month", ["D2"]));

        await Briefings.WriteAsync(w.City.Id);

        var dashboard = (await Briefings.GetCardAsync(BriefingSections.Operations))!;
        var deadlines = (await Briefings.GetCardAsync(BriefingSections.Deadlines))!;
        var here = Assert.Single(dashboard.Steps);
        var there = Assert.Single(deadlines.Steps);
        Assert.Equal((there.Title, there.Benefit, there.Fact, there.When), (here.Title, here.Benefit, here.Fact, here.When));
        Assert.Equal("today", here.When);                       // from the fact's level, not from the model
        Assert.StartsWith("Finish RN-", here.Title);            // from the rules, not from the model
        Assert.Equal("/admin/sla-orders", here.Href);
        Assert.Null(there.Href);
        Assert.Equal(BriefingLevel.Urgent, dashboard.Level);
        Assert.Equal("The pothole is late", deadlines.Part!.Headline);
        Assert.Equal(dashboard.WrittenAt, deadlines.WrittenAt);
    }

    [Fact]
    public async Task A_step_the_model_forgets_is_still_shown_with_its_fact()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        Ai.Briefing = Reply();                                  // text only, no steps

        await Briefings.WriteAsync(w.City.Id);

        var step = Assert.Single((await Briefings.GetCardAsync(BriefingSections.Deadlines))!.Today);
        Assert.StartsWith("Finish RN-", step.Title);
        Assert.Equal("", step.Benefit);
        Assert.StartsWith("The job that is late the longest", step.Fact);
    }

    [Fact]
    public async Task Money_never_reaches_a_supervisor()
    {
        var w = await WorldAsync(Statuses.AppUserRole.Supervisor);
        await using (var db = As())
        {
            db.Budgets.Add(new Budget { DepartmentId = w.Department.Id, Year = 2098, Amount = 0.01m });
            await db.SaveChangesAsync();
        }
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);

        Assert.Contains(Ai.LastBriefing!.Sections, s => s.Key == "money");
        Assert.Null(await Briefings.GetCardAsync(BriefingSections.Money));
        Assert.Null(await Briefings.GetCardAsync(BriefingSections.Places));
        Assert.DoesNotContain((await Briefings.GetCardAsync(BriefingSections.Operations))!.Steps, s => s.Href == "/admin/finance");
    }

    [Fact]
    public async Task A_new_analysis_is_due_at_six_in_the_morning_and_the_old_one_is_kept()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        Assert.True(await Briefings.IsDueAsync(w.City.Id));
        await Briefings.WriteAsync(w.City.Id);

        Clock.Advance(new TimeSpan(18, 59, 0));                 // written at 11:00 am in Jordan, now 5:59 am the next day
        Assert.False(await Briefings.IsDueAsync(w.City.Id));
        Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(await Briefings.IsDueAsync(w.City.Id));

        await Briefings.WriteAsync(w.City.Id);
        Assert.Equal(2, Fresh().AiBriefings.Count(b => b.MunicipalityId == w.City.Id));
    }

    [Fact]
    public async Task Without_the_model_the_plain_figures_are_shown_and_replaced_soon()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        await Briefings.WriteAsync(w.City.Id);

        var plain = (await Briefings.GetCardAsync(BriefingSections.Deadlines))!;
        Assert.False(plain.ByModel);
        Assert.Equal("Something here needs action", plain.Part!.Headline);
        Assert.Single(plain.Today);

        Clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True(await Briefings.IsDueAsync(w.City.Id));
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Assert.True(Assert.Single(Fresh().AiBriefings.Where(b => b.MunicipalityId == w.City.Id)).ByModel);
    }

    // ---- the card follows the day ----

    private async Task<BriefingCard> CardAsync(string section) => (await Briefings.GetCardAsync(section))!;

    /// <summary>A report that waits for the reviewer.</summary>
    private async Task<(int Id, string Reference)> WaitingReportAsync(World w, decimal lat, string title)
    {
        var r = (await Get<IReportService>().CreateAsync(w.Resident.Id, Spot(title, "It is getting worse.", lat, 35.8469m, w.Category.Id))).Value;
        return (r.Id, r.Reference);
    }

    [Fact]
    public async Task A_finished_step_ticks_itself_off_without_the_model()
    {
        var w = await WorldAsync();
        var job = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        Ai.Briefing = Reply(new AiBriefingStep("ignored", "Residents were promised a repair.", "today", ["D2"]));
        await Briefings.WriteAsync(w.City.Id);
        var before = await CardAsync(BriefingSections.Deadlines);
        Assert.Null(Assert.Single(before.Steps).Done);
        Assert.Equal("The pothole is late", before.Part!.Headline);

        var asked = Ai.LastBriefing;
        await SubmitJobAsync(w, job.OrderId);
        var after = await CardAsync(BriefingSections.Deadlines);

        Assert.Same(asked, Ai.LastBriefing);          // the model was not asked again
        var step = Assert.Single(after.Steps);
        Assert.Equal("The crew finished it. Now it waits for a check.", step.Done);
        Assert.Equal(before.Steps[0].Fact, step.Fact);          // "Why?" keeps the saved record
        Assert.Equal("The step for today is done", after.Part!.Headline);
        Assert.True(after.AllDone);
        Assert.Equal(BriefingLevel.Watch, after.Level);         // the job is still past its deadline
        Assert.EndsWith("The next analysis comes tomorrow at 6:00 am.", after.Part.Analysis);
        Assert.Equal(step.Done, Assert.Single((await CardAsync(BriefingSections.Operations)).Steps, s => s.Title == step.Title).Done);
    }

    [Fact]
    public async Task Another_late_job_does_not_make_an_open_step_look_done()
    {
        var w = await WorldAsync();
        var first = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromHours(3));
        await AssignedJobAsync(w, 32.5668m, "Broken kerb by the school");
        Clock.Advance(TimeSpan.FromDays(5));
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Assert.Null(Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today).Done);

        await SubmitJobAsync(w, first.OrderId);

        // Now the second job is the one that is late the longest, but the saved step was about the first.
        Assert.NotNull(Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today).Done);
    }

    [Fact]
    public async Task A_job_the_crew_gave_back_is_not_done()
    {
        var w = await WorldAsync();
        var job = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        await Briefings.WriteAsync(w.City.Id);
        await ChangeAsync(db =>
        {
            db.WorkOrders.Single(o => o.Id == job.OrderId).Status = Statuses.WorkOrderStatus.Returned;
            db.Reports.Single(r => r.Id == job.ReportId).Stage = Statuses.ReportStage.Waiting;
        });

        Assert.Null(Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today).Done);
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Manager, "Decide on RN-", "Your decisions", "/admin/dashboard#escalated")]
    [InlineData(Statuses.AppUserRole.Supervisor, "Get the manager's decision on RN-", null, null)]
    [InlineData(Statuses.AppUserRole.Admin, "Get the manager's decision on RN-", null, null)]
    public async Task An_escalated_job_asks_each_role_in_its_own_words_and_ends_when_the_manager_decides(string role, string words, string? page, string? href)
    {
        var w = await WorldAsync(role);
        var job = await AssignedJobAsync(w);
        Clock.Advance(TimeSpan.FromDays(5));
        await Briefings.WriteAsync(w.City.Id);
        Assert.True((await Get<IEscalationService>().RaiseAsync(job.OrderId, w.Supervisor.Id, "The crew has no asphalt left.")).Succeeded);
        Assert.Equal("It is escalated to the manager.", Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today).Done);

        await Briefings.WriteAsync(w.City.Id);
        var step = Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today);
        Assert.StartsWith(words, step.Title);
        Assert.Equal((page, href), (step.PageName, step.Href));
        Assert.Null(step.Done);

        var raised = Fresh().Escalations.Single(e => e.WorkOrderId == job.OrderId);
        Assert.True((await Get<IEscalationService>().DecideAsync(raised.Id, w.Manager.Id, Statuses.EscalationDecisionChoice.CallHelp, "Sending two people.")).Succeeded);
        Assert.Equal("The manager decided.", Assert.Single((await CardAsync(BriefingSections.Deadlines)).Today).Done);
    }

    [Fact]
    public async Task The_headline_counts_what_is_done_and_names_the_next_step()
    {
        var w = await WorldAsync();
        var job = await AssignedJobAsync(w);
        await WaitingReportAsync(w, 32.5768m, "Traffic signal stuck on red");
        Clock.Advance(TimeSpan.FromDays(8));
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        await SubmitJobAsync(w, job.OrderId);

        var card = await CardAsync(BriefingSections.Operations);

        Assert.Equal((1, 2), (card.Today.Count(s => s.Done is not null), card.Today.Count()));
        Assert.StartsWith("One step done. Next, get RN-", card.Part!.Headline);
        Assert.EndsWith("The queue waits for the only crew.", card.Part.Analysis);
        Assert.Equal(BriefingLevel.Urgent, card.Level);
    }

    [Fact]
    public void Only_three_steps_are_for_today_and_none_is_lost()
    {
        BriefingAction Step(string id, string when) => new("deadlines", id, id, "", when);
        var plan = BriefingProgress.Plan([Step("a", "today"), Step("b", "this_week"), Step("c", "today"), Step("d", "today"), Step("e", "today"), Step("f", "today")]);

        Assert.Equal(["a", "c", "d"], plan.Where(a => a.When == "today").Select(a => a.FactId));
        Assert.Equal(["e", "f", "b"], plan.Where(a => a.When == "this_week").Select(a => a.FactId));
    }

    [Fact]
    public async Task Two_figures_that_read_the_same_have_no_arrow()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Clock.Advance(TimeSpan.FromDays(1));
        await Briefings.WriteAsync(w.City.Id);
        await using var db = As();
        var rows = await db.AiBriefings.IgnoreQueryFilters().OrderBy(b => b.GeneratedAt).ToListAsync();
        var json = System.Text.Json.Nodes.JsonNode.Parse(rows[0].Content)!;
        var old = json["parts"]!.AsArray().Single(p => (string?)p!["figures"]!["key"] == "deadlines")!["figures"]!["metrics"]!.AsArray();
        var now = (await CardAsync(BriefingSections.Deadlines)).Numbers;
        for (var i = 0; i < now.Count; i++) { old[i]!["value"] = now[i].Metric.Value; old[i]!["number"] = 0.4m; }   // the same text, another amount behind it
        rows[0].Content = json.ToJsonString();
        await db.SaveChangesAsync();

        var card = await CardAsync(BriefingSections.Deadlines);
        Assert.Contains(card.Numbers, n => n.Was is not null);
        Assert.All(card.Numbers, n => Assert.Null(n.Up));
    }

    [Fact]
    public async Task Figures_are_compared_only_with_an_ai_analysis_of_an_earlier_day()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Clock.Advance(TimeSpan.FromHours(1));
        await Briefings.WriteAsync(w.City.Id);                  // twice on one day: nothing to compare with
        var today = await CardAsync(BriefingSections.Deadlines);
        Assert.Null(today.ComparedWith);
        Assert.Equal(3, today.Numbers.Count);
        Assert.All(today.Numbers, n => Assert.Null(n.Was));

        Clock.Advance(TimeSpan.FromDays(3));
        await Briefings.WriteAsync(w.City.Id);
        var later = await CardAsync(BriefingSections.Deadlines);

        Assert.NotNull(later.ComparedWith);
        var late = later.Numbers[0];
        Assert.Equal(("1", "0", true, "bad"), (late.Metric.Value, late.Was, late.Up, late.Tone));
    }

    [Fact]
    public async Task Money_of_the_new_year_is_never_compared_with_the_old_year()
    {
        var w = await WorldAsync();
        await using (var db = As())
        {
            db.Budgets.AddRange(new Budget { DepartmentId = w.Department.Id, Year = 2098, Amount = 9000 }, new Budget { DepartmentId = w.Department.Id, Year = 2099, Amount = 5000 });
            await db.SaveChangesAsync();
        }
        Ai.Briefing = Reply();
        Ai.Briefing.Sections[BriefingSections.Money] = new("Going well", "Nothing is spent.");
        Clock.Advance(new DateTime(2098, 12, 29, 6, 0, 0, DateTimeKind.Utc) - Clock.GetUtcNow().UtcDateTime);
        await Briefings.WriteAsync(w.City.Id);
        Clock.Advance(TimeSpan.FromDays(1));
        await Briefings.WriteAsync(w.City.Id);
        Assert.Contains((await CardAsync(BriefingSections.Money)).Numbers, n => n.Was is not null);   // one day later in the same year

        // 1 January 2099, 1:00 am in Jordan. It is still 2098 in UTC.
        Clock.Advance(new DateTime(2098, 12, 31, 22, 0, 0, DateTimeKind.Utc) - Clock.GetUtcNow().UtcDateTime);
        await Briefings.WriteAsync(w.City.Id);
        var card = await CardAsync(BriefingSections.Money);
        Assert.Contains(card.Numbers, n => n.Metric.Value == "5,000 JOD");
        Assert.All(card.Numbers, n => Assert.Null(n.Was));
        Assert.Null(card.ComparedWith);
    }

    [Fact]
    public async Task The_text_uses_the_same_week_as_the_dashboard_and_no_percentage_from_too_few()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        await Briefings.WriteAsync(w.City.Id);

        var facts = Ai.LastBriefing!.Sections.Single(s => s.Key == "operations").Facts;
        var trends = await Get<ITrendService>().GetAsync();
        var week = facts.Single(f => f.Id == "O4").Text;
        Assert.StartsWith($"In the last 7 days, today included, {trends.Received.ThisWeek} report", week);
        Assert.DoesNotContain("%", week);
        Assert.DoesNotContain(facts, f => f.Id == "O5");        // no ratings
        Assert.DoesNotContain(Ai.LastBriefing.Sections.SelectMany(s => s.Facts), f => f.Id is "D7" or "P3");
        Assert.Empty((await CardAsync(BriefingSections.Operations)).Part!.Figures.Bars);
        Assert.Empty((await CardAsync(BriefingSections.Places)).Part!.Figures.Bars);
    }

    [Fact]
    public async Task The_text_tells_what_each_crew_finished_yesterday()
    {
        var w = await WorldAsync();
        var job = await AssignedJobAsync(w);
        await SubmitJobAsync(w, job.OrderId);
        await Briefings.WriteAsync(w.City.Id);
        string Crews() => Ai.LastBriefing!.Sections.Single(s => s.Key == "operations").Facts.Single(f => f.Id == "O3").Text;
        Assert.Contains("finished no job yesterday", Crews());  // it was today

        Clock.Advance(TimeSpan.FromDays(1));
        await Briefings.WriteAsync(w.City.Id);
        Assert.Equal($"Yesterday the crews finished 1 job: {w.Team.Name} (1).", Crews());
    }

    [Theory]
    [InlineData(2, 59, 1)]      // 5:59 am in Jordan
    [InlineData(2, 57, 3)]
    [InlineData(3, 0, 5)]       // 6:00 am: just written, the next look is after five minutes
    [InlineData(12, 0, 5)]
    public void The_worker_wakes_up_at_six(int hour, int minute, int waits) =>
        Assert.Equal(TimeSpan.FromMinutes(waits), BriefingWorker.NextLook(new DateTime(2098, 3, 10, hour, minute, 0, DateTimeKind.Utc)));

    // ---------- "Refresh": two times from one 6:00 am to the next ----------
    private BriefingRefresh Refresh => Get<BriefingRefresh>();

    /// <summary>What the worker does with one press.</summary>
    private async Task WorkAsync()
    {
        var city = Refresh.Next()!.Value;
        Refresh.Done(city, await Briefings.WriteAsync(city, onlyByModel: true));
    }

    private Task<int> RowsAsync() => Fresh().AiBriefings.CountAsync();

    [Fact]
    public async Task The_manager_can_refresh_two_times_until_the_next_morning()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Assert.Contains("first", (await Briefings.RefreshAsync()).Error);        // nothing to refresh yet
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);                                   // the daily one does not count
        Assert.Equal(2, (await CardAsync(BriefingSections.Operations)).Again!.Left);

        for (var left = 1; left >= 0; left--)
        {
            Clock.Advance(TimeSpan.FromMinutes(5));
            Assert.True((await Briefings.RefreshAsync()).Succeeded);
            Assert.Equal("writing", (await Briefings.GetAgainAsync())!.State);
            Assert.Contains("already", (await Briefings.RefreshAsync()).Error);  // two managers, or pressed twice
            await WorkAsync();
            Assert.Equal((left, "ready"), ((await Briefings.GetAgainAsync())!.Left, (await Briefings.GetAgainAsync())!.State));
        }
        Assert.Contains("2 times today", (await Briefings.RefreshAsync()).Error);
        Assert.Null(Refresh.Next());
        Assert.Equal(3, await RowsAsync());

        Clock.Advance(TimeSpan.FromDays(1));
        await Briefings.WriteAsync(w.City.Id);
        Assert.Equal(2, (await Briefings.GetAgainAsync())!.Left);
    }

    [Fact]
    public async Task Without_an_answer_the_old_text_stays_and_the_press_does_not_count()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        var before = await CardAsync(BriefingSections.Operations);

        Clock.Advance(TimeSpan.FromMinutes(5));
        Ai.Briefing = null;
        Assert.True((await Briefings.RefreshAsync()).Succeeded);
        await WorkAsync();

        var after = await CardAsync(BriefingSections.Operations);
        Assert.Equal((before.WrittenAt, before.Part!.Headline, true), (after.WrittenAt, after.Part!.Headline, after.ByModel));
        Assert.Equal((2, "failed"), (after.Again!.Left, after.Again.State));
        Assert.True((await Briefings.RefreshAsync()).Succeeded);                 // and it can be pressed again
    }

    [Theory]
    [InlineData(Statuses.AppUserRole.Supervisor, false)]
    [InlineData(Statuses.AppUserRole.Reviewer, false)]
    [InlineData(Statuses.AppUserRole.Admin, true)]
    public async Task Only_the_manager_and_the_super_admin_can_refresh(string role, bool may)
    {
        var w = await WorldAsync(role);
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Assert.Equal(may, await Briefings.GetAgainAsync() is not null);
        Assert.Equal(may, (await Briefings.RefreshAsync()).Succeeded);
    }
}
