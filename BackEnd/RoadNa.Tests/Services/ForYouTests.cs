using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using RoadNa.Web.Areas.Admin.Controllers;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.ForYou;

namespace RoadNa.Tests.Services;

/// <summary>"For you" on the dashboard: the rules that choose, and what is never counted, kept or shown to somebody else.</summary>
public class ForYouTests : ServiceTest
{
    private const string Manager = Statuses.AppUserRole.Manager, Page = Statuses.UserActivityKind.Page, Subject = Statuses.UserActivityKind.Subject;
    private DateOnly Week => ForYouCards.WeekOf(Clock.GetUtcNow().UtcDateTime);

    private UserActivity Row(string kind, string name, int times, int weeksAgo = 0, string role = Manager, AppUser? person = null, int city = 0) =>
        new() { UserId = person?.Id ?? 0, MunicipalityId = person?.MunicipalityId ?? city, Role = role, WeekStart = Week.AddDays(-7 * weeksAgo), Kind = kind, Name = name, Times = times };

    private static string[] Keys(IEnumerable<ForYouPick> order) => order.Take(3).Select(p => p.Card.Key).ToArray();

    // ---------- The rules ----------
    [Fact]
    public void The_most_used_come_first_and_say_why()
    {
        var (order, learned) = ForYouCards.Rank(Manager, [Row(Page, "archive", 14, 3), Row(Subject, "money", 5), Row(Page, "sla-orders", 4), Row(Page, "sla-orders", 2, 2)], Week);
        Assert.True(learned);
        Assert.Equal(["money", "fixed", "late"], Keys(order));   // a question counts three times
        Assert.Equal("You asked the AI about money 5 times.", order[0].Why);
        Assert.Equal("You opened Archive 14 times.", order[1].Why);
        Assert.Equal("You opened Deadlines 6 times.", order[2].Why);
    }

    [Fact]
    public void In_the_first_two_weeks_or_with_little_use_the_usual_three_stand_there()
    {
        var (order, learned) = ForYouCards.Rank(Manager, [Row(Page, "archive", 40, 1)], Week);
        Assert.False(learned);
        Assert.Equal(ForYouCards.Usual(Manager), Keys(order));
        Assert.All(order.Take(3), p => Assert.Equal("Usual for a manager.", p.Why));

        Assert.False(ForYouCards.Rank(Manager, [Row(Page, "archive", 9, 3)], Week).Learned);
        Assert.False(ForYouCards.Rank(Manager, [], Week).Learned);
    }

    [Fact]
    public void Only_the_last_four_weeks_count()
    {
        var (order, _) = ForYouCards.Rank(Manager, [Row(Page, "archive", 50, 4), Row(Page, "heatmap", 10, 3)], Week);
        Assert.Equal("areas", order[0].Card.Key);
        Assert.Equal("Usual for a manager.", order.First(p => p.Card.Key == "late").Why);
        Assert.DoesNotContain(order, p => p.Why.Contains("Archive"));
    }

    [Fact]
    public void What_somebody_did_in_another_role_does_not_count()
    {
        var (order, learned) = ForYouCards.Rank(Statuses.AppUserRole.Supervisor, [Row(Page, "finance", 60, 5)], Week);
        Assert.False(learned);
        Assert.Equal(ForYouCards.Usual(Statuses.AppUserRole.Supervisor), Keys(order));
        Assert.DoesNotContain(order, p => p.Card.Key is "money" or "votes" or "areas");
    }

    /// <summary>The roles of a card are the roles of its real page, so a card can never lead to a closed door.</summary>
    [Fact]
    public void Every_card_is_for_exactly_the_roles_of_its_page()
    {
        foreach (var card in ForYouCards.All)
        {
            var name = string.Concat(card.Href.Split('/')[^1].Split('-').Select(p => char.ToUpperInvariant(p[0]) + p[1..])) + "Controller";
            var controller = typeof(DashboardController).Assembly.GetTypes().Single(t => t.Name == name && t.Namespace == typeof(DashboardController).Namespace);
            var allowed = controller.GetCustomAttribute<AuthorizeAttribute>()!.Roles!.Split(',').Where(r => r != Statuses.AppUserRole.Admin);
            Assert.Equal(allowed.Order(), card.Roles.Order());
            Assert.All(card.Pages, p => Assert.Contains(p, ForYouCards.Pages.Keys));
        }
        foreach (var role in new[] { Manager, Statuses.AppUserRole.Supervisor, Statuses.AppUserRole.Admin })
            Assert.All(ForYouCards.Usual(role), key => Assert.True(ForYouCards.MayOpen(ForYouCards.All.Single(c => c.Key == key), role)));
    }

    [Theory]
    [InlineData("Which jobs are late?", "late")]
    [InlineData("How much money is left for Roads?", "money")]
    [InlineData("Who may see a related template?", null)]     // "late" inside a word is not the word
    [InlineData("What is the volunteer policy?", "offers")]
    [InlineData("How does voting work?", "votes")]
    [InlineData("What if no crew is free?", "crews")]
    [InlineData("كم بقي من ميزانية الطرق؟", "money")]
    [InlineData("ما هي سياسة التطوع؟", "offers")]
    [InlineData("Hello", null)]
    public void A_question_becomes_the_name_of_a_subject(string question, string? subject) => Assert.Equal(subject, ForYouCards.SubjectOf(question));

    [Theory]
    [InlineData("Start with the oldest one.", true)]
    [InlineData("Look at the 3 oldest.", false)]
    [InlineData("Most of the budget (80%) is gone.", false)]
    [InlineData("", false)]
    public void A_sentence_with_a_number_is_not_used(string text, bool good) => Assert.Equal(good, ForYouService.IsShortAndPlain(text));

    // ---------- Counting ----------
    [Fact]
    public async Task It_counts_pages_and_subjects_and_never_the_words()
    {
        var w = await SetUpWorldAsync();
        var me = SignedIn(w.Manager);
        var counter = me.GetRequiredService<IActivityCounter>();
        await counter.CountPageAsync("finance");
        await counter.CountPageAsync("finance");
        await counter.CountPageAsync("dashboard");       // not a page behind a card
        Ai.Chat = new AiChatReply("Yes.", []);
        Assert.True((await me.GetRequiredService<IChatService>().AskAsync(w.Manager.Id, null, "Is the secret budget of Roads spent?")).Succeeded);

        var rows = await SignedIn(w.Manager).GetRequiredService<IUserActivityRepository>().ListAsync();
        Assert.Equal([(Page, "finance", 2), (Subject, "money", 1)], rows.OrderBy(r => r.Kind).Select(r => (r.Kind, r.Name, r.Times)));
        Assert.All(rows, r => Assert.Equal(Week, r.WeekStart));
    }

    [Fact]
    public async Task Off_means_nothing_is_counted()
    {
        var w = await SetUpWorldAsync();
        var me = SignedIn(w.Manager);
        var forYou = me.GetRequiredService<IForYouService>();
        Assert.True((await forYou.TurnAsync(false)).Succeeded);
        await me.GetRequiredService<IActivityCounter>().CountPageAsync("finance");
        await me.GetRequiredService<IChatService>().AskAsync(w.Manager.Id, null, "Is the budget spent?");
        Assert.Empty(await me.GetRequiredService<IUserActivityRepository>().ListAsync());
        var page = await forYou.GetAsync();
        Assert.False(page!.On);
        Assert.Empty(page.Tiles);
        Assert.Empty(await forYou.ListSubjectsAsync());

        await forYou.TurnAsync(true);
        await me.GetRequiredService<IActivityCounter>().CountPageAsync("finance");
        Assert.Single(await me.GetRequiredService<IUserActivityRepository>().ListAsync());
    }

    [Fact]
    public async Task Nobody_is_counted_who_has_no_switch_to_stop_it()
    {
        var w = await SetUpWorldAsync();
        foreach (var person in new[] { w.Reviewer, w.Leader, w.Member, w.Resident })
        {
            var me = SignedIn(person);
            await me.GetRequiredService<IActivityCounter>().CountPageAsync("review-assign");
            await me.GetRequiredService<IActivityCounter>().CountQuestionAsync("Is the budget spent?");
            Assert.Empty(await Services.GetRequiredService<IUserActivityRepository>().ListAsync(a => a.UserId == person.Id));
        }

        // Counts from before this rule are not used either
        var reviewer = SignedIn(w.Reviewer);
        reviewer.GetRequiredService<IUserActivityRepository>().Add(Row(Page, "archive", 3, role: Statuses.AppUserRole.Reviewer, person: w.Reviewer));
        await reviewer.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Assert.Empty(await reviewer.GetRequiredService<IForYouService>().ListSubjectsAsync());
    }

    [Fact]
    public async Task Forget_leaves_no_row()
    {
        var w = await SetUpWorldAsync();
        var me = SignedIn(w.Manager);
        var forYou = me.GetRequiredService<IForYouService>();
        await me.GetRequiredService<IActivityCounter>().CountPageAsync("finance");
        await forYou.ChooseAsync("money", Statuses.ForYouCardChoice.Always);
        Assert.True((await forYou.ForgetAsync()).Succeeded);
        Assert.Empty(await Services.GetRequiredService<IUserActivityRepository>().ListAsync(a => a.UserId == w.Manager.Id));
        Assert.Empty(await Services.GetRequiredService<IRepository<ForYouCard>>().ListAsync(c => c.UserId == w.Manager.Id));
    }

    [Fact]
    public async Task A_new_role_starts_again_from_nothing()
    {
        var w = await SetUpWorldAsync();
        var me = SignedIn(w.Manager);
        me.GetRequiredService<IUserActivityRepository>().Add(Row(Page, "crews", 30, 3, Statuses.AppUserRole.Supervisor, w.Manager));
        me.GetRequiredService<IRepository<ForYouCard>>().Add(new ForYouCard { UserId = w.Manager.Id, MunicipalityId = w.City.Id, Card = "crews", Choice = Statuses.ForYouCardChoice.Always });
        await me.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        await me.GetRequiredService<IActivityCounter>().CountPageAsync("archive");
        Assert.Equal("archive", Assert.Single(await me.GetRequiredService<IUserActivityRepository>().ListAsync()).Name);
        Assert.Empty(await me.GetRequiredService<IRepository<ForYouCard>>().ListAsync());
    }

    // ---------- The card ----------
    [Fact]
    public async Task Pin_and_hide_work_at_once()
    {
        var w = await SetUpWorldAsync();
        var forYou = SignedIn(w.Manager).GetRequiredService<IForYouService>();
        Assert.Equal(["late", "money", "votes"], (await forYou.GetAsync())!.Tiles.Select(t => t.Key));

        await forYou.ChooseAsync("votes", Statuses.ForYouCardChoice.Always);
        await forYou.ChooseAsync("late", Statuses.ForYouCardChoice.Never);
        var page = (await forYou.GetAsync())!;
        Assert.Equal("votes", page.Tiles[0].Key);
        Assert.Equal("You pinned this.", page.Tiles[0].Why);
        Assert.Equal(3, page.Tiles.Count);
        Assert.DoesNotContain(page.Tiles, t => t.Key == "late");
        Assert.Equal(1, page.Hidden);

        await forYou.ShowAllAgainAsync();
        Assert.Equal(0, (await forYou.GetAsync())!.Hidden);
        await forYou.ChooseAsync("votes", null);
        Assert.Equal("late", (await forYou.GetAsync())!.Tiles[0].Key);
    }

    [Fact]
    public async Task Nobody_gets_a_card_of_a_page_their_role_may_not_open()
    {
        var w = await SetUpWorldAsync();
        var supervisor = SignedIn(w.Supervisor).GetRequiredService<IForYouService>();
        Assert.False((await supervisor.ChooseAsync("money", Statuses.ForYouCardChoice.Always)).Succeeded);
        Assert.False((await supervisor.ChooseAsync("nothing", null)).Succeeded);
        Assert.False((await supervisor.ChooseAsync("late", "sometimes")).Succeeded);
        Assert.Equal(["check", "late", "crews"], (await supervisor.GetAsync())!.Tiles.Select(t => t.Key));
        foreach (var person in new[] { w.Reviewer, w.Leader, w.Member, w.Resident })
        {
            var none = SignedIn(person).GetRequiredService<IForYouService>();
            Assert.Null(await none.GetAsync());
            Assert.False((await none.ChooseAsync("late", null)).Succeeded);
        }
    }

    [Fact]
    public async Task Somebody_else_in_the_city_sees_nothing_of_it()
    {
        var w = await SetUpWorldAsync();
        await SignedIn(w.Supervisor).GetRequiredService<IActivityCounter>().CountPageAsync("crews");
        await SignedIn(w.Supervisor).GetRequiredService<IForYouService>().ChooseAsync("crews", Statuses.ForYouCardChoice.Always);
        var manager = SignedIn(w.Manager);
        Assert.Empty(await manager.GetRequiredService<IUserActivityRepository>().ListAsync());
        Assert.Empty(await manager.GetRequiredService<IRepository<ForYouCard>>().ListAsync());
        await manager.GetRequiredService<IForYouService>().ForgetAsync();   // and cannot delete it
        Assert.Single(await SignedIn(w.Supervisor).GetRequiredService<IUserActivityRepository>().ListAsync());
    }

    [Fact]
    public async Task Every_card_reads_a_live_number()
    {
        var w = await SetUpWorldAsync();
        var numbers = SignedIn(w.Manager).GetRequiredService<IForYouNumbers>();
        foreach (var card in ForYouCards.All)
        {
            var (value, text) = await numbers.ReadAsync(card.Key, w.City.Id);
            Assert.NotEmpty(value);
            Assert.EndsWith(".", text);
        }
    }

    // ---------- Once a week ----------
    [Fact]
    public async Task The_worker_chooses_once_a_week_and_old_counts_are_deleted()
    {
        var w = await SetUpWorldAsync();
        var activity = Services.GetRequiredService<IUserActivityRepository>();
        activity.AddRange([Row(Page, "archive", 12, 3, person: w.Manager), Row(Page, "heatmap", 4, 0, person: w.Manager), Row(Page, "finance", 90, 9, person: w.Manager),
            Row(Page, "finance", 90, 8, person: w.Manager), Row(Page, "crews", 2, 0, Statuses.AppUserRole.Supervisor, w.Supervisor)]);
        await Services.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Ai.ForYou = new AiForYouReply(new() { ["fixed"] = "Look at the newest repairs first.", ["areas"] = "See the 5 worst streets.", ["money"] = "Not one of the three." });

        await Services.GetRequiredService<IForYouService>().ChooseWeekAsync(w.City.Id);
        var saved = await Services.GetRequiredService<IRepository<ForYouCard>>().ListAsync(c => c.MunicipalityId == w.City.Id);
        Assert.All(saved, c => Assert.Equal(w.Manager.Id, c.UserId));        // the supervisor did too little: the usual three, nothing saved
        Assert.Equal(["fixed", "areas", "late"], saved.OrderBy(c => c.Place).Select(c => c.Card));
        Assert.Equal("Look at the newest repairs first.", saved.Single(c => c.Card == "fixed").Sentence);
        Assert.Null(saved.Single(c => c.Card == "areas").Sentence);          // it had a number
        Assert.DoesNotContain(await activity.ListAsync(a => a.MunicipalityId == w.City.Id), a => a.WeekStart < Week.AddDays(-56));
        Assert.DoesNotContain(Ai.LastForYou!.Cards, c => c.About.Any(char.IsDigit));

        // The same three all week, also when the person does something else now
        var me = SignedIn(w.Manager);
        me.GetRequiredService<IUserActivityRepository>().Add(Row(Subject, "votes", 40, 0, person: w.Manager));
        await me.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        var page = (await me.GetRequiredService<IForYouService>().GetAsync())!;
        Assert.True(page.Learned);
        Assert.Equal(["fixed", "areas", "late"], page.Tiles.Select(t => t.Key));
        Assert.Equal("Look at the newest repairs first.", page.Tiles[0].Sentence);
    }

    [Fact]
    public async Task The_chat_starts_with_the_subjects_somebody_uses_most()
    {
        var w = await SetUpWorldAsync();
        var me = SignedIn(w.Manager);
        me.GetRequiredService<IUserActivityRepository>().AddRange([Row(Page, "archive", 3, person: w.Manager), Row(Subject, "money", 5, person: w.Manager), Row(Page, "finance", 1, person: w.Manager)]);
        await me.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        Assert.Equal(["money", "fixed"], await me.GetRequiredService<IForYouService>().ListSubjectsAsync());
        Assert.Empty(await SignedIn(w.Resident).GetRequiredService<IForYouService>().ListSubjectsAsync());
    }
}
