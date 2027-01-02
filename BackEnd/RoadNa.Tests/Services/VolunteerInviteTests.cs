using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Areas.Resident.ViewModels;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>The city invites people to an ad: who fits well, the group button, yes and no, the limit of three, seven days, full ads, and things.</summary>
public class VolunteerInviteTests : ServiceTest
{
    // The clock of a service test says Monday 10 March 2098. Saturday is the 15th.
    private static readonly DateOnly Saturday = new(2098, 3, 15);
    private static DateTime At(DateOnly day, int hour) => AmmanTime.ToUtc(day.ToDateTime(new TimeOnly(hour, 0)));
    private static readonly FreeTimeInput Saturdays = new(Kind: "repeat", Days: [6]);
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;
    private IVolunteerInviteService Invites => Get<IVolunteerInviteService>();
    private IVolunteerAdService Ads => Get<IVolunteerAdService>();

    private async Task<int> VolunteerAsync(World w, string name, string? skills = null, bool work = true, bool lend = false, World? home = null, World[]? alsoFor = null)
    {
        home ??= w;
        var person = await AddUserAsync(home.City);
        await ChangeAsync(db => db.Users.Single(u => u.Id == person.Id).FullName = name);
        if (await Get<IVolunteerPolicyService>().GetCurrentAsync(home.City.Id) is null) await Get<IVolunteerPolicyService>().PublishAsync(home.Manager.Id, "Volunteers work unpaid and follow the crew leader.", null);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(person.Id, name, null)).Succeeded);
        var saved = await Get<IVolunteerProfileService>().SaveAsync(person.Id, new ProfileInput(work, lend, skills, [Saturdays], [w.City.Id, .. (alsoFor ?? []).Select(x => x.City.Id)]));
        Assert.True(saved.Succeeded, saved.Error);
        return person.Id;
    }

    private async Task<int> AdAsync(World w, string title = "Plant 40 olive trees", string kind = "work", int spots = 10, DateOnly? day = null) =>
        (await Ads.PostAsync(w.Manager.Id, new NewAd(kind, title, "University Street", At(day ?? Saturday, 9), spots, null, At(day ?? Saturday, 12)))).Value.Id;

    private async Task<int> ThingAsync(World w, int owner, string what = "Ladders", DateOnly? back = null, string status = "new", bool received = false)
    {
        var offer = new VolunteerOffer
        {
            UserId = owner, MunicipalityId = w.City.Id, Kind = "resources", What = what, Status = status, CreatedAt = Now, ReceivedAt = received ? Now : null,
            Thing = new VolunteerThing { Type = "tools", Quantity = 2, Unit = "piece", Give = back is null, BackBy = back, Condition = "good", Delivery = "bring", Photos = [new() { PhotoUrl = "/uploads/a.jpg" }] },
            FreeTimes = [new FreeTime { Kind = "period", StartsOn = Saturday.AddDays(-2), EndsOn = Saturday.AddDays(20), CreatedAt = Now }],
        };
        await ChangeAsync(db => db.VolunteerOffers.Add(offer));
        return offer.Id;
    }

    private async Task<AdMatches> MatchesAsync(World w, int ad) => (await Get<IAdMatchService>().ListForCityAsync(w.City.Id)).Single(m => m.AdId == ad);
    private Task<bool> JudgeAsync(World w) => Get<IAdMatchService>().JudgeAsync(w.City.Id, default);
    private Task<VolunteerApplication> RowAsync(int ad, int user) => Fresh().VolunteerApplications.SingleAsync(a => a.AdId == ad && a.UserId == user);
    private async Task<ApplicantCard> OnAdAsync(World w, int ad, int user) => (await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Ads.Single(a => a.Ad.Id == ad).Applicants.Single(p => p.UserId == user);
    private async Task<ResidentBoard> BoardAsync(int user) => (await Get<IVolunteerBoardService>().GetResidentBoardAsync(user))!;
    private Task<List<Notification>> NotesAsync(int user, string kind) => Fresh().Notifications.Where(n => n.UserId == user && n.Kind == kind).ToListAsync();

    private async Task<int> InvitedAsync(World w, int ad, int user)
    {
        var sent = await Invites.InviteAsync(w.Manager.Id, ad, user);
        Assert.True(sent.Succeeded, sent.Error);
        return (await RowAsync(ad, user)).Id;
    }

    // ---------- Who fits well ----------

    [Fact]
    public async Task For_electric_work_only_the_judged_electrician_fits_well()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, "Electrician for the street lamps");
        var nothing = await VolunteerAsync(w, "Huda Smadi");
        var electrician = await VolunteerAsync(w, "Omar Tal", "Electrician for 12 years");
        var not = await VolunteerAsync(w, "Rami Odat", "I am not an electrician");

        // The AI is off: nobody fits well, but the same word still comes first.
        Assert.False(await JudgeAsync(w));
        var off = await MatchesAsync(w, ad);
        Assert.All(off.Best, b => Assert.False(b.FitsWell));
        Assert.Equal(nothing, off.Best[^1].UserId);
        Assert.False((await Invites.InviteTogetherAsync(w.Manager.Id, ad, [electrician, nothing, not])).Succeeded);

        Ai.Fit = item => item.Words.Contains("not an") ? "no" : item.Words.Contains("electrician") ? "check" : "no";
        Assert.True(await JudgeAsync(w));
        var on = Assert.Single((await MatchesAsync(w, ad)).Best);
        Assert.Equal((electrician, false, true), (on.UserId, on.FitsWell, on.CheckTraining));
        Assert.StartsWith("Electrician for 12 years.", on.Why);
        // The page may say what it likes: the server sends nothing to a group here. One by one works.
        Assert.False((await Invites.InviteTogetherAsync(w.Manager.Id, ad, [electrician, nothing, not])).Succeeded);
        Assert.Empty(Fresh().VolunteerApplications.Where(a => a.AdId == ad));
        await InvitedAsync(w, ad, electrician);
        Assert.Equal(electrician, (await Fresh().VolunteerApplications.SingleAsync(a => a.AdId == ad)).UserId);
    }

    [Theory]
    [InlineData("Repair the roof of the school", "Roofer, 5 years")]
    [InlineData("Fix the lamps in the garden", "Electrician")]
    public async Task For_trained_work_the_group_button_takes_nobody_also_beside_other_answers(string title, string skill)
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, title);
        var trained = await VolunteerAsync(w, "Omar Tal", skill);
        await VolunteerAsync(w, "Rami Odat", "Painter with a ladder");
        Ai.Fit = item => item.Words.Contains("ladder") ? "no" : "check";
        Assert.True(await JudgeAsync(w));
        var match = Assert.Single((await MatchesAsync(w, ad)).Best);
        Assert.Equal((trained, false, true), (match.UserId, match.FitsWell, match.CheckTraining));
        Assert.False((await Invites.InviteTogetherAsync(w.Manager.Id, ad, [trained])).Succeeded);
        // The volunteer still finds the ad and reads that it fits what they can do.
        Assert.True(Assert.Single((await BoardAsync(trained)).Fitting).Helps);
    }

    [Fact]
    public async Task Answers_of_older_rules_never_count_and_are_asked_again()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, "Fix the lamps in the garden");
        var electrician = await VolunteerAsync(w, "Omar Tal", "Electrician");
        await using (var old = Fresh())
        {
            old.VolunteerFits.Add(new VolunteerFit { AdId = ad, Kind = "person", Words = "electrician", Answer = "helps", Model = "qwen3.5:9B", JudgedAt = Now });
            await old.SaveChangesAsync();
        }

        var before = await MatchesAsync(w, ad);
        Assert.Equal((false, false), (before.Best.Single().FitsWell, before.Best.Single().CheckTraining));
        Assert.Equal(AdFitWait.Looking, before.Wait);
        // An AI service that was not started again still says yes: it is not heard, and nothing is saved.
        (Ai.Fit, Ai.FitRules) = (_ => "helps", "");
        Assert.False(await JudgeAsync(w));
        Assert.Empty(Fresh().VolunteerFits.Where(f => f.AdId == ad));
        Assert.False((await MatchesAsync(w, ad)).Best.Single().FitsWell);

        (Ai.Fit, Ai.FitRules) = (_ => "check", FitWords.Rules);
        Assert.True(await JudgeAsync(w));
        var saved = await Fresh().VolunteerFits.SingleAsync(f => f.AdId == ad);
        Assert.Equal(("check", "fake" + FitWords.Rules), (saved.Answer, saved.Model));
        Assert.True((await MatchesAsync(w, ad)).Best.Single(b => b.UserId == electrician).CheckTraining);
    }

    [Fact]
    public async Task Planting_trees_works_as_before()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w);
        var gardener = await VolunteerAsync(w, "Huda Smadi", "Gardener");
        var electrician = await VolunteerAsync(w, "Omar Tal", "Electrician");
        Ai.Fit = item => item.Words == "gardener" ? "helps" : "anyone";
        Assert.True(await JudgeAsync(w));
        Assert.All((await MatchesAsync(w, ad)).Best, b => Assert.Equal((true, false), (b.FitsWell, b.CheckTraining)));
        Assert.Equal(2, (await Invites.InviteTogetherAsync(w.Manager.Id, ad, [gardener, electrician])).Value.Sent);
    }

    [Fact]
    public async Task Somebody_the_AI_has_not_judged_yet_is_never_in_the_group()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w);
        var first = await VolunteerAsync(w, "Huda Smadi", "Gardener");
        Ai.Fit = _ => "helps";
        await JudgeAsync(w);
        var late = await VolunteerAsync(w, "Omar Tal", "Gardener and driver");
        var found = await MatchesAsync(w, ad);
        Assert.Equal((true, false), (found.Best.Single(b => b.UserId == first).FitsWell, found.Best.Single(b => b.UserId == late).FitsWell));
        Assert.Equal(AdFitWait.Looking, found.Wait);
        Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(AdFitWait.NoAnswer, (await MatchesAsync(w, ad)).Wait);
        Assert.Equal(1, (await Invites.InviteTogetherAsync(w.Manager.Id, ad, [first, late])).Value.Sent);
        await JudgeAsync(w);
        Assert.Equal(AdFitWait.None, (await MatchesAsync(w, ad)).Wait);
        Assert.True((await Invites.InviteTogetherAsync(w.Manager.Id, ad, [late])).Succeeded);
    }

    [Fact]
    public async Task The_worker_is_woken_by_a_new_ad_and_waits_no_minute()
    {
        var w = await SetUpWorldAsync();
        var signal = Get<AdFitSignal>();
        await signal.WaitAsync(TimeSpan.FromMilliseconds(1), default);
        var waiting = signal.WaitAsync(TimeSpan.FromMinutes(5), default);
        await AdAsync(w);
        Assert.Same(waiting, await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(5))));
    }

    // ---------- Yes, no, and what everybody sees ----------

    [Fact]
    public async Task A_yes_takes_a_place_at_once_and_the_manager_hears_it()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, spots: 2);
        var omar = await VolunteerAsync(w, "Omar Tal");
        var id = await InvitedAsync(w, ad, omar);

        var card = Assert.Single((await BoardAsync(omar)).Invites);
        Assert.Equal(("waiting", 2, "Plant 40 olive trees"), (card.State, card.Free, card.Ad.Title));
        Assert.Empty((await BoardAsync(omar)).Applications);
        Assert.Equal("waiting", (await OnAdAsync(w, ad, omar)).Invite);
        Assert.Equal("/resident/volunteer", NoteRow.From(Assert.Single(await NotesAsync(omar, NotificationKinds.VolunteerInvite))).Link);
        Assert.Empty((await MatchesAsync(w, ad)).Best);                       // invited people leave the list

        var stranger = await VolunteerAsync(w, "Huda Smadi");
        Assert.False((await Invites.AnswerAsync(id, stranger, true)).Succeeded);
        Assert.True((await Invites.AnswerAsync(id, omar, true)).Succeeded);
        Assert.Equal((Statuses.VolunteerApplicationStatus.Accepted, 1), ((await RowAsync(ad, omar)).Status, await Ads.SpotsLeftAsync(ad)));
        Assert.Contains("Omar Tal said yes", Assert.Single(await NotesAsync(w.Manager.Id, NotificationKinds.VolunteerAdAnswered)).Body);
        Assert.Equal("accepted", Assert.Single((await BoardAsync(omar)).Applications).Status);
        Assert.False((await Invites.AnswerAsync(id, omar, false)).Succeeded);   // answered is answered
        Assert.False((await Invites.TakeBackAsync(id, w.Manager.Id)).Succeeded);
    }

    [Fact]
    public async Task A_no_needs_no_reason_and_nobody_asks_again_but_they_can_still_join()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w);
        var omar = await VolunteerAsync(w, "Omar Tal");
        var id = await InvitedAsync(w, ad, omar);
        await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, "New rules for everybody who works at night.", "Night work");
        Assert.Equal(InviteRules.SignFirst, (await Invites.AnswerAsync(id, omar, true)).Error);
        Assert.True((await Invites.AnswerAsync(id, omar, false)).Succeeded);  // a no needs no signature
        await Get<IVolunteerPolicyService>().SignAsync(omar, "Omar Tal", null);

        var row = await OnAdAsync(w, ad, omar);
        Assert.Equal(("no", false), (row.Invite, row.InviteAgain));
        Assert.Contains("said no", (await Invites.InviteAsync(w.Manager.Id, ad, omar)).Error);
        Assert.Empty((await MatchesAsync(w, ad)).Best);

        var joined = await Ads.ApplyAsync(omar, ad, null);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Pending, joined.Value.Status);   // by themselves: the manager decides
        Assert.True((await Ads.DeclineAsync(joined.Value.Id, w.Manager.Id)).Succeeded);
        Assert.False((await Ads.ApplyAsync(omar, ad, null)).Succeeded);
        Assert.Null((await OnAdAsync(w, ad, omar)).Invite);
    }

    [Fact]
    public async Task Join_on_an_ad_they_were_invited_to_is_the_yes()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w);
        var omar = await VolunteerAsync(w, "Omar Tal");
        await InvitedAsync(w, ad, omar);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Accepted, (await Ads.ApplyAsync(omar, ad, null)).Value.Status);
    }

    [Fact]
    public async Task Only_the_manager_of_the_city_invites_and_takes_back()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var ad = await AdAsync(w);
        var omar = await VolunteerAsync(w, "Omar Tal");
        foreach (var person in new[] { w.Reviewer, w.Supervisor, w.Leader, w.Resident, other.Manager })
        {
            Assert.False((await Invites.InviteAsync(person.Id, ad, omar)).Succeeded);
            Assert.False((await Invites.InviteTogetherAsync(person.Id, ad, [omar])).Succeeded);
        }
        var id = await InvitedAsync(w, ad, omar);
        foreach (var person in new[] { w.Reviewer.Id, other.Manager.Id, omar }) Assert.False((await Invites.TakeBackAsync(id, person)).Succeeded);

        Assert.True((await Invites.TakeBackAsync(id, w.Manager.Id)).Succeeded);
        Assert.Single(await NotesAsync(omar, NotificationKinds.VolunteerAskEnded));
        Assert.Empty((await BoardAsync(omar)).Invites);
        Assert.False((await Invites.AnswerAsync(id, omar, true)).Succeeded);
        Assert.Equal(("back", true), ((await OnAdAsync(w, ad, omar)).Invite, (await OnAdAsync(w, ad, omar)).InviteAgain));
        await InvitedAsync(w, ad, omar);                                       // one more time, by hand
        await Invites.TakeBackAsync(id, w.Manager.Id);
        Assert.Contains("two times", (await Invites.InviteAsync(w.Manager.Id, ad, omar)).Error);
    }

    // ---------- Three questions, of every city ----------

    [Fact]
    public async Task Three_open_questions_of_ads_and_reports_and_every_city_are_enough()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var omar = await VolunteerAsync(w, "Omar Tal", alsoFor: [other]);
        var huda = await VolunteerAsync(w, "Huda Smadi");
        var report = (await AssignedJobAsync(w)).ReportId;
        var second = (await AssignedJobAsync(w, 32.57m, "Broken curb near the school")).ReportId;
        AskInput Ask(int id) => new(id, "Hold the signs while the crew paints", new(2098, 3, 13), 16 * 60, 19 * 60);
        var asks = Get<IVolunteerAskService>();

        var question = await asks.AskAsync(w.Manager.Id, omar, Ask(report));
        Assert.True(question.Succeeded, question.Error);
        var (a, b, c) = (await AdAsync(w), await AdAsync(w, "Paint the school wall"), await AdAsync(other, "Clean the old stairs"));
        var id = await InvitedAsync(w, a, omar);
        await InvitedAsync(other, c, omar);

        Assert.Equal(InviteRules.Busy, (await Invites.InviteAsync(w.Manager.Id, b, omar)).Error);
        Assert.Equal(InviteRules.Busy, (await asks.AskAsync(w.Manager.Id, omar, Ask(second))).Error);
        Assert.DoesNotContain("Test city", InviteRules.Busy);

        // In the group they are left out and counted.
        Ai.Fit = _ => "helps";
        await JudgeAsync(w);
        Assert.True((await MatchesAsync(w, b)).Best.Single(m => m.UserId == omar).Busy);
        await ChangeAsync(db => { foreach (var p in db.VolunteerProfiles.Where(p => p.UserId == omar || p.UserId == huda)) p.Skills = "Painter"; });
        await JudgeAsync(w);
        Assert.Equal(new InvitesSent(1, 1, 0), (await Invites.InviteTogetherAsync(w.Manager.Id, b, [omar, huda])).Value);

        // A no makes room again.
        Assert.True((await Invites.AnswerAsync(id, omar, false)).Succeeded);
        await InvitedAsync(w, b, omar);
        Assert.Equal(InviteRules.Busy, (await asks.AskAsync(w.Manager.Id, omar, Ask(second))).Error);
        Assert.True((await asks.TakeBackAsync(question.Value.Id, w.Manager.Id)).Succeeded);
        Assert.True((await asks.AskAsync(w.Manager.Id, omar, Ask(second))).Succeeded);
    }

    [Fact]
    public async Task After_seven_days_it_is_over_and_no_longer_counts()
    {
        var w = await SetUpWorldAsync();
        var omar = await VolunteerAsync(w, "Omar Tal");
        var far = Saturday.AddDays(21);
        var ads = new List<int>();
        for (var i = 0; i < 4; i++) ads.Add(await AdAsync(w, $"Plant trees, part {i + 1}", day: far));
        var ids = new List<int>();
        foreach (var ad in ads.Take(3)) ids.Add(await InvitedAsync(w, ad, omar));
        Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1));
        Assert.False((await Invites.InviteAsync(w.Manager.Id, ads[3], omar)).Succeeded);
        Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(InviteRules.Over, (await Invites.AnswerAsync(ids[0], omar, true)).Error);
        Assert.Equal(InviteRules.Over, (await Invites.TakeBackAsync(ids[0], w.Manager.Id)).Error);
        Assert.All((await BoardAsync(omar)).Invites, i => Assert.Equal(("over", true), (i.State, i.News)));
        Assert.Equal(("over", true), ((await OnAdAsync(w, ads[0], omar)).Invite, (await OnAdAsync(w, ads[0], omar)).InviteAgain));
        await InvitedAsync(w, ads[3], omar);
        await InvitedAsync(w, ads[0], omar);
        Assert.True((await Invites.AnswerAsync(ids[0], omar, true)).Succeeded);
    }

    [Fact]
    public async Task An_invitation_ends_when_the_ad_starts_or_closes()
    {
        var w = await SetUpWorldAsync();
        var (a, b) = (await AdAsync(w), await AdAsync(w, "Paint the school wall"));
        var omar = await VolunteerAsync(w, "Omar Tal");
        var (first, second) = (await InvitedAsync(w, a, omar), await InvitedAsync(w, b, omar));
        Assert.True((await Ads.CloseAsync(a, w.Manager.Id)).Succeeded);
        Assert.Equal(InviteRules.Over, (await Invites.AnswerAsync(first, omar, true)).Error);

        Clock.Advance(At(Saturday, 10) - Now);                                 // it has started, and goes on until 12
        Assert.Equal(InviteRules.Over, (await Invites.AnswerAsync(second, omar, true)).Error);
        Assert.Contains("started", (await Invites.InviteAsync(w.Manager.Id, b, omar)).Error);
        var huda = await VolunteerAsync(w, "Huda Smadi");
        Assert.Empty((await MatchesAsync(w, b)).Best);
        Assert.True((await Ads.ApplyAsync(huda, b, null)).Succeeded);          // joining still works
    }

    // ---------- Few places ----------

    [Fact]
    public async Task A_full_ad_ends_the_open_invitations_without_a_message()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, spots: 1);
        var (omar, huda) = (await VolunteerAsync(w, "Omar Tal"), await VolunteerAsync(w, "Huda Smadi"));
        var (first, second) = (await InvitedAsync(w, ad, omar), await InvitedAsync(w, ad, huda));
        Assert.True((await Invites.AnswerAsync(first, omar, true)).Succeeded);

        Assert.Equal("All places are taken, thank you.", (await Invites.AnswerAsync(second, huda, true)).Error);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Ended, (await RowAsync(ad, huda)).Status);
        Assert.Equal(("full", true), ((await BoardAsync(huda)).Invites[0].State, (await BoardAsync(huda)).Invites[0].News));
        Assert.Single(await Fresh().Notifications.Where(n => n.UserId == huda).ToListAsync());   // only the invitation

        // Somebody cancels: the manager reads it and decides. The old invitation stays closed.
        Assert.True((await Ads.WithdrawAsync(first, omar)).Succeeded);
        var board = (await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Ads.Single();
        Assert.Equal(1, board.FreeAgain);
        Assert.Contains(await NotesAsync(w.Manager.Id, NotificationKinds.VolunteerAdAnswered), n => n.Body.Contains("1 place is free again"));
        Assert.Equal(("left", "full"), (board.Applicants.Single(p => p.UserId == omar).Invite, board.Applicants.Single(p => p.UserId == huda).Invite));
        Assert.False((await Invites.AnswerAsync(second, huda, true)).Succeeded);
        await InvitedAsync(w, ad, huda);
        Assert.True((await Invites.AnswerAsync(second, huda, true)).Succeeded);
    }

    [Fact]
    public async Task The_card_says_the_places_of_now_and_the_group_has_at_most_six()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, spots: 3);
        var people = new List<int>();
        for (var i = 0; i < 7; i++) people.Add(await VolunteerAsync(w, $"Person {i}", $"Gardener {i}"));
        Ai.Fit = _ => "helps";
        await JudgeAsync(w);
        Assert.False((await Invites.InviteTogetherAsync(w.Manager.Id, ad, people)).Succeeded);   // seven: the manager saw six
        var shown = (await MatchesAsync(w, ad)).Best.Select(b => b.UserId!.Value).ToList();
        Assert.Equal(6, (await Invites.InviteTogetherAsync(w.Manager.Id, ad, shown)).Value.Sent);
        Assert.Equal(3, (await BoardAsync(shown[1])).Invites[0].Free);
        Assert.True((await Invites.AnswerAsync((await RowAsync(ad, shown[0])).Id, shown[0], true)).Succeeded);
        Assert.Equal(2, (await BoardAsync(shown[1])).Invites[0].Free);
    }

    // ---------- Things ----------

    [Fact]
    public async Task A_checked_thing_is_offered_with_one_press_and_the_manager_says_yes()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, "Ladders for painting the school", "resources", spots: 1);
        var omar = await VolunteerAsync(w, "Omar Tal", work: false, lend: true);
        var ladders = await ThingAsync(w, omar);
        await ThingAsync(w, omar, "Ladders on loan", Saturday.AddDays(9), "accepted", received: true);
        await ThingAsync(w, omar, "Ladders for Friday", Saturday.AddDays(-1));
        await ThingAsync(w, omar, "Chairs");
        var id = await InvitedAsync(w, ad, omar);

        Assert.Equal([ladders], Assert.Single((await BoardAsync(omar)).Invites).Things.Select(t => t.OfferId));
        Assert.False((await Invites.AnswerAsync(id, omar, true)).Succeeded);   // a yes needs a thing
        Assert.True((await Invites.OfferThingAsync(id, omar, ladders)).Succeeded);

        Assert.Contains("offers \"Ladders\"", Assert.Single(await NotesAsync(w.Manager.Id, NotificationKinds.VolunteerAdAnswered)).Body);
        Assert.Equal((Statuses.VolunteerApplicationStatus.Pending, 1), ((await RowAsync(ad, omar)).Status, await Ads.SpotsLeftAsync(ad)));   // not accepted yet
        Assert.Equal(ad, (await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Offers.Single(o => o.Id == ladders).ForAdId);
        Assert.Equal("new", (await OnAdAsync(w, ad, omar)).Thing);
        Assert.True(Assert.Single((await BoardAsync(omar)).Applications).WithThing);

        var offers = Get<IVolunteerOfferService>();
        Assert.False((await Ads.AcceptAsync(id, w.Manager.Id)).Succeeded);     // the thing is answered, not the person
        Assert.True((await offers.AcceptAsync(ladders, w.Manager.Id, ad, null)).Succeeded);
        Assert.Equal((Statuses.VolunteerApplicationStatus.Accepted, 0), ((await RowAsync(ad, omar)).Status, await Ads.SpotsLeftAsync(ad)));
        Assert.True((await Ads.WithdrawAsync(id, omar)).Succeeded);            // it has not arrived: both go back
        Assert.Equal(Statuses.VolunteerOfferStatus.Withdrawn, (await Fresh().VolunteerOffers.SingleAsync(o => o.Id == ladders)).Status);
    }

    [Fact]
    public async Task A_new_thing_stays_with_the_ad_while_it_is_checked()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, "Ladders for painting the school", "resources");
        var omar = await VolunteerAsync(w, "Omar Tal", work: false, lend: true);
        await InvitedAsync(w, ad, omar);
        Assert.Empty((await BoardAsync(omar)).Invites[0].Things);
        var input = new ThingInput("Ladders", Statuses.ThingType.Tools, 2, BackBy: Saturday.AddDays(-1), Condition: Statuses.ThingCondition.Good, Delivery: Statuses.ThingDelivery.Bring);
        FreeTimeInput[] free = [new(Kind: "repeat", Days: [2, 3, 4, 5, 6])];
        var offers = Get<IVolunteerOfferService>();
        Assert.Contains("before the ad starts", (await offers.SaveThingAsync(omar, null, input, free, [new(null, Photos.Add())], ad)).Error);
        var saved = await offers.SaveThingAsync(omar, null, input with { BackBy = Saturday.AddDays(9) }, free, [new(null, Photos.Add())], ad);
        Assert.True(saved.Succeeded, saved.Error);
        Assert.Equal(ad, saved.Value.AdId);
        Assert.Equal("checking", (await OnAdAsync(w, ad, omar)).Thing);
        Assert.Empty((await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Offers);
        Assert.Empty(await NotesAsync(w.Manager.Id, NotificationKinds.VolunteerAdAnswered));

        Ai.Thing = new("approved", [], "piece", null, "Two ladders", "test");
        await Get<IThingCheckService>().RunAsync((await Fresh().VolunteerThingChecks.SingleAsync(c => c.OfferId == saved.Value.Id)).Id, default);
        Assert.Single(await NotesAsync(w.Manager.Id, NotificationKinds.VolunteerAdAnswered));
        Assert.Equal("new", (await OnAdAsync(w, ad, omar)).Thing);

        Assert.True((await offers.DeclineAsync(saved.Value.Id, w.Manager.Id, "We have ladders now")).Succeeded);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Declined, (await RowAsync(ad, omar)).Status);
    }

    [Theory]
    [InlineData("full"), InlineData("closed"), InlineData("over")]
    public async Task A_thing_without_an_answer_stays_as_a_normal_offer(string how)
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, "Ladders for painting the school", "resources", spots: 1);
        var (omar, huda) = (await VolunteerAsync(w, "Omar Tal", work: false, lend: true), await VolunteerAsync(w, "Huda Smadi", work: false, lend: true));
        var ladders = await ThingAsync(w, omar);
        Assert.True((await Invites.OfferThingAsync(await InvitedAsync(w, ad, omar), omar, ladders)).Succeeded);
        if (how == "full") Assert.True((await Ads.AcceptAsync((await Ads.ApplyAsync(huda, ad, null)).Value.Id, w.Manager.Id)).Succeeded);
        else if (how == "closed") Assert.True((await Ads.CloseAsync(ad, w.Manager.Id)).Succeeded);
        else { Clock.Advance(At(Saturday, 13) - Now); await Get<IAdPlaces>().FreeThingsOfOldAdsAsync(w.City.Id); }

        var offer = await Fresh().VolunteerOffers.SingleAsync(o => o.Id == ladders);
        Assert.Equal((Statuses.VolunteerOfferStatus.New, null), (offer.Status, offer.AdId));
        Assert.Equal(Statuses.VolunteerApplicationStatus.Ended, (await RowAsync(ad, omar)).Status);
        Assert.Contains("stays open", Assert.Single(await NotesAsync(omar, NotificationKinds.VolunteerAnswer)).Body);
    }

    [Fact]
    public async Task For_things_only_people_of_the_own_city_are_invited()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var ad = await AdAsync(w, "Ladders for painting the school", "resources");
        var away = await VolunteerAsync(w, "Omar Tal", "I own a ladder", work: false, lend: true, home: other);
        Assert.Empty((await MatchesAsync(w, ad)).Best);
        Assert.Contains("own city", (await Invites.InviteAsync(w.Manager.Id, ad, away)).Error);
        Assert.True((await Ads.ApplyAsync(away, ad, null)).Succeeded);
    }
}
