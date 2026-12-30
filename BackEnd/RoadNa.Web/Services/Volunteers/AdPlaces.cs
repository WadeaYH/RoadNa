using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// The places of an ad. Everything that gives one away, or invites, answers and closes, waits here for the same lock, so the last place goes to one person only.
/// Locks are always taken in this order: the ad, then the person.
/// </summary>
public interface IAdPlaces
{
    Task<T> AloneAsync<T>(int adId, Func<Task<T>> work, Func<string, T> fail);
    Task<int> LeftAsync(int adId);
    /// <summary>The invitation of this person that still waits, on an ad with a free place. The caller holds the lock.</summary>
    Task<VolunteerApplication?> WaitingAsync(VolunteerAd ad, int userId);
    /// <summary>Somebody got a place: saves it. Was it the last one, then open invitations end and offered things become normal offers again.</summary>
    Task TakenAsync(VolunteerAd ad);
    /// <summary>Things that were offered for this ad and got no answer stay with the city as normal offers, and their owners are told. The caller holds the lock and saves.</summary>
    Task FreeThingsAsync(VolunteerAd ad, string why);
    /// <summary>The same for ads of a city that ended by themselves. Runs in the background (<see cref="AdFitWorker"/>).</summary>
    Task FreeThingsOfOldAdsAsync(int municipalityId);
    /// <summary>Joins a thing to the ad its owner was invited to. The manager hears it once the city may see the thing.</summary>
    Task OfferForAsync(VolunteerAd ad, VolunteerApplication invitation, VolunteerOffer offer);
    /// <summary>Tells the manager who asked, or the managers the city has now, when that account is off. The caller saves.</summary>
    Task TellCityAsync(VolunteerAd ad, int? askedById, string text);
    /// <summary>The check said yes to a thing that was offered for an ad: now the manager hears of it. The caller saves.</summary>
    Task TellOfferedAsync(VolunteerOffer offer);
}

public sealed class AdPlaces(
    IVolunteerRepository ads,
    IRepository<VolunteerApplication> applications,
    IRepository<VolunteerOffer> offers,
    IRepository<AppUser> users,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IAdPlaces
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<T> AloneAsync<T>(int adId, Func<Task<T>> work, Func<string, T> fail)
    {
        try { return await unitOfWork.LockedAsync($"volunteer-ad-{adId}", work); }
        catch (BusyException) { return fail("Please try again in a moment."); }
    }

    public async Task<int> LeftAsync(int adId) => await ads.GetPlacesAsync(adId) is { } places ? Math.Max(0, places.Spots - places.Filled) : 0;

    public async Task<VolunteerApplication?> WaitingAsync(VolunteerAd ad, int userId) =>
        await applications.FirstOrDefaultAsync(a => a.AdId == ad.Id && a.UserId == userId) is { } row && InviteRules.State(row, ad, Now) == InviteRules.Waiting && await LeftAsync(ad.Id) > 0 ? row : null;

    public async Task TakenAsync(VolunteerAd ad)
    {
        await unitOfWork.SaveChangesAsync();
        if (await LeftAsync(ad.Id) > 0) return;
        foreach (var open in (await applications.ListAsync(a => a.AdId == ad.Id && a.Status == Statuses.VolunteerApplicationStatus.Invited)).Where(a => InviteRules.State(a, ad, Now) == InviteRules.Waiting))
            (open.Status, open.DecidedAt) = (Statuses.VolunteerApplicationStatus.Ended, Now);
        await FreeThingsAsync(ad, "has all it needs now");
        await unitOfWork.SaveChangesAsync();
    }

    public async Task FreeThingsAsync(VolunteerAd ad, string why)
    {
        foreach (var offer in await offers.ListAsync(o => o.AdId == ad.Id && (o.Status == Statuses.VolunteerOfferStatus.New || o.Status == Statuses.VolunteerOfferStatus.Checking)))
        {
            offer.AdId = null;
            if (await applications.FirstOrDefaultAsync(a => a.AdId == ad.Id && a.UserId == offer.UserId && a.Status == Statuses.VolunteerApplicationStatus.Pending) is { } row)
                (row.Status, row.DecidedAt) = (Statuses.VolunteerApplicationStatus.Ended, Now);
            notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, $"\"{ad.Title}\" {why}. Your offer \"{offer.What}\" stays open, so your city can use it for something else.", "on the Volunteer page");
        }
    }

    public async Task FreeThingsOfOldAdsAsync(int municipalityId)
    {
        foreach (var adId in await ads.ListOldAdsWithThingsAsync(municipalityId, Now))
            await AloneAsync(adId, async () =>
            {
                await FreeThingsAsync((await ads.FindAsync(adId))!, "is over");
                await unitOfWork.SaveChangesAsync();
                return true;
            }, _ => false);
    }

    public async Task OfferForAsync(VolunteerAd ad, VolunteerApplication invitation, VolunteerOffer offer)
    {
        offer.AdId = ad.Id;
        invitation.Status = Statuses.VolunteerApplicationStatus.Pending;   // the manager who asked stays on the row, to hear of the thing
        if (offer.Status == Statuses.VolunteerOfferStatus.New) await TellCityAsync(ad, invitation.DecidedById, await OfferedText(ad, offer));
    }

    public async Task TellCityAsync(VolunteerAd ad, int? askedById, string text)
    {
        foreach (var id in await ads.ListHearersAsync(ad.MunicipalityId, askedById)) notifications.Send(id, null, NotificationKinds.VolunteerAdAnswered, text, "on the Volunteer work page");
    }

    public async Task TellOfferedAsync(VolunteerOffer offer)
    {
        if (offer.AdId is not int adId || await ads.FindAsync(adId) is not { } ad) return;
        var asked = await applications.FirstOrDefaultAsync(a => a.AdId == adId && a.UserId == offer.UserId);
        await TellCityAsync(ad, asked?.DecidedById, await OfferedText(ad, offer));
    }

    private async Task<string> OfferedText(VolunteerAd ad, VolunteerOffer offer) => $"{(await users.FindAsync(offer.UserId))!.FullName} offers \"{offer.What}\" for \"{ad.Title}\".";
}
