using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Briefings;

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
        Assert.Equal((there.Title, there.Why, there.When), (here.Title, here.Why, here.When));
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
        Assert.StartsWith("The job that is late the longest", step.Why);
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
    public async Task A_new_analysis_is_due_after_a_day_and_the_old_one_is_kept()
    {
        var w = await WorldAsync();
        await AssignedJobAsync(w);
        Ai.Briefing = Reply();
        Assert.True(await Briefings.IsDueAsync(w.City.Id));
        await Briefings.WriteAsync(w.City.Id);

        Clock.Advance(TimeSpan.FromHours(23));
        Assert.False(await Briefings.IsDueAsync(w.City.Id));
        Clock.Advance(TimeSpan.FromHours(1));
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
        Assert.Equal("Something here needs action today", plain.Part!.Headline);
        Assert.Single(plain.Today);

        Clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True(await Briefings.IsDueAsync(w.City.Id));
        Ai.Briefing = Reply();
        await Briefings.WriteAsync(w.City.Id);
        Assert.True(Assert.Single(Fresh().AiBriefings.Where(b => b.MunicipalityId == w.City.Id)).ByModel);
    }
}
