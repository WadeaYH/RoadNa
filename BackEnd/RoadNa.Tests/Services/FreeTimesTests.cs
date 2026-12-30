using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>When a resident is free: the rules, the words, and who a city finds for a day.</summary>
public class FreeTimesTests : ServiceTest
{
    public static readonly FreeTimeInput EveryFriday = new(Kind: "repeat", Days: [5], FromMinute: 960, ToMinute: 1140);

    private static readonly DateTime Friday = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);   // Friday 25 December 2026, noon in Jordan
    private static DateOnly D(int year, int month, int day) => new(year, month, day);
    private static FreeTimeInput Dates(params DateOnly[] days) => new(Kind: "dates", Dates: days);
    private static FreeTimeInput Weekly(params int[] days) => new(Kind: "repeat", Days: days);

    private static string Error(FreeTimeInput input) => FreeTimes.Make([input], [], Friday).Error;
    private static FreeTime Made(FreeTimeInput input, DateTime? now = null)
    {
        var made = FreeTimes.Make([input], [], now ?? Friday);
        Assert.True(made.Succeeded, made.Error);
        return Assert.Single(made.Value);
    }
    private static string Words(FreeTimeInput input) => FreeTimes.Words(Made(input), AmmanTime.Today(Friday));

    [Fact]
    public void Every_type_of_time_has_its_own_words()
    {
        Assert.Equal("On Saturday 26 December, about 9:00 am to 12:00 pm", Words(Dates(D(2026, 12, 26)) with { FromMinute = 540, ToMinute = 720 }));
        Assert.Equal("On 26 December and 2 January, any time", Words(Dates(D(2027, 1, 2), D(2026, 12, 26), D(2026, 12, 26))));   // sorted, once each
        Assert.Equal("On 26 December, 27 December, 28 December and 3 more days, any time", Words(Dates([.. Enumerable.Range(1, 6).Select(n => D(2026, 12, 25).AddDays(n))])));
        Assert.Equal("From 5 January to 20 January, any time", Words(new(Kind: "period", From: D(2027, 1, 5), Until: D(2027, 1, 20))));
        Assert.Equal("On Tuesday 5 January, any time", Words(new(Kind: "period", From: D(2027, 1, 5), Until: D(2027, 1, 5))));
        Assert.Equal("Every Sunday, Monday and Thursday, until 31 January, about 4:00 pm to 7:00 pm", Words(Weekly(4, 0, 1) with { Until = D(2027, 1, 31), FromMinute = 960, ToMinute = 1140 }));
        Assert.Equal("Every weekend, any time", Words(Weekly(5, 6)));
        Assert.Equal("Every weekday, any time", Words(Weekly(0, 1, 2, 3, 4)));
        Assert.Equal("Every day, about 9:00 pm to midnight", Words(Weekly(0, 1, 2, 3, 4, 5, 6) with { FromMinute = 1260, ToMinute = 1440 }));
        Assert.Equal("Every second week on Monday, next on 28 December, any time", Words(Weekly(1) with { EveryWeeks = 2 }));
        Assert.Equal("Every second week on Monday, next on 4 January, any time", Words(Weekly(1) with { EveryWeeks = 2, From = D(2027, 1, 3) }));
        Assert.Equal("On Wednesday 1 December 2027, any time", Words(Dates(D(2027, 12, 1))));   // far away: with its year
    }

    [Fact]
    public void Times_that_make_no_sense_are_refused_with_a_reason()
    {
        Assert.Equal("Pick a day that is not over yet.", Error(Dates(D(2026, 12, 24), D(2026, 12, 26))));
        Assert.Equal("Pick days in the next 12 months.", Error(Dates(D(2028, 1, 1))));
        Assert.Equal("Pick at least one day on the calendar.", Error(Dates()));
        Assert.StartsWith("Pick up to 31 days.", Error(Dates([.. Enumerable.Range(0, 32).Select(n => D(2027, 1, 1).AddDays(n))])));
        Assert.Equal("Choose the first and the last day.", Error(new(Kind: "period", From: D(2027, 1, 5))));
        Assert.Equal("The last day is before the first day.", Error(new(Kind: "period", From: D(2027, 1, 5), Until: D(2027, 1, 4))));
        Assert.Equal("Choose at least one day of the week.", Error(Weekly()));
        Assert.Equal("Choose at least one day of the week.", Error(Weekly(7)));
        Assert.Equal("The end date is before the first of these days.", Error(Weekly(1) with { Until = D(2026, 12, 27) }));   // a Monday is only on the 28th
        Assert.False(FreeTimes.Make([Weekly(1) with { EveryWeeks = 3 }], [], Friday).Succeeded);
        Assert.Equal("Choose days, a period or a repeat.", Error(new(Kind: "sometimes")));

        var hours = "The end must be later than the start, on the same day.";
        Assert.Equal(hours, Error(EveryFriday with { FromMinute = 1140, ToMinute = 960 }));
        Assert.Equal(hours, Error(EveryFriday with { FromMinute = 1320, ToMinute = 1560 }));   // past midnight is a second time
        Assert.Equal(hours, Error(EveryFriday with { FromMinute = 965, ToMinute = 1140 }));
        Assert.Equal("Choose both hours, or any time.", Error(EveryFriday with { ToMinute = null }));

        Assert.Equal("You already added this time.", FreeTimes.Make([EveryFriday, EveryFriday], [], Friday).Error);
        Assert.StartsWith("You can add up to 10 times.", FreeTimes.Make([.. Enumerable.Range(1, 11).Select(n => Dates(D(2027, 1, n)))], [], Friday).Error);
    }

    [Fact]
    public void Today_is_today_in_Jordan()
    {
        var lateInUtc = new DateTime(2026, 12, 25, 22, 0, 0, DateTimeKind.Utc);   // 1:00 am on the 26th in Jordan
        Assert.False(FreeTimes.Make([Dates(D(2026, 12, 25))], [], lateInUtc).Succeeded);
        Assert.Equal(D(2026, 12, 26), Made(Dates(D(2026, 12, 26)), lateInUtc).StartsOn);
    }

    [Fact]
    public void Every_second_week_counts_weeks_from_Sunday()
    {
        var weekend = Made(Weekly(5, 6) with { EveryWeeks = 2, Until = D(2027, 1, 22) });   // starts this Friday
        foreach (var free in new[] { D(2026, 12, 25), D(2026, 12, 26), D(2027, 1, 8), D(2027, 1, 9), D(2027, 1, 22) }) Assert.True(FreeTimes.Covers(weekend, free), free.ToString());
        foreach (var not in new[] { D(2026, 12, 27), D(2027, 1, 1), D(2027, 1, 2), D(2027, 1, 23), D(2027, 2, 5), D(2026, 12, 12) }) Assert.False(FreeTimes.Covers(weekend, not), not.ToString());
        // Sunday already belongs to the next week.
        Assert.True(FreeTimes.Covers(Made(Weekly(0, 5) with { EveryWeeks = 2 }), D(2027, 1, 3)));
        Assert.False(FreeTimes.Covers(Made(Weekly(0, 5) with { EveryWeeks = 2 }), D(2026, 12, 27)));
    }

    [Fact]
    public void What_the_page_sends_is_read_carefully()
    {
        var read = FreeTimes.Read("""[{"kind":"dates","dates":["2027-01-03"],"fromMinute":480,"toMinute":720},{"id":7}]""")!;
        Assert.Equal((D(2027, 1, 3), 480, 7), (read[0].Dates![0], read[0].FromMinute, read[1].Id));
        Assert.Empty(FreeTimes.Read(null)!);
        foreach (var bad in new[] { "no", "{}", "[null]", "null", """[{"dates":["3 January"]}]""", "[" + new string(' ', 30_000) + "]" }) Assert.Null(FreeTimes.Read(bad));
    }

    [Fact]
    public async Task The_database_finds_the_same_days_as_the_rules()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        var today = AmmanTime.Today(Clock.GetUtcNow().UtcDateTime);
        FreeTimeInput[] inputs =
        [
            Dates(today, today.AddDays(9)), new(Kind: "period", From: today.AddDays(2), Until: today.AddDays(5)), new(Kind: "period", From: today, Until: today.AddDays(12)),
            Weekly(0, 3), Weekly(5, 6) with { EveryWeeks = 2 }, Weekly(0, 6) with { EveryWeeks = 2, From = today.AddDays(7), Until = today.AddDays(30) }, EveryFriday with { Until = today.AddDays(20) },
        ];
        var saved = await Get<IVolunteerProfileService>().SaveAsync(w.Resident.Id, new ProfileInput(true, false, null, inputs, [w.City.Id]));
        Assert.True(saved.Succeeded, saved.Error);

        using var db = Fresh();
        var rows = await db.FreeTimes.Include(t => t.Dates).AsNoTracking().ToListAsync();
        Assert.Equal(inputs.Length, rows.Count);
        for (var n = 0; n < 40; n++)
        {
            var day = today.AddDays(n);
            var found = await db.FreeTimes.Where(FreeTimeQuery.On(day)).Select(t => t.Id).Order().ToListAsync();
            Assert.Equal(rows.Where(t => FreeTimes.Covers(t, day)).Select(t => t.Id).Order(), found);
        }
        foreach (var later in new[] { 0, 4, 10 })   // also when a time has started or some of its days are over
            for (var weekday = 0; weekday < 7; weekday++)
            {
                var from = today.AddDays(later);
                var found = await db.FreeTimes.Where(FreeTimeQuery.OnWeekday(weekday, from)).Select(t => t.Id).Order().ToListAsync();
                Assert.Equal(rows.Where(t => Enumerable.Range(0, 60).Select(from.AddDays).Any(d => (int)d.DayOfWeek == weekday && FreeTimes.Covers(t, d))).Select(t => t.Id).Order(), found);
            }
    }

    [Fact]
    public async Task The_manager_filters_by_day_or_date_and_hours_hide_nobody()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        var service = Get<IVolunteerProfileService>();
        var night = EveryFriday with { FromMinute = 1380, ToMinute = 1440 };
        await service.SaveAsync(w.Resident.Id, new ProfileInput(true, false, null, [night], [w.City.Id]));
        var today = AmmanTime.Today(Clock.GetUtcNow().UtcDateTime);
        var friday = today.AddDays((5 - (int)today.DayOfWeek + 7) % 7);

        async Task<int> Count(string? day, DateOnly? date) => (await service.PageForCityAsync(w.City.Id, null, day, date, 1)).Total;
        Assert.Equal((1, 1, 0, 1, 0), (await Count(null, null), await Count("fri", null), await Count("sat", null), await Count(null, friday), await Count(null, friday.AddDays(1))));
        Assert.Equal(1, await Count("notaday", null));
        Assert.Equal("Every Friday, about 11:00 pm to midnight", Assert.Single(Assert.Single((await service.PageForCityAsync(w.City.Id, null, null, null, 1)).Items).Times));
        // Invited for a morning in the middle of the week: allowed, whatever their hours are.
        var ad = (await Get<IVolunteerAdService>().PostAsync(w.Manager.Id, new NewAd(Statuses.VolunteerAdKind.Work, "Help fix the school road", "School road", Clock.GetUtcNow().UtcDateTime.AddDays(1), 5))).Value;
        Assert.True((await Get<IVolunteerInviteService>().InviteAsync(w.Manager.Id, ad.Id, w.Resident.Id)).Succeeded);
        Assert.True((await Get<IVolunteerAdService>().ApplyAsync(w.Resident.Id, ad.Id, null)).Succeeded);
    }

    [Fact]
    public async Task Saving_again_keeps_old_times_also_when_they_have_started()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        var service = Get<IVolunteerProfileService>();
        var today = AmmanTime.Today(Clock.GetUtcNow().UtcDateTime);
        ProfileInput With(params FreeTimeInput[] times) => new(true, false, null, times, [w.City.Id]);
        await service.SaveAsync(w.Resident.Id, With(Dates(today), EveryFriday));
        var first = (await service.GetAsync(w.Resident.Id))!.FreeTimes.OrderBy(t => t.Id).Select(t => t.Id).ToList();

        Clock.Advance(TimeSpan.FromDays(3));
        Assert.True((await service.SaveAsync(w.Resident.Id, With(new FreeTimeInput(first[0]), new FreeTimeInput(first[1]), Weekly(1)))).Succeeded);
        var board = (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!;
        Assert.Equal([true, false, false], board.Times.Select(t => t.Over));
        Assert.Equal(first, board.Times.Take(2).Select(t => t.Id));
        Assert.Equal(2, Assert.Single((await service.PageForCityAsync(w.City.Id, null, null, null, 1)).Items).Times.Count);   // the city does not read what is over

        Assert.False((await service.SaveAsync(w.Resident.Id, With(new FreeTimeInput(first[1]), EveryFriday))).Succeeded);   // the same Friday twice
        Assert.False((await service.SaveAsync(w.Resident.Id, With(new FreeTimeInput(999_999)))).Succeeded);
        Assert.True((await service.SaveAsync(w.Resident.Id, With())).Succeeded);   // everything removed: still on the list, without days
        Assert.Empty(Fresh().FreeTimes);
        Assert.Empty(Fresh().FreeTimeDates);
    }

    [Fact]
    public async Task An_offer_copies_my_days_and_old_offers_keep_their_words()
    {
        var w = await SetUpWorldAsync();
        var other = await AddUserAsync(w.City);
        await SignAsync(w, w.Resident.Id);
        await SignAsync(w, other.Id);
        var service = Get<IVolunteerOfferService>();
        var profiles = Get<IVolunteerProfileService>();
        var today = AmmanTime.Today(Clock.GetUtcNow().UtcDateTime);
        await profiles.SaveAsync(w.Resident.Id, new ProfileInput(true, false, null, [EveryFriday, Dates(today)], [w.City.Id]));
        var mine = (await profiles.GetAsync(w.Resident.Id))!.FreeTimes.OrderBy(t => t.Id).ToList();

        Assert.False((await service.OfferAsync(w.Resident.Id, "work", "I can paint benches.", [])).Succeeded);
        Assert.False((await service.OfferAsync(other.Id, "work", "I can paint benches.", [new FreeTimeInput(mine[0].Id)])).Succeeded);   // another person's time
        var offer = await service.OfferAsync(w.Resident.Id, "work", "I can paint benches.", [new FreeTimeInput(mine[0].Id), Weekly(1)]);
        Assert.True(offer.Succeeded, offer.Error);
        await ChangeAsync(db => db.VolunteerOffers.Add(new VolunteerOffer { UserId = w.Resident.Id, MunicipalityId = w.City.Id, Kind = "work", What = "An old offer", Availability = "Saturday mornings", Status = "new", CreatedAt = Clock.GetUtcNow().UtcDateTime.AddDays(-9) }));

        // Changing "My days" later does not change the offer.
        await profiles.SaveAsync(w.Resident.Id, new ProfileInput(true, false, null, [], [w.City.Id]));
        var resident = (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!;
        Assert.Equal(["Every Friday, about 4:00 pm to 7:00 pm", "Every Monday, any time"], resident.Offers[0].Times);
        Assert.Equal(["Saturday mornings"], resident.Offers[1].Times);
        var manager = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);
        Assert.Equal(resident.Offers.Select(o => o.Times.Count), manager.Offers.Select(o => o.Times.Count));

        Clock.Advance(TimeSpan.FromDays(2));
        await profiles.SaveAsync(w.Resident.Id, new ProfileInput(true, false, null, [Weekly(2)], [w.City.Id]));
        Assert.True((await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Offers[0].Times.Count == 2);
    }

    private async Task SignAsync(World w, int userId)
    {
        var policy = Get<IVolunteerPolicyService>();
        if (await policy.GetCurrentAsync(w.City.Id) is null) await policy.PublishAsync(w.Manager.Id, "Volunteers work unpaid, wear the vest and follow the crew leader.", null);
        Assert.True((await policy.SignAsync(userId, "Lina Obeidat", null)).Succeeded);
    }
}
