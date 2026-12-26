using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

public class VolunteerBoardServiceTests : ServiceTest
{
    private const string PolicyText = "Volunteers work unpaid, wear the vest and follow the crew leader.";

    private async Task<int> PostAdAsync(World w, int spots = 2) =>
        (await Get<IVolunteerAdService>().PostAsync(w.Manager.Id, new NewAd(Statuses.VolunteerAdKind.Work, "Plant trees in Al-Nuzha park", "Al-Nuzha park, main gate", Clock.GetUtcNow().UtcDateTime.AddDays(3), spots))).Value.Id;

    [Fact]
    public async Task The_manager_board_shows_the_ad_its_applicants_and_the_policy()
    {
        var w = await SetUpWorldAsync();
        await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, PolicyText, null);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(w.Resident.Id, "Lina Obeidat", null)).Succeeded);
        var adId = await PostAdAsync(w);
        var applied = await Get<IVolunteerAdService>().ApplyAsync(w.Resident.Id, adId, "I can bring gloves");
        await Get<IVolunteerAdService>().AcceptAsync(applied.Value.Id, w.Manager.Id);

        var board = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);

        var ad = Assert.Single(board.Ads, a => a.Ad.Id == adId);
        Assert.Equal(1, ad.Ad.Filled);
        Assert.True(ad.Ad.Open);
        var applicant = Assert.Single(ad.Applicants);
        Assert.Equal("accepted", applicant.Status);
        Assert.False(applicant.FromOtherCity);
        Assert.Equal(1, board.Policy!.Version);
        Assert.Contains(board.Volunteers.Items, v => v.Available);
    }

    [Fact]
    public async Task A_new_policy_version_moves_every_volunteer_to_must_sign_again()
    {
        var w = await SetUpWorldAsync();
        await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, PolicyText, null);
        await Get<IVolunteerPolicyService>().SignAsync(w.Resident.Id, "Lina Obeidat", null);
        await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, PolicyText + " Bring water.", "Water.");

        var board = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);

        Assert.Equal(2, board.Policy!.Version);
        Assert.All(board.Volunteers.Items, v => Assert.False(v.Available));
        Assert.NotEmpty(board.Volunteers.Items);
    }

    [Fact]
    public async Task The_resident_board_lists_open_ads_my_applications_and_my_signature()
    {
        var w = await SetUpWorldAsync();
        var policy = Get<IVolunteerPolicyService>();
        await policy.PublishAsync(w.Manager.Id, PolicyText, null);
        var adId = await PostAdAsync(w);
        var before = (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!;
        Assert.False(before.SignedCurrent);
        Assert.Null(before.SignedVersion);
        Assert.Contains(before.Ads, a => a.Id == adId);

        await policy.SignAsync(w.Resident.Id, "Lina Obeidat", null);
        await Get<IVolunteerAdService>().ApplyAsync(w.Resident.Id, adId, null);
        await Get<IVolunteerOfferService>().OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "Two people who can paint", [FreeTimesTests.EveryFriday]);

        var after = (await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!;
        Assert.True(after.SignedCurrent);
        Assert.Equal(1, after.SignedVersion);
        Assert.True(after.Available);
        Assert.Equal("pending", Assert.Single(after.Applications).Status);
        Assert.Equal("new", Assert.Single(after.Offers).Status);
    }

    [Fact]
    public async Task A_resident_can_pause_and_resume_after_signing_but_not_before()
    {
        var w = await SetUpWorldAsync();
        var policy = Get<IVolunteerPolicyService>();
        await policy.PublishAsync(w.Manager.Id, PolicyText, null);

        Assert.False((await policy.SetAvailableAsync(w.Resident.Id, true)).Succeeded);   // has not signed yet
        await policy.SignAsync(w.Resident.Id, "Lina Obeidat", null);
        Assert.True((await policy.SetAvailableAsync(w.Resident.Id, false)).Succeeded);
        Assert.False((await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Available);
        Assert.False((await Get<IVolunteerAdService>().ApplyAsync(w.Resident.Id, await PostAdAsync(w), null)).Succeeded);
        Assert.True((await policy.SetAvailableAsync(w.Resident.Id, true)).Succeeded);
        Assert.True((await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Available);
    }
}
