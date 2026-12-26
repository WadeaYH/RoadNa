using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

public class VolunteerServiceTests : ServiceTest
{
    private const string PolicyText = "Volunteers work unpaid, wear the vest and follow the crew leader.";

    private async Task SignAsync(World w, int userId)
    {
        if (await Get<IVolunteerPolicyService>().GetCurrentAsync(w.City.Id) is null)
            Assert.True((await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, PolicyText, null)).Succeeded);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(userId, "Lina Obeidat", null)).Succeeded);
    }

    private NewAd Ad(int spots = 2, int daysAhead = 3) =>
        new(Statuses.VolunteerAdKind.Work, "Plant trees in Al-Nuzha park", "Al-Nuzha park, main gate", Clock.GetUtcNow().UtcDateTime.AddDays(daysAhead), spots);

    // ---- policy ----

    [Fact]
    public async Task Publishing_a_new_policy_asks_every_volunteer_to_sign_again()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerPolicyService>();
        Assert.False((await service.PublishAsync(w.Reviewer.Id, PolicyText, null)).Succeeded);
        Assert.False((await service.PublishAsync(w.Manager.Id, "too short", null)).Succeeded);

        var v1 = (await service.PublishAsync(w.Manager.Id, PolicyText, null)).Value;
        Assert.Equal(1, v1.Version);
        Assert.False(await service.HasSignedCurrentAsync(w.Resident.Id));
        Assert.True((await service.SignAsync(w.Resident.Id, "Lina Obeidat", null)).Succeeded);
        Assert.False((await service.SignAsync(w.Resident.Id, "Lina Obeidat", null)).Succeeded); // already signed this version
        Assert.True(await service.HasSignedCurrentAsync(w.Resident.Id));
        Assert.True((await Fresh().Users.SingleAsync(u => u.Id == w.Resident.Id)).VolunteerAvailable);

        var v2 = (await service.PublishAsync(w.Manager.Id, PolicyText + " Bring water.", "Added water.")).Value;
        Assert.Equal(2, v2.Version);
        Assert.False(await service.HasSignedCurrentAsync(w.Resident.Id));
        Assert.False((await Fresh().Users.SingleAsync(u => u.Id == w.Resident.Id)).VolunteerAvailable);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.PolicyChanged);
    }

    [Fact]
    public async Task Signing_needs_a_drawing_or_a_typed_name()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerPolicyService>();

        Assert.False((await service.SignAsync(w.Resident.Id, "Lina", null)).Succeeded); // no policy published yet
        await service.PublishAsync(w.Manager.Id, PolicyText, null);
        Assert.False((await service.SignAsync(w.Resident.Id, null, null)).Succeeded);
        Assert.False((await service.SignAsync(w.Resident.Id, "L", null)).Succeeded);
        Assert.True((await service.SignAsync(w.Resident.Id, null, [1, 2, 3, 4])).Succeeded);
    }

    // ---- ads and applications ----

    [Fact]
    public async Task A_manager_posts_an_ad_with_a_code_and_everybody_can_see_it()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var service = Get<IVolunteerAdService>();

        Assert.False((await service.PostAsync(w.Reviewer.Id, Ad())).Succeeded);
        Assert.False((await service.PostAsync(w.Manager.Id, Ad(spots: 0))).Succeeded);
        Assert.False((await service.PostAsync(w.Manager.Id, Ad(daysAhead: -1))).Succeeded);
        var ad = (await service.PostAsync(w.Manager.Id, Ad())).Value;
        await service.PostAsync(other.Manager.Id, Ad() with { Title = "Clean the river bank" });

        Assert.Equal("VA-2098-0001", ad.Code);
        Assert.Equal(2, (await service.ListOpenAsync()).Count); // ads of every city
    }

    [Fact]
    public async Task Only_a_signed_volunteer_applies_and_only_once_and_the_places_run_out()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City);
        var third = await AddUserAsync(w.City);
        var service = Get<IVolunteerAdService>();
        var ad = (await service.PostAsync(w.Manager.Id, Ad(spots: 1))).Value;

        Assert.False((await service.ApplyAsync(w.Resident.Id, ad.Id, null)).Succeeded); // has not signed the policy
        await SignAsync(w, w.Resident.Id);
        await Get<IVolunteerPolicyService>().SignAsync(second.Id, "Second Person", null);
        var first = await service.ApplyAsync(w.Resident.Id, ad.Id, "I have a pickup truck.");
        Assert.True(first.Succeeded, first.Error);
        Assert.False((await service.ApplyAsync(w.Resident.Id, ad.Id, null)).Succeeded);    // already applied
        var later = (await service.ApplyAsync(second.Id, ad.Id, null)).Value;

        Assert.False((await service.AcceptAsync(first.Value.Id, w.Reviewer.Id)).Succeeded); // not the manager
        Assert.True((await service.AcceptAsync(first.Value.Id, w.Manager.Id)).Succeeded);
        Assert.Equal(0, await service.SpotsLeftAsync(ad.Id));
        Assert.False((await service.AcceptAsync(later.Id, w.Manager.Id)).Succeeded);       // all places taken
        Assert.True((await service.DeclineAsync(later.Id, w.Manager.Id)).Succeeded);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Kind == NotificationKinds.VolunteerAnswer);
    }

    [Fact]
    public async Task A_resident_of_another_city_can_apply_but_only_the_posting_city_decides()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var service = Get<IVolunteerAdService>();
        var ad = (await service.PostAsync(w.Manager.Id, Ad())).Value;
        await SignAsync(other, other.Resident.Id);

        var application = await service.ApplyAsync(other.Resident.Id, ad.Id, null);
        Assert.True(application.Succeeded, application.Error);

        Assert.False((await service.AcceptAsync(application.Value.Id, other.Manager.Id)).Succeeded); // their own manager cannot
        Assert.True((await service.AcceptAsync(application.Value.Id, w.Manager.Id)).Succeeded);       // the city that posted it can
    }

    [Fact]
    public async Task Hours_are_recorded_after_the_job_and_then_nobody_can_withdraw()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerAdService>();
        var ad = (await service.PostAsync(w.Manager.Id, Ad())).Value;
        await SignAsync(w, w.Resident.Id);
        var application = (await service.ApplyAsync(w.Resident.Id, ad.Id, null)).Value;
        await service.AcceptAsync(application.Id, w.Manager.Id);

        Assert.False((await service.RecordHelpAsync(application.Id, w.Manager.Id, 3)).Succeeded); // the job has not started
        Clock.Advance(TimeSpan.FromDays(4));
        Assert.False((await service.RecordHelpAsync(application.Id, w.Manager.Id, 30)).Succeeded);
        Assert.True((await service.RecordHelpAsync(application.Id, w.Manager.Id, 3.5m)).Succeeded);
        Assert.Equal(3.5m, (await Fresh().VolunteerApplications.SingleAsync()).HoursGiven);

        Assert.False((await service.WithdrawAsync(application.Id, w.Resident.Id)).Succeeded); // the recorded help stays
    }

    [Fact]
    public async Task An_accepted_person_can_withdraw_once_before_the_job()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerAdService>();
        var ad = (await service.PostAsync(w.Manager.Id, Ad())).Value;
        await SignAsync(w, w.Resident.Id);
        var application = (await service.ApplyAsync(w.Resident.Id, ad.Id, null)).Value;
        await service.AcceptAsync(application.Id, w.Manager.Id);

        Assert.True((await service.WithdrawAsync(application.Id, w.Resident.Id)).Succeeded);
        Assert.False((await service.WithdrawAsync(application.Id, w.Resident.Id)).Succeeded);
    }

    [Fact]
    public async Task A_closed_ad_takes_no_more_applications()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerAdService>();
        var ad = (await service.PostAsync(w.Manager.Id, Ad())).Value;
        await SignAsync(w, w.Resident.Id);

        Assert.False((await service.CloseAsync(ad.Id, w.Reviewer.Id)).Succeeded);
        Assert.True((await service.CloseAsync(ad.Id, w.Manager.Id)).Succeeded);

        Assert.False((await service.ApplyAsync(w.Resident.Id, ad.Id, null)).Succeeded);
        Assert.Empty(await service.ListOpenAsync());
    }

    // ---- offers ----

    [Fact]
    public async Task An_offer_goes_to_the_residents_own_city_and_the_manager_accepts_it_with_a_link()
    {
        var w = await SetUpWorldAsync();
        var ads = Get<IVolunteerAdService>();
        var service = Get<IVolunteerOfferService>();
        var ad = (await ads.PostAsync(w.Manager.Id, Ad())).Value;

        Assert.False((await service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", [FreeTimesTests.EveryFriday])).Succeeded); // not signed yet
        await SignAsync(w, w.Resident.Id);
        Assert.False((await service.OfferAsync(w.Resident.Id, "money", "I can paint benches.", [FreeTimesTests.EveryFriday])).Succeeded);
        var offer = (await service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", [FreeTimesTests.EveryFriday])).Value;

        Assert.Equal(w.City.Id, offer.MunicipalityId);
        Assert.Equal([offer.Id], (await service.ListNewAsync()).Select(o => o.Id));
        Assert.False((await service.AcceptAsync(offer.Id, w.Manager.Id, null, null)).Succeeded); // needs a link
        Assert.True((await service.AcceptAsync(offer.Id, w.Manager.Id, ad.Id, null)).Succeeded);
        Assert.Equal(ad.Id, (await Fresh().VolunteerOffers.SingleAsync()).AdId);
        Assert.False((await service.DeclineAsync(offer.Id, w.Manager.Id, "Changed my mind later.")).Succeeded); // already answered
    }

    [Fact]
    public async Task A_declined_offer_keeps_its_reason_and_another_citys_manager_cannot_answer()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        var service = Get<IVolunteerOfferService>();
        await SignAsync(w, w.Resident.Id);
        var offer = (await service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "Two wheelbarrows.", [FreeTimesTests.EveryFriday])).Value;

        Assert.False((await service.DeclineAsync(offer.Id, other.Manager.Id, "Not our resident.")).Succeeded);
        Assert.False((await service.DeclineAsync(offer.Id, w.Manager.Id, "no")).Succeeded);
        Assert.True((await service.DeclineAsync(offer.Id, w.Manager.Id, "We have enough tools this month.")).Succeeded);
        Assert.Equal("We have enough tools this month.", (await Fresh().VolunteerOffers.SingleAsync()).DeclineReason);
    }

    [Fact]
    public async Task An_offer_can_be_withdrawn_before_it_is_answered()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerOfferService>();
        await SignAsync(w, w.Resident.Id);
        var offer = (await service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", [FreeTimesTests.EveryFriday])).Value;

        Assert.False((await service.WithdrawAsync(offer.Id, w.Reviewer.Id)).Succeeded);
        Assert.True((await service.WithdrawAsync(offer.Id, w.Resident.Id)).Succeeded);
        Assert.Empty(await service.ListNewAsync());
    }
}
