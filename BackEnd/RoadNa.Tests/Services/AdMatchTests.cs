using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Briefings;
using RoadNa.Web.Services.Briefings.Sections;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>Suggestions for an ad: the days, the AI's word about the skills, who is left out, and what the AI is never told.</summary>
public class AdMatchTests : ServiceTest
{
    // The clock of a service test says Monday 10 March 2098. Saturday is the 15th.
    private static readonly DateOnly Saturday = new(2098, 3, 15);
    private static DateTime At(DateOnly day, int hour) => AmmanTime.ToUtc(day.ToDateTime(new TimeOnly(hour, 0)));
    private static FreeTimeInput Every(int day, int? from = null, int? to = null) => new(Kind: "repeat", Days: [day], FromMinute: from * 60, ToMinute: to * 60);
    private DateTime Now => Clock.GetUtcNow().UtcDateTime;

    private async Task<int> VolunteerAsync(World w, string name, string? skills, FreeTimeInput[] times, bool work = true, bool lend = false, World? home = null)
    {
        home ??= w;
        var email = $"{Guid.NewGuid():N}@test.jo";
        var person = new AppUser { FullName = name, Email = email, NormalizedEmail = email.ToUpperInvariant(), UserName = email, NormalizedUserName = email.ToUpperInvariant(), Role = Statuses.AppUserRole.Resident, MunicipalityId = home.City.Id, IsActive = true, PasswordHash = "x" };
        await ChangeAsync(db => { db.Users.Add(person); foreach (var c in db.Municipalities.Where(m => m.Id == w.City.Id || m.Id == home.City.Id)) c.Status = Statuses.MunicipalityStatus.Live; });
        if (await Get<IVolunteerPolicyService>().GetCurrentAsync(home.City.Id) is null) await Get<IVolunteerPolicyService>().PublishAsync(home.Manager.Id, "Volunteers work unpaid and follow the crew leader.", null);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(person.Id, name, null)).Succeeded);
        var saved = await Get<IVolunteerProfileService>().SaveAsync(person.Id, new ProfileInput(work, lend, skills, times, [w.City.Id]));
        Assert.True(saved.Succeeded, saved.Error);
        return person.Id;
    }

    private async Task<int> AdAsync(World w, string title = "Plant 40 olive trees", string kind = "work", int hour = 9, int spots = 10) =>
        (await Get<IVolunteerAdService>().PostAsync(w.Manager.Id, new NewAd(kind, title, "University Street", At(Saturday, hour), spots, null, At(Saturday, hour + 3)))).Value.Id;

    private async Task<int> ThingAsync(World w, int owner, string what, string type, DateOnly? back)
    {
        var offer = new VolunteerOffer
        {
            UserId = owner, MunicipalityId = w.City.Id, Kind = "resources", What = what, Status = "new", CreatedAt = Now,
            Thing = new VolunteerThing { Type = type, Quantity = 6, Unit = "piece", Give = back is null, BackBy = back, Condition = "good", Delivery = "bring", Photos = [new() { PhotoUrl = "/uploads/a.jpg" }] },
            FreeTimes = [new FreeTime { Kind = "period", StartsOn = Saturday.AddDays(-2), EndsOn = Saturday.AddDays(20), CreatedAt = Now }],
        };
        await ChangeAsync(db => db.VolunteerOffers.Add(offer));
        return offer.Id;
    }

    private async Task<AdMatches> MatchesAsync(World w) => Assert.Single(await Get<IAdMatchService>().ListForCityAsync(w.City.Id));

    private static FreeTime Time(string kind, DateOnly from, DateOnly? until, byte days = 0, short? start = null, short? end = null) =>
        new() { Kind = kind, StartsOn = from, EndsOn = until, Weekdays = days, FromMinute = start, ToMinute = end };

    [Theory]
    [InlineData(null, null, FreeThen.Yes)]          // any time
    [InlineData(480, 720, FreeThen.Yes)]            // 8 to 12
    [InlineData(630, 900, FreeThen.Yes)]            // half of it
    [InlineData(690, 900, FreeThen.OtherHours)]     // only the last half hour
    [InlineData(960, 1140, FreeThen.OtherHours)]    // the afternoon
    public void Hours_decide_between_free_then_and_other_hours(int? from, int? to, FreeThen expected)
    {
        var saturdays = Time("repeat", new(2098, 3, 1), null, 64, (short?)from, (short?)to);
        Assert.Equal(expected, AdMatching.Compare([saturdays], At(Saturday, 9), At(Saturday, 12), Now).When);
    }

    [Fact]
    public void Days_are_Jordan_days_and_old_times_say_nothing()
    {
        FreeThen When(FreeTime t, DateTime start, DateTime? end) => AdMatching.Compare([t], start, end, Now).When;
        var saturday = Time("period", Saturday, Saturday);
        Assert.Equal(FreeThen.NotThatDay, When(Time("repeat", new(2098, 3, 2), null, 1), At(Saturday, 9), null));
        Assert.Equal(FreeThen.NotSaid, When(Time("period", new(2098, 3, 1), new(2098, 3, 9)), At(Saturday, 9), null));
        Assert.Equal(FreeThen.NotSaid, AdMatching.Compare([], At(Saturday, 9), null, Now).When);
        // Saturday 1 am in Jordan is still Friday in UTC; and an ad that ends at midnight does not reach Sunday.
        Assert.Equal(FreeThen.Yes, When(saturday, At(Saturday, 1), null));
        Assert.Equal(FreeThen.NotThatDay, When(Time("period", Saturday.AddDays(1), Saturday.AddDays(1)), At(Saturday, 20), At(Saturday.AddDays(1), 0)));
        // An ad of some days: one of them is enough. One that goes on already counts from today.
        Assert.Equal(FreeThen.Yes, When(saturday, At(Saturday.AddDays(-2), 9), At(Saturday.AddDays(2), 12)));
        Assert.Equal(FreeThen.NotSaid, When(Time("dates", new(2098, 3, 8), new(2098, 3, 8)), At(new(2098, 3, 7), 9), At(Saturday, 12)));
    }

    [Fact]
    public async Task The_best_come_first_and_other_hours_never_hide_anybody()
    {
        var w = await SetUpWorldAsync();
        await AdAsync(w);
        var late = await VolunteerAsync(w, "Huda Smadi", null, [Every(6, 14, 18)]);
        var free = await VolunteerAsync(w, "Omar Rawashdeh", "Drives a taxi", [Every(6)]);
        var gardener = await VolunteerAsync(w, "Salma Darwish", "Gardener", [Every(6, 8, 14)]);
        var otherDay = await VolunteerAsync(w, "Rami Odat", "Gardener with a truck", [Every(1)]);
        await VolunteerAsync(w, "Nour Tal", "Painter", [Every(1)]);   // another day and no skill for it: not a suggestion
        Ai.Fit = item => item.Words.Contains("gardener") ? "helps" : "anyone";
        Assert.True(await Get<IAdMatchService>().JudgeAsync(w.City.Id, default));

        var found = await MatchesAsync(w);
        Assert.Equal([gardener, free, otherDay, late], found.Best.Select(m => m.UserId!.Value));
        Assert.Equal([true, true, false, false], found.Best.Select(m => m.FitsWell));
        Assert.Equal("Gardener. Free then: every Saturday, about 8:00 am to 2:00 pm.", found.Best[0].Why);
        Assert.Equal("Free then: every Saturday, any time.", found.Best[1].Why);    // a skill that does not matter is not a reason
        Assert.Equal("Gardener with a truck. Not one of the days they chose.", found.Best[2].Why);
        Assert.StartsWith("Free that day, at other hours:", found.Best[3].Why);
    }

    [Fact]
    public async Task Without_the_AI_the_list_still_works()
    {
        var w = await SetUpWorldAsync();
        await AdAsync(w, "Bring ladders to paint the school", "resources");
        var ladder = await VolunteerAsync(w, "Rami Odat", "I own a ladder", [Every(6)], work: false, lend: true);
        var unknown = await VolunteerAsync(w, "Salma Darwish", "Six buckets", [Every(6)], work: false, lend: true);
        Assert.False(await Get<IAdMatchService>().JudgeAsync(w.City.Id, default));

        var found = await MatchesAsync(w);
        Assert.Equal([(ladder, false), (unknown, false)], found.Best.Select(m => (m.UserId!.Value, m.FitsWell)));   // the same word comes first, but nobody was judged
        Assert.Empty(Fresh().VolunteerFits.Where(f => f.Ad.MunicipalityId == w.City.Id));
    }

    [Fact]
    public async Task The_AI_gets_neutral_labels_and_no_personal_words()
    {
        var w = await SetUpWorldAsync();
        await AdAsync(w, "Fix the lamps, call 079 555 1234");
        await VolunteerAsync(w, "Lina Odeh", "I am Lina Odeh, electrician. 0791234567, lina@example.com", [Every(6)]);
        await VolunteerAsync(w, "Huda Smadi", "ELECTRICIAN", [Every(6)]);
        await VolunteerAsync(w, "Omar Tal", "electrician", [Every(6)]);
        Ai.Fit = _ => "helps";
        Assert.True(await Get<IAdMatchService>().JudgeAsync(w.City.Id, default));

        var asked = Assert.Single(Ai.FitAsked);
        Assert.Equal(["a1", "a2"], asked.Items.Select(i => i.Key));          // two electricians are one question
        Assert.Equal(["electrician", "i am , electrician. ,"], asked.Items.Select(i => i.Words).Order());
        Assert.Equal("Fix the lamps, call", asked.Title);
        var all = System.Text.Json.JsonSerializer.Serialize(asked);
        foreach (var secret in new[] { "Lina", "lina", "Odeh", "079", "555", "@", "University", "Huda", "2098" }) Assert.DoesNotContain(secret, all);

        Assert.True(await Get<IAdMatchService>().JudgeAsync(w.City.Id, default));   // nothing new: it is not asked again
        Assert.Single(Ai.FitAsked);
    }

    [Theory]
    [InlineData("Haddad welding", "Ahmad Haddad", "Haddad welding")]                // a family name alone can be a trade
    [InlineData("Ahmad Haddad, welder", "Ahmad Haddad", ", welder")]
    [InlineData("Ahmadi paint shop", "Ahmad Haddad", "Ahmadi paint shop")]
    [InlineData("+962 79-555-1234 truck, 40 chairs", "Li", "truck, 40 chairs")]
    [InlineData("كهربائي", "Rami Odat", "كهربائي")]
    [InlineData(null, "Rami Odat", "")]
    public void Names_and_numbers_are_taken_out_of_the_words(string? text, string name, string expected) => Assert.Equal(expected, FitWords.Clean(text, name));

    [Fact]
    public void An_answer_of_the_AI_is_checked_before_it_counts()
    {
        var asked = new AiFitRequest("work", "Plant trees", null, [new("a1", "person", "gardener"), new("a2", "thing", "shovels (tools)")]);
        Dictionary<string, string>? Read(params (string, string)[] fits) => FitWords.Read(new AiFitReply(fits.ToDictionary(f => f.Item1, f => f.Item2), "m" + FitWords.Rules), asked);
        Assert.NotNull(Read(("a1", "anyone"), ("a2", "helps")));
        Assert.Null(Read(("a1", "helps")));
        Assert.Null(Read(("a1", "perfect"), ("a2", "helps")));
        Assert.Null(Read(("a1", "helps"), ("a2", "anyone")));
        Assert.Null(FitWords.Read(new AiFitReply(new() { ["a1"] = "anyone", ["a2"] = "no" }, "m" + FitWords.Rules), asked with { Kind = "resources" }));
        Assert.Null(FitWords.Read(null, asked));
        // "Check" is only for a person and only for work, and an AI service with the old rules is not heard at all.
        Assert.NotNull(Read(("a1", "check"), ("a2", "helps")));
        Assert.Null(Read(("a1", "helps"), ("a2", "check")));
        Assert.Null(FitWords.Read(new AiFitReply(new() { ["a1"] = "check", ["a2"] = "no" }, "m" + FitWords.Rules), asked with { Kind = "resources" }));
        foreach (var model in new[] { "qwen3.5:9B", "", null }) Assert.Null(FitWords.Read(new AiFitReply(new() { ["a1"] = "helps", ["a2"] = "helps" }, model), asked));
    }

    [Fact]
    public async Task A_thing_is_used_for_the_ad_and_one_that_goes_back_too_early_is_left_out()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w);
        var shovels = await ThingAsync(w, w.Resident.Id, "Shovels", "tools", Saturday.AddDays(5));
        await ThingAsync(w, w.Resident.Id, "Rakes", "tools", Saturday.AddDays(-1));
        await ThingAsync(w, w.Resident.Id, "Loudspeaker", "equipment", null);
        Ai.Fit = item => item.Words.StartsWith("loudspeaker") ? "no" : "helps";
        await Get<IAdMatchService>().JudgeAsync(w.City.Id, default);

        var match = Assert.Single((await MatchesAsync(w)).Best);
        Assert.Equal((shovels, true, "/uploads/a.jpg", "Shovels, 6 pieces"), (match.OfferId, match.FitsWell, match.PhotoUrl, match.Name));
        Assert.EndsWith("any time. The resident brings it.", match.Why);
        Assert.Contains(Ai.FitAsked.SelectMany(a => a.Items), i => i.Words == "shovels (tools)" && i.Type == "thing");

        Assert.True((await Get<IVolunteerOfferService>().AcceptAsync(shovels, w.Manager.Id, ad, null)).Succeeded);
        Assert.Empty((await MatchesAsync(w)).Best);   // it is in use now
    }

    [Fact]
    public async Task Who_applied_paused_or_was_invited_is_not_suggested()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var ad = await AdAsync(w);
        var away = await VolunteerAsync(w, "Omar Tal", null, [Every(6)], home: other);
        var here = await VolunteerAsync(w, "Huda Smadi", null, [Every(6)]);
        var joins = await VolunteerAsync(w, "Rami Odat", null, [Every(6)]);
        var paused = await VolunteerAsync(w, "Nour Tal", null, [Every(6)]);
        Assert.True((await Get<IVolunteerAdService>().ApplyAsync(joins, ad, null)).Succeeded);
        await Get<IVolunteerPolicyService>().SetAvailableAsync(paused, false);

        Assert.Equal([here, away], (await MatchesAsync(w)).Best.Select(m => m.UserId!.Value));
        Assert.True((await Get<IVolunteerInviteService>().InviteAsync(w.Manager.Id, ad, away)).Succeeded);
        Assert.Equal([here], (await MatchesAsync(w)).Best.Select(m => m.UserId!.Value));
        Assert.Empty(await Get<IAdMatchService>().ListForCityAsync(other.City.Id));   // another city's ad is not theirs to fill
    }

    [Fact]
    public async Task Past_help_is_said_but_changes_no_place()
    {
        var w = await SetUpWorldAsync();
        var first = await VolunteerAsync(w, "Huda Smadi", null, [Every(6)]);
        var helped = await VolunteerAsync(w, "Rami Odat", null, [Every(6)]);
        await ChangeAsync(db => db.VolunteerOffers.AddRange(Enumerable.Range(0, 2).Select(_ => new VolunteerOffer { UserId = helped, MunicipalityId = w.City.Id, Kind = "work", What = "Painted benches", Status = "accepted", ReceivedAt = Now.AddDays(-9), HoursGiven = 3, CreatedAt = Now.AddDays(-20) })));
        await AdAsync(w);
        var found = (await MatchesAsync(w)).Best;
        Assert.Equal([first, helped], found.Select(m => m.UserId!.Value));
        Assert.EndsWith("Helped twice this year.", found[1].Why);
    }

    [Fact]
    public async Task A_full_or_closed_ad_has_no_suggestions_and_its_answers_are_deleted()
    {
        var w = await SetUpWorldAsync();
        var ad = await AdAsync(w, spots: 1);
        await VolunteerAsync(w, "Huda Smadi", "Gardener", [Every(6)]);
        var joins = await VolunteerAsync(w, "Rami Odat", null, [Every(6)]);
        Ai.Fit = _ => "helps";
        await Get<IAdMatchService>().JudgeAsync(w.City.Id, default);
        Assert.Equal(2, Fresh().VolunteerFits.Count(f => f.AdId == ad));

        var application = (await Get<IVolunteerAdService>().ApplyAsync(joins, ad, null)).Value;
        Assert.True((await Get<IVolunteerAdService>().AcceptAsync(application.Id, w.Manager.Id)).Succeeded);
        Assert.Empty(await Get<IAdMatchService>().ListForCityAsync(w.City.Id));
        await Get<IVolunteerAdService>().CloseAsync(ad, w.Manager.Id);
        await Get<IAdMatchService>().JudgeAsync(w.City.Id, default);
        Assert.Empty(Fresh().VolunteerFits.Where(f => f.AdId == ad));
    }

    [Fact]
    public async Task A_resident_sees_the_ads_of_their_days_first_and_never_only_those()
    {
        var w = await SetUpWorldAsync();
        var me = await VolunteerAsync(w, "Lina Odeh", "Gardener", [Every(6, 8, 12)]);
        var evening = await AdAsync(w, "Paint the school wall", hour: 17);
        var trees = await AdAsync(w, "Plant olive trees");
        var tuesday = (await Get<IVolunteerAdService>().PostAsync(w.Manager.Id, new NewAd("work", "Clean the old stairs", "Downtown", At(new(2098, 3, 11), 9), 5))).Value.Id;
        var park = await AdAsync(w, "Gardener for the park");
        async Task<IReadOnlyList<FittingAd>> Mine() => (await Get<IVolunteerBoardService>().GetResidentBoardAsync(me))!.Fitting;

        Assert.Equal([new(park, FreeThen.Yes, true), new(trees, FreeThen.Yes, false), new(evening, FreeThen.OtherHours, false)], await Mine());   // the AI is off: the same word counts
        Ai.Fit = _ => "helps";
        await Get<IAdMatchService>().JudgeAsync(w.City.Id, default);
        Assert.All(await Mine(), f => Assert.True(f.Helps));

        await Get<IVolunteerAdService>().ApplyAsync(me, park, null);
        Assert.Equal([trees, evening, tuesday], (await Mine()).Select(f => f.AdId));    // joined: it goes. Another day is still shown
        await Get<IVolunteerProfileService>().SaveAsync(me, new ProfileInput(true, false, "Gardener", [], [w.City.Id]));
        Assert.Empty(await Mine());                                                      // no days, nothing to compare
    }

    [Theory]
    [InlineData("2098-03-10", "2098-03-14", "2098-03-15")]   // Monday
    [InlineData("2098-03-14", "2098-03-14", "2098-03-15")]   // Friday
    [InlineData("2098-03-15", "2098-03-15", "2098-03-15")]   // Saturday
    [InlineData("2098-03-16", "2098-03-21", "2098-03-22")]   // Sunday
    public void The_weekend_is_Friday_and_Saturday(string today, string first, string last) =>
        Assert.Equal((DateOnly.Parse(first), DateOnly.Parse(last)), VolunteerProfileService.Weekend(DateOnly.Parse(today)));

    [Fact]
    public async Task The_daily_analysis_counts_who_is_free_this_weekend()
    {
        var w = await SetUpWorldAsync();
        await AdAsync(w);
        Task<BriefingFigures> Read() => new VolunteersSource(Get<IVolunteerBoardService>(), Get<IVolunteerProfileService>()).ReadAsync(w.City.Id, Now);
        async Task<string[]> Facts() => (await Read()).Facts.Where(f => f.Id == "V5").Select(f => f.Text).ToArray();
        async Task<string?> Number() => (await Read()).Metrics.Take(3).SingleOrDefault(m => m.Label == "Free this weekend")?.Value;   // the card shows three
        await VolunteerAsync(w, "Nour Tal", null, [Every(1)]);
        Assert.Empty(await Facts());                                    // nobody: the line and the number are left out
        Assert.Null(await Number());
        await VolunteerAsync(w, "Huda Smadi", null, [Every(5), Every(6)]);
        Assert.Equal(["1 volunteer is free this weekend."], await Facts());
        await VolunteerAsync(w, "Rami Odat", null, [Every(6)]);
        var paused = await VolunteerAsync(w, "Omar Tal", null, [Every(6)]);
        await Get<IVolunteerPolicyService>().SetAvailableAsync(paused, false);
        Assert.Equal(["2 volunteers are free this weekend."], await Facts());
        Assert.Equal("2", await Number());                              // also when the AI does not write about it
    }
}
