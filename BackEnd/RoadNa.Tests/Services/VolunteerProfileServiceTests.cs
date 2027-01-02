using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Finance;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Reports;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>The ready list of volunteers, and the people and things that help one report.</summary>
public class VolunteerProfileServiceTests : ServiceTest
{
    private const string PolicyText = "Volunteers work unpaid, wear the vest and follow the crew leader.";

    private async Task SignAsync(World w, int userId)
    {
        if (await Get<IVolunteerPolicyService>().GetCurrentAsync(w.City.Id) is null) await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, PolicyText, null);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(userId, "Lina Obeidat", null)).Succeeded);
    }

    private static ProfileInput Input(params int[] cityIds) => new(true, false, "Painting and small repairs", [FreeTimesTests.EveryFriday], cityIds);

    private async Task<int> PostAdAsync(World w, int? reportId = null, string kind = Statuses.VolunteerAdKind.Work) =>
        (await Get<IVolunteerAdService>().PostAsync(w.Manager.Id, new NewAd(kind, "Help fix the school road", "School road", Clock.GetUtcNow().UtcDateTime.AddDays(1), 5, ReportId: reportId))).Value.Id;

    private Task ReadyCitiesAsync(params World[] worlds) => ChangeAsync(db =>
    {
        var ids = worlds.Select(w => w.City.Id).ToList();
        foreach (var city in db.Municipalities.Where(m => ids.Contains(m.Id))) city.Status = Statuses.MunicipalityStatus.Live;
    });

    [Fact]
    public async Task A_profile_needs_a_signature_and_every_part_filled_in()
    {
        var w = await SetUpWorldAsync();
        var service = Get<IVolunteerProfileService>();
        Assert.False((await service.SaveAsync(w.Resident.Id, Input(w.City.Id))).Succeeded); // not signed yet
        await SignAsync(w, w.Resident.Id);

        Assert.False((await service.SaveAsync(w.Resident.Id, Input(w.City.Id) with { CanWork = false })).Succeeded);
        Assert.False((await service.SaveAsync(w.Resident.Id, Input(w.City.Id) with { Times = [new FreeTimeInput(Kind: "someday")] })).Succeeded);
        Assert.False((await service.SaveAsync(w.Resident.Id, Input())).Succeeded);
        Assert.False((await service.SaveAsync(w.Resident.Id, Input(w.City.Id, 999999))).Succeeded);
        Assert.False((await service.SaveAsync(w.Manager.Id, Input(w.City.Id))).Succeeded); // staff are not volunteers

        var saved = await service.SaveAsync(w.Resident.Id, Input(w.City.Id));
        Assert.True(saved.Succeeded, saved.Error);
        Assert.Equal(32, Assert.Single((await service.GetAsync(w.Resident.Id))!.FreeTimes).Weekdays);
    }

    [Fact]
    public async Task Each_city_lists_the_people_who_chose_it()
    {
        var a = await SetUpWorldAsync("TA");
        var b = await SetUpWorldAsync("TB");
        await ReadyCitiesAsync(a, b);
        await SignAsync(a, a.Resident.Id);
        var service = Get<IVolunteerProfileService>();

        // Signed but no profile yet: only the home city lists them.
        Assert.False(Assert.Single(await service.ListForCityAsync(a.City.Id)).HasProfile);
        Assert.Empty(await service.ListForCityAsync(b.City.Id));

        Assert.True((await service.SaveAsync(a.Resident.Id, Input(a.City.Id, b.City.Id))).Succeeded);
        Assert.False(Assert.Single(await service.ListForCityAsync(a.City.Id)).FromOtherCity);
        Assert.True(Assert.Single(await service.ListForCityAsync(b.City.Id)).FromOtherCity);

        // Changing the choice to the other city only takes them off the home list.
        Assert.True((await service.SaveAsync(a.Resident.Id, Input(b.City.Id))).Succeeded);
        Assert.Empty(await service.ListForCityAsync(a.City.Id));

        await Get<IVolunteerPolicyService>().SetAvailableAsync(a.Resident.Id, false);
        Assert.Empty(await service.ListForCityAsync(b.City.Id)); // paused
    }

    [Fact]
    public async Task A_manager_invites_a_listed_volunteer_once()
    {
        var w = await SetUpWorldAsync("TA");
        var other = await SetUpWorldAsync("TB");
        await ReadyCitiesAsync(w, other);
        await SignAsync(other, other.Resident.Id);
        var service = Get<IVolunteerProfileService>();
        var invites = Get<IVolunteerInviteService>();
        var adId = await PostAdAsync(w);

        Assert.False((await invites.InviteAsync(w.Manager.Id, adId, other.Resident.Id)).Succeeded); // did not choose this city
        await service.SaveAsync(other.Resident.Id, Input(w.City.Id));
        Assert.False((await invites.InviteAsync(other.Manager.Id, adId, other.Resident.Id)).Succeeded); // not their ad
        Assert.True((await invites.InviteAsync(w.Manager.Id, adId, other.Resident.Id)).Succeeded);
        Assert.False((await invites.InviteAsync(w.Manager.Id, adId, other.Resident.Id)).Succeeded);
        Assert.Single(Fresh().Notifications.Where(n => n.UserId == other.Resident.Id && n.Kind == NotificationKinds.VolunteerInvite));

        // The city asked them, so joining is a yes and needs no second one.
        var application = await Get<IVolunteerAdService>().ApplyAsync(other.Resident.Id, adId, null);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Accepted, application.Value.Status);
    }

    [Fact]
    public async Task One_report_can_have_several_volunteers_with_work_and_items()
    {
        var w = await SetUpWorldAsync();
        var second = await AddUserAsync(w.City);
        var third = await AddUserAsync(w.City);
        foreach (var id in new[] { w.Resident.Id, second.Id, third.Id }) await SignAsync(w, id);
        var (reportId, _) = await AssignedJobAsync(w);
        var ads = Get<IVolunteerAdService>();
        var offers = Get<IVolunteerOfferService>();
        var help = Get<IReportHelpService>();

        var adId = await PostAdAsync(w, reportId);
        var worker = (await ads.ApplyAsync(w.Resident.Id, adId, null)).Value;
        var waiting = (await ads.ApplyAsync(third.Id, adId, null)).Value;
        var offer = (await offers.OfferAsync(second.Id, Statuses.VolunteerOfferKind.Work, "Two wheelbarrows", [FreeTimesTests.EveryFriday])).Value;
        Assert.Empty((await help.ListAsync(reportId))!); // nobody accepted yet

        Assert.False((await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, null, "2 wheelbarrows")).Succeeded); // not accepted yet
        await ads.AcceptAsync(worker.Id, w.Manager.Id);
        Assert.True((await offers.AcceptAsync(offer.Id, w.Manager.Id, null, reportId)).Succeeded);
        Assert.Equal(2, (await help.ListAsync(reportId))!.Count);
        Assert.Equal(0, await help.CountHelpedAsync(reportId)); // accepted is not yet helped

        Assert.False((await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, null, " ")).Succeeded);
        Assert.False((await offers.RecordReceivedAsync(offer.Id, w.Reviewer.Id, null, "2 wheelbarrows")).Succeeded);
        Assert.True((await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, null, "2 wheelbarrows")).Succeeded);
        Clock.Advance(TimeSpan.FromDays(2));
        Assert.True((await ads.RecordHelpAsync(worker.Id, w.Manager.Id, 3.5m)).Succeeded);

        Assert.False((await ads.WithdrawAsync(worker.Id, w.Resident.Id)).Succeeded); // recorded help stays on the report

        var people = (await help.ListAsync(reportId))!;
        Assert.Equal(["3.5 hours", "2 wheelbarrows"], people.Select(p => p.Given));
        Assert.Equal(2, await help.CountHelpedAsync(reportId));
        Assert.Equal(2, (await Get<IReportDetailsService>().GetAsync(reportId, w.Resident.Id))!.VolunteersHelped);
        Assert.Equal(Statuses.VolunteerApplicationStatus.Pending, waiting.Status);
    }

    [Fact]
    public async Task Hours_of_a_received_offer_count_as_volunteer_help_and_can_be_corrected()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        var (reportId, _) = await AssignedJobAsync(w);
        var offers = Get<IVolunteerOfferService>();
        var offer = (await offers.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can lay asphalt", [FreeTimesTests.EveryFriday])).Value;
        await offers.AcceptAsync(offer.Id, w.Manager.Id, null, reportId);
        await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, 5, null);
        await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, 4, null);

        Assert.Equal(4m, (await Get<IFinanceService>().GetVolunteerHelpAsync(w.City.Id, 2098)).Hours);
        var board = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);
        Assert.Equal(4m, board.HelpHours);
        Assert.Equal(4m, board.HoursByMonth[AmmanTime.ToLocal(Clock.GetUtcNow().UtcDateTime).Month - 1]);   // the bar of this month
        Assert.Equal(4m, board.HoursByMonth.Sum());
        Assert.Contains(board.OpenReports, r => r.Id == reportId);
        Assert.StartsWith("RN-", Assert.Single(board.Answered.Items).LinkedTo);
        Assert.Single(Fresh().Notifications.Where(n => n.Body.StartsWith("Your help was received")));
    }

    [Fact]
    public async Task The_first_hours_of_January_belong_to_the_new_year()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        // 1 January 2099, 1:00 am in Jordan. It is still 31 December 2098 in UTC.
        Clock.Advance(new DateTime(2098, 12, 31, 22, 0, 0, DateTimeKind.Utc) - Clock.GetUtcNow().UtcDateTime);
        var (reportId, _) = await AssignedJobAsync(w);
        var offers = Get<IVolunteerOfferService>();
        var offer = (await offers.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can lay asphalt", [FreeTimesTests.EveryFriday])).Value;
        await offers.AcceptAsync(offer.Id, w.Manager.Id, null, reportId);
        await offers.RecordReceivedAsync(offer.Id, w.Manager.Id, 4, null);

        var board = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);
        Assert.Equal(4m, board.HelpHours);
        Assert.Equal(4m, board.HoursByMonth[0]);
        Assert.Equal(1, (await Get<IVolunteerFitRepository>().CountHelpedAsync(w.City.Id, 2099, [w.Resident.Id]))[w.Resident.Id]);
        Assert.StartsWith("RN-2099-", Fresh().Reports.Single(r => r.Id == reportId).Reference);
        Assert.StartsWith("WO-2099-", Fresh().WorkOrders.Single(o => o.ReportId == reportId).Code);
    }

    [Fact]
    public async Task Someone_who_withdrew_can_apply_again_but_a_declined_person_cannot()
    {
        var w = await SetUpWorldAsync();
        await SignAsync(w, w.Resident.Id);
        var ads = Get<IVolunteerAdService>();
        var adId = await PostAdAsync(w);
        var first = (await ads.ApplyAsync(w.Resident.Id, adId, null)).Value;
        await ads.WithdrawAsync(first.Id, w.Resident.Id);

        var again = await ads.ApplyAsync(w.Resident.Id, adId, "I am free after all");
        Assert.True(again.Succeeded, again.Error);
        await ads.DeclineAsync(again.Value.Id, w.Manager.Id);
        Assert.False((await ads.ApplyAsync(w.Resident.Id, adId, null)).Succeeded);
    }
}
