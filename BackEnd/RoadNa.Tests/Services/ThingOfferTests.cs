using Microsoft.EntityFrameworkCore;
using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Volunteers;

namespace RoadNa.Tests.Services;

/// <summary>Things to lend or give: the form, the pictures, changes, and who sees them when.</summary>
public class ThingOfferTests : ServiceTest
{
    private DateOnly Today => AmmanTime.Today(Clock.GetUtcNow().UtcDateTime);
    private ThingInput Chairs => new("White  plastic chairs ", Statuses.ThingType.Equipment, 30, BackBy: Today.AddDays(30), Condition: Statuses.ThingCondition.Good, Delivery: Statuses.ThingDelivery.Bring);
    private static readonly FreeTimeInput[] Fridays = [FreeTimesTests.EveryFriday];
    private IVolunteerOfferService Service => Get<IVolunteerOfferService>();
    private ThingPicture New() => new(null, Photos.Add());

    private async Task<World> SignedWorldAsync()
    {
        var w = await SetUpWorldAsync();
        Assert.True((await Get<IVolunteerPolicyService>().PublishAsync(w.Manager.Id, "Volunteers work unpaid, wear the vest and follow the crew leader.", null)).Succeeded);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(w.Resident.Id, "Lina Obeidat", null)).Succeeded);
        return w;
    }

    private Task<VolunteerOffer> SavedAsync(int id) => Fresh().VolunteerOffers.Include(o => o.Thing!.Photos).Include(o => o.FreeTimes).SingleAsync(o => o.Id == id);

    // The AI says yes (the check itself is tested in ThingCheckTests).
    private async Task ApproveAsync(int id)
    {
        Ai.Thing = new("approved", [], "piece", null, "White plastic chairs", "test");
        var check = await Fresh().VolunteerThingChecks.Where(c => c.OfferId == id && c.FinishedAt == null).Select(c => c.Id).SingleAsync();
        await Get<IThingCheckService>().RunAsync(check, default);
    }

    private string? Refusal(ThingInput input, params FreeTime[] times) => Things.Make(input, times, Today) is { Succeeded: false } no ? no.Error : null;

    [Fact]
    public void Every_field_is_checked()
    {
        Assert.Null(Refusal(Chairs));
        Assert.Contains("2 to 80", Refusal(Chairs with { Name = " x " }));
        Assert.Contains("2 to 80", Refusal(Chairs with { Name = new string('x', 81) }));
        Assert.Contains("kind", Refusal(Chairs with { Type = "weapon" }));
        Assert.Contains("how many", Refusal(Chairs with { Quantity = null }));
        Assert.Contains("how many", Refusal(Chairs with { Quantity = 0 }));
        Assert.Contains("how many", Refusal(Chairs with { Quantity = 10_001 }));
        Assert.Contains("until when", Refusal(Chairs with { BackBy = null }));
        Assert.Contains("after today", Refusal(Chairs with { BackBy = Today }));
        Assert.Contains("12 months", Refusal(Chairs with { BackBy = Today.AddDays(367) }));
        Assert.Contains("condition", Refusal(Chairs with { Condition = "broken" }));
        Assert.Contains("gets there", Refusal(Chairs with { Delivery = null }));
        Assert.Contains("300", Refusal(Chairs with { Note = new string('x', 301) }));
    }

    [Fact]
    public void It_must_be_free_before_it_goes_back()
    {
        var later = new FreeTime { Kind = Statuses.FreeTimeKind.Period, StartsOn = Today.AddDays(10), EndsOn = Today.AddDays(12), EveryWeeks = 1 };
        Assert.Contains("back before", Refusal(Chairs with { BackBy = Today.AddDays(9) }, later));
        Assert.Null(Refusal(Chairs with { BackBy = Today.AddDays(10) }, later));
        Assert.Null(Refusal(Chairs with { Give = true, BackBy = null }, later));
    }

    [Fact]
    public void Fields_that_do_not_fit_the_type_are_left_out()
    {
        VolunteerThing Made(ThingInput input) => Things.Make(input, [], Today).Value;
        var all = Chairs with { WithDriver = true, Quantity = 5 };

        var space = Made(all with { Type = Statuses.ThingType.Space, Give = true });
        Assert.Equal((1, false, null, null, null), (space.Quantity, space.Give, space.Condition, space.Delivery, space.WithDriver));
        var sand = Made(all with { Type = Statuses.ThingType.Materials, Give = false });
        Assert.Equal((true, null, null), (sand.Give, sand.BackBy, sand.WithDriver));
        var truck = Made(all with { Type = Statuses.ThingType.Vehicle });
        Assert.Equal((true, null), (truck.WithDriver, truck.Delivery));                                    // the driver brings it
        Assert.Contains("gets there", Refusal(all with { Type = Statuses.ThingType.Vehicle, WithDriver = false, Delivery = null }));
        Assert.Null(Made(all with { Type = Statuses.ThingType.Vehicle, Give = true }).WithDriver);
        Assert.Null(Made(all).WithDriver);
    }

    [Fact]
    public async Task A_thing_waits_for_its_check_and_the_city_does_not_see_it()
    {
        var w = await SignedWorldAsync();
        var saved = await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [New(), New()]);
        Assert.True(saved.Succeeded, saved.Error);

        var offer = await SavedAsync(saved.Value.Id);
        Assert.Equal((Statuses.VolunteerOfferStatus.Checking, "White plastic chairs", 30), (offer.Status, offer.What, offer.Thing!.Quantity));
        Assert.Equal(2, offer.Thing.Photos.Count);
        Assert.Single(offer.FreeTimes);

        var city = await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id);
        Assert.Empty(city.Offers);
        Assert.Empty(city.Answered.Items);
        Assert.Empty(await Service.ListNewAsync());
        Assert.Equal("Offer not found.", (await Service.DeclineAsync(offer.Id, w.Manager.Id, "We do not need chairs.")).Error);
        Assert.Equal("Offer not found.", (await Service.AcceptAsync(offer.Id, w.Manager.Id, 1, null)).Error);
        var mine = Assert.Single((await Get<IVolunteerBoardService>().GetResidentBoardAsync(w.Resident.Id))!.Offers);
        Assert.Equal((Statuses.VolunteerOfferStatus.Checking, 2), (mine.Status, mine.Thing!.Photos.Count));

        await ApproveAsync(offer.Id);
        Assert.Equal(30, Assert.Single((await Get<IVolunteerBoardService>().GetManagerBoardAsync(w.City.Id)).Offers).Thing!.Quantity);
    }

    [Fact]
    public async Task Pictures_are_needed_and_only_your_own_can_be_used_again()
    {
        var w = await SignedWorldAsync();
        Assert.Contains("Add a picture", (await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [])).Error);
        Assert.Contains("up to 3", (await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [New(), New(), New(), New()])).Error);
        Assert.False((await Service.SaveThingAsync(w.Manager.Id, null, Chairs, Fridays, [New()])).Succeeded);
        Assert.Contains("form", (await Service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Resources, "Two wheelbarrows.", Fridays)).Error);

        var first = (await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [New()])).Value;
        var old = first.Thing!.Photos[0];
        var neighbour = await AddUserAsync(w.City, Statuses.AppUserRole.Resident);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(neighbour.Id, "Omar Rawashdeh", null)).Succeeded);
        Assert.Contains("not there", (await Service.SaveThingAsync(neighbour.Id, null, Chairs, Fridays, [new(old.Id, null)])).Error);
        Assert.Contains("not there", (await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [new(old.Id, null), new(old.Id, null)])).Error);

        // Offer it again: a copy, so taking the picture off one offer does not take it off the other.
        var again = await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [new(old.Id, null)]);
        Assert.True(again.Succeeded, again.Error);
        Assert.NotEqual(old.PhotoUrl, again.Value.Thing!.Photos[0].PhotoUrl);
        var count = Photos.Files.Count;
        Assert.False((await Service.SaveThingAsync(w.Resident.Id, null, Chairs with { Name = "" }, Fridays, [new(old.Id, null)])).Succeeded);
        Assert.Equal(count, Photos.Files.Count);
    }

    [Fact]
    public async Task A_change_after_approval_must_be_checked_again()
    {
        var w = await SignedWorldAsync();
        var id = (await Service.SaveThingAsync(w.Resident.Id, null, Chairs, Fridays, [New(), New()])).Value.Id;
        await ApproveAsync(id);
        var before = await SavedAsync(id);
        var (keep, drop) = (before.Thing!.Photos.OrderBy(p => p.SortOrder).First(), before.Thing.Photos.OrderBy(p => p.SortOrder).Last());

        var neighbour = await AddUserAsync(w.City, Statuses.AppUserRole.Resident);
        Assert.True((await Get<IVolunteerPolicyService>().SignAsync(neighbour.Id, "Omar Rawashdeh", null)).Succeeded);
        Assert.Equal("Offer not found.", (await Service.SaveThingAsync(neighbour.Id, id, Chairs, Fridays, [New()])).Error);

        var changed = await Service.SaveThingAsync(w.Resident.Id, id, Chairs with { Quantity = 12, Give = true, BackBy = null },
            [new FreeTimeInput(before.FreeTimes[0].Id), new FreeTimeInput(Kind: "repeat", Days: [1])], [New(), new(keep.Id, null)]);
        Assert.True(changed.Succeeded, changed.Error);
        var after = await SavedAsync(id);
        Assert.Equal((Statuses.VolunteerOfferStatus.Checking, 12, true, null), (after.Status, after.Thing!.Quantity, after.Thing.Give, after.Thing.BackBy));
        Assert.Equal(2, after.Thing.Photos.Count);
        Assert.Equal(keep.Id, after.Thing.Photos.OrderBy(p => p.SortOrder).Last().Id);
        Assert.DoesNotContain(drop.PhotoUrl, Photos.Files);
        Assert.Contains(keep.PhotoUrl, Photos.Files);
        Assert.Equal(2, after.FreeTimes.Count);
        Assert.Contains(after.FreeTimes, t => t.Id == before.FreeTimes[0].Id);
        Assert.Empty(await Service.ListNewAsync());

        Assert.True((await Service.WithdrawAsync(id, w.Resident.Id)).Succeeded);
        Assert.Contains("answered", (await Service.SaveThingAsync(w.Resident.Id, id, Chairs, Fridays, [New()])).Error);
    }

    [Fact]
    public async Task Work_can_be_changed_until_the_city_answers()
    {
        var w = await SignedWorldAsync();
        var id = (await Service.OfferAsync(w.Resident.Id, Statuses.VolunteerOfferKind.Work, "I can paint benches.", Fridays)).Value.Id;
        Assert.False((await Service.ChangeAsync(id, w.Manager.Id, "Something else here", Fridays)).Succeeded);
        Assert.False((await Service.ChangeAsync(id, w.Resident.Id, "Hi", Fridays)).Succeeded);
        Assert.False((await Service.SaveThingAsync(w.Resident.Id, id, Chairs, Fridays, [New()])).Succeeded);

        Assert.True((await Service.ChangeAsync(id, w.Resident.Id, "I can paint walls.", [new FreeTimeInput(Kind: "repeat", Days: [1])])).Succeeded);
        var offer = await SavedAsync(id);
        Assert.Equal((Statuses.VolunteerOfferStatus.New, "I can paint walls."), (offer.Status, offer.What));
        Assert.Equal(0b10, Assert.Single(offer.FreeTimes).Weekdays);

        Assert.True((await Service.DeclineAsync(id, w.Manager.Id, "We have enough painters.")).Succeeded);
        Assert.Contains("answered", (await Service.ChangeAsync(id, w.Resident.Id, "I can paint doors.", Fridays)).Error);
    }

    [Fact]
    public async Task A_lent_thing_stays_on_the_list_until_it_is_back()
    {
        var w = await SignedWorldAsync();
        var (report, _) = await AssignedJobAsync(w);
        async Task<int> ReceivedAsync(ThingInput input)
        {
            var id = (await Service.SaveThingAsync(w.Resident.Id, null, input, Fridays, [New()])).Value.Id;
            await ApproveAsync(id);
            Assert.True((await Service.AcceptAsync(id, w.Manager.Id, null, report)).Succeeded);
            Assert.False((await Service.RecordReturnedAsync(id, w.Manager.Id)).Succeeded);   // it did not arrive yet
            Assert.True((await Service.RecordReceivedAsync(id, w.Manager.Id, null, "30 chairs")).Succeeded);
            return id;
        }
        var lent = await ReceivedAsync(Chairs);
        var given = await ReceivedAsync(Chairs with { Give = true });

        var board = Get<IVolunteerBoardService>();
        Assert.Equal(lent, Assert.Single((await board.GetManagerBoardAsync(w.City.Id)).Offers).Id);
        Assert.Equal(given, Assert.Single((await board.GetManagerBoardAsync(w.City.Id)).Answered.Items).Id);
        Assert.False((await Service.RecordReturnedAsync(given, w.Manager.Id)).Succeeded);
        Assert.False((await Service.RecordReturnedAsync(lent, w.Resident.Id)).Succeeded);
        Assert.True((await Service.RecordReturnedAsync(lent, w.Manager.Id)).Succeeded);
        Assert.False((await Service.RecordReturnedAsync(lent, w.Manager.Id)).Succeeded);
        Assert.Empty((await board.GetManagerBoardAsync(w.City.Id)).Offers);
        Assert.Contains(await Fresh().Notifications.ToListAsync(), n => n.UserId == w.Resident.Id && n.Body.Contains("White plastic chairs"));
    }
}
