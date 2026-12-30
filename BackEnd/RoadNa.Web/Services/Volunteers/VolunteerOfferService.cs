using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>Free help a resident offers on their own. It always goes to the resident's own city, and that city's manager answers it.</summary>
public interface IVolunteerOfferService
{
    /// <summary>Work the resident can do. At least one time is needed. A time with an id is copied from the resident's own "My days".</summary>
    Task<Result<VolunteerOffer>> OfferAsync(int userId, string kind, string what, IReadOnlyCollection<FreeTimeInput> times);
    /// <summary>Changes an offer of work until the city answers it.</summary>
    Task<Result> ChangeAsync(int offerId, int userId, string what, IReadOnlyCollection<FreeTimeInput> times);
    /// <summary>
    /// A thing to lend or give, new or changed (<paramref name="offerId"/>). It is saved as "checking" every time, so the city sees only what was approved.
    /// The new pictures are saved before; when this fails, the caller removes them.
    /// With <paramref name="adId"/> it answers an invitation to that ad and stays joined to it. When the invitation is over meanwhile, it is a normal offer.
    /// </summary>
    Task<Result<VolunteerOffer>> SaveThingAsync(int userId, int? offerId, ThingInput input, IReadOnlyCollection<FreeTimeInput> times, IReadOnlyList<ThingPicture> pictures, int? adId = null);
    /// <summary>The new offers of the manager's city, oldest first.</summary>
    Task<List<VolunteerOffer>> ListNewAsync();
    /// <summary>Accepting links the offer to an ad or to a report of the city (one of them is needed).</summary>
    Task<Result> AcceptAsync(int offerId, int managerId, int? adId, int? reportId);
    /// <summary>After an accepted offer was used: the hours of work, the items, or both.</summary>
    Task<Result> RecordReceivedAsync(int offerId, int managerId, decimal? hours, string? items);
    /// <summary>A lent thing went back to its owner.</summary>
    Task<Result> RecordReturnedAsync(int offerId, int managerId);
    Task<Result> DeclineAsync(int offerId, int managerId, string reason);
    Task<Result> WithdrawAsync(int offerId, int userId);
}

public sealed class VolunteerOfferService(
    IRepository<VolunteerOffer> offers,
    IRepository<VolunteerThingPhoto> photos,
    IRepository<FreeTime> freeTimes,
    IVolunteerRepository ads,
    IVolunteerProfileRepository profiles,
    IReportRepository reports,
    IRepository<AppUser> users,
    IRepository<VolunteerApplication> applications,
    IAdPlaces places,
    INotificationService notifications,
    IThingCheckService checks,
    IThingCheckQueue checkQueue,
    IPhotoStorage storage,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVolunteerOfferService
{
    public async Task<Result<VolunteerOffer>> OfferAsync(int userId, string kind, string what, IReadOnlyCollection<FreeTimeInput> times)
    {
        var city = await CityOfAsync(userId);
        if (!city.Succeeded) return Result<VolunteerOffer>.Fail(city.Error);
        if (kind != Statuses.VolunteerOfferKind.Work) return Result<VolunteerOffer>.Fail(kind == Statuses.VolunteerOfferKind.Resources ? "A thing needs its own form, with a picture." : "An offer is \"work\" or \"resources\".");
        var now = clock.GetUtcNow().UtcDateTime;
        var offer = new VolunteerOffer { UserId = userId, MunicipalityId = city.Value, Kind = kind, Status = Statuses.VolunteerOfferStatus.New, CreatedAt = now };
        var written = await WriteWorkAsync(offer, what, times, now);
        if (!written.Succeeded) return Result<VolunteerOffer>.Fail(written.Error);
        offers.Add(offer);
        await unitOfWork.SaveChangesAsync();
        return Result<VolunteerOffer>.Ok(offer);
    }

    public async Task<Result> ChangeAsync(int offerId, int userId, string what, IReadOnlyCollection<FreeTimeInput> times)
    {
        var offer = await ads.GetOfferAsync(offerId);
        if (Closed(offer, userId) is { } problem) return Result.Fail(problem);
        if (offer!.Kind != Statuses.VolunteerOfferKind.Work) return Result.Fail("A thing needs its own form, with a picture.");
        var written = await WriteWorkAsync(offer, what, times, clock.GetUtcNow().UtcDateTime);
        if (!written.Succeeded) return written;
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result<VolunteerOffer>> SaveThingAsync(int userId, int? offerId, ThingInput input, IReadOnlyCollection<FreeTimeInput> times, IReadOnlyList<ThingPicture> pictures, int? adId = null)
    {
        var gone = new List<string>();
        try
        {
            Task<Result<VolunteerOffer>> Write() => unitOfWork.LockedAsync(ThingCheckService.Lock(userId), () => WriteThingAsync(userId, offerId, input, times, pictures, gone, adId));
            var saved = adId is int ad ? await places.AloneAsync(ad, Write, Result<VolunteerOffer>.Fail) : await Write();
            if (!saved.Succeeded) return saved;
            foreach (var url in gone) storage.Archive(url);
            checkQueue.Wake();
            return saved;
        }
        catch (BusyException) { return Result<VolunteerOffer>.Fail("Please try again in a moment."); }
    }

    private async Task<Result<VolunteerOffer>> WriteThingAsync(int userId, int? offerId, ThingInput input, IReadOnlyCollection<FreeTimeInput> times, IReadOnlyList<ThingPicture> pictures, List<string> gone, int? adId)
    {
        static Result<VolunteerOffer> Fail(string error) => Result<VolunteerOffer>.Fail(error);
        var city = await CityOfAsync(userId);
        if (!city.Succeeded) return Fail(city.Error);
        var offer = offerId is int id ? await ads.GetOfferAsync(id) : null;
        if (offerId is not null && Closed(offer, userId) is { } problem) return Fail(problem);
        if (offer is { Thing: null }) return Fail("This offer cannot be changed. Take it back and offer it again.");
        if (await checks.TooManyAsync(userId) is { } wait) return Fail(wait);
        if (pictures.Count == 0) return Fail("Add a picture of it.");
        if (pictures.Count > Things.MaxPictures) return Fail($"Add up to {Things.MaxPictures} pictures.");

        var now = clock.GetUtcNow().UtcDateTime;
        var free = await TimesAsync(userId, offer, times, now);
        if (!free.Succeeded) return Fail(free.Error);
        var facts = Things.Make(input, free.Value, AmmanTime.Today(now));
        if (!facts.Succeeded) return Fail(facts.Error);
        var ad = (offer?.AdId ?? adId) is int forAd ? await ads.FindAsync(forAd) : null;
        if (ad is not null && InviteRules.BackTooEarly(facts.Value.BackBy, ad, now)) return Fail("You need it back before the ad starts. Choose a later day.");
        // Only somebody the city invited to an ad for things answers it with the form.
        var invitation = offer is null && ad is { Kind: Statuses.VolunteerAdKind.Resources } && ad.MunicipalityId == city.Value ? await places.WaitingAsync(ad, userId) : null;

        // Pictures of this offer stay. One of another offer of the same person ("Offer it again") is copied, so each offer has its own files.
        var known = (await ads.ListPhotosAsync(userId, pictures.Select(p => p.Id).OfType<int>().ToList())).ToDictionary(p => p.Id);
        if (pictures.Any(p => p.Id is int old && !known.ContainsKey(old)) || pictures.Select(p => p.Id).OfType<int>().GroupBy(x => x).Any(g => g.Count() > 1))
            return Fail("One of the pictures is not there any more. Load the page again.");
        var copies = new List<string>();
        var done = false;
        try
        {
            var next = new List<VolunteerThingPhoto>();
            foreach (var picture in pictures)
            {
                var photo = picture.Id is int old ? known[old] : null;
                if (photo is null || photo.OfferId != offer?.Id)
                {
                    var url = picture.NewUrl;
                    if (photo is not null)
                    {
                        url = await storage.CopyAsync(photo.PhotoUrl);
                        if (url is null) return Fail("One of the pictures cannot be used again. Take a new one.");
                        copies.Add(url);
                    }
                    photo = new VolunteerThingPhoto { PhotoUrl = url! };
                }
                photo.SortOrder = (byte)next.Count;
                next.Add(photo);
            }

            if (offer is null)
            {
                offer = new VolunteerOffer { UserId = userId, MunicipalityId = city.Value, Kind = Statuses.VolunteerOfferKind.Resources, CreatedAt = now, Thing = facts.Value };
                offers.Add(offer);
            }
            else
            {
                var (thing, f) = (offer.Thing!, facts.Value);
                (thing.Type, thing.Quantity, thing.Give, thing.BackBy, thing.Condition, thing.Delivery, thing.WithDriver, thing.Note) =
                    (f.Type, f.Quantity, f.Give, f.BackBy, f.Condition, f.Delivery, f.WithDriver, f.Note);
                foreach (var photo in thing.Photos.Except(next).ToList()) { gone.Add(photo.PhotoUrl); photos.Remove(photo); }
            }
            foreach (var photo in next.Where(p => p.Id == 0)) offer.Thing!.Photos.Add(photo);
            offer.What = Things.Name(input.Name);
            offer.Status = Statuses.VolunteerOfferStatus.Checking;   // also after a change: what the city saw before is not what it gets now
            await checks.StartAsync(offer);
            if (invitation is not null) await places.OfferForAsync(ad!, invitation, offer);
            SetTimes(offer, free.Value, now);
            await unitOfWork.SaveChangesAsync();
            done = true;
            return Result<VolunteerOffer>.Ok(offer);
        }
        finally { if (!done) storage.Delete(copies); }
    }

    // ---- shared by a new offer and a change ----

    private async Task<Result<int>> CityOfAsync(int userId)
    {
        var user = await users.FindAsync(userId);
        if (user is not { Role: Statuses.AppUserRole.Resident, MunicipalityId: int cityId }) return Result<int>.Fail("Only residents of a city can offer help.");
        return user.VolunteerAvailable ? Result<int>.Ok(cityId) : Result<int>.Fail("Read and sign the volunteer rules first.");
    }

    // Why this person cannot change or take back this offer, or null when they can.
    private static string? Closed(VolunteerOffer? offer, int userId) =>
        offer is null || offer.UserId != userId ? "Offer not found."
        : offer.Status is Statuses.VolunteerOfferStatus.New or Statuses.VolunteerOfferStatus.Checking ? null : "This offer was already answered.";

    private async Task<Result> WriteWorkAsync(VolunteerOffer offer, string what, IReadOnlyCollection<FreeTimeInput> times, DateTime now)
    {
        what = what.Trim();
        if (what.Length is < 5 or > 400) return Result.Fail("Say what you can give (5 to 400 characters).");
        var free = await TimesAsync(offer.UserId, offer, times, now);
        if (!free.Succeeded) return Result.Fail(free.Error);
        offer.What = what;
        SetTimes(offer, free.Value, now);
        return Result.Ok();
    }

    // A time with an id is one of "My days", or one this offer has already.
    private async Task<Result<List<FreeTime>>> TimesAsync(int userId, VolunteerOffer? offer, IReadOnlyCollection<FreeTimeInput> times, DateTime now)
    {
        if (times.Count == 0) return Result<List<FreeTime>>.Fail("Say when you are free.");
        var saved = times.Any(t => t.Id is not null) ? (await profiles.GetWithCitiesAsync(userId))?.FreeTimes ?? [] : [];
        var free = FreeTimes.Make(times, [.. saved, .. offer?.FreeTimes ?? []], now);
        return free.Succeeded && free.Value.Any(t => FreeTimes.Over(t, AmmanTime.Today(now))) ? Result<List<FreeTime>>.Fail("One of these times is over. Remove it first.") : free;
    }

    // Times of "My days" are copied: changing them later does not change the offer.
    private void SetTimes(VolunteerOffer offer, List<FreeTime> free, DateTime now)
    {
        foreach (var old in offer.FreeTimes.Except(free).ToList()) freeTimes.Remove(old);
        foreach (var time in free.Except(offer.FreeTimes).ToList()) offer.FreeTimes.Add(time.UserId is null ? time : FreeTimes.Copy(time, now));
        offer.Availability = "";
    }

    public async Task<List<VolunteerOffer>> ListNewAsync() =>
        (await offers.ListAsync(o => o.Status == Statuses.VolunteerOfferStatus.New)).OrderBy(o => o.CreatedAt).ToList();

    public Task<Result> AcceptAsync(int offerId, int managerId, int? adId, int? reportId) => AloneAsync(offerId, async () =>
    {
        var (offer, error) = await LoadNewOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        var invitation = await InvitationAsync(offer);
        if (invitation is not null && (adId != offer.AdId || reportId is not null)) return Result.Fail("They offered it for one of your ads. Use it there, or say no.");
        if (invitation is not null && await places.LeftAsync(invitation.AdId) < 1) return Result.Fail("All places are taken.");
        if (adId is null && reportId is null) return Result.Fail("Link the offer to an ad or to a report.");
        if (adId is int ad && (await ads.FindAsync(ad))?.MunicipalityId != offer.MunicipalityId) return Result.Fail("That ad is not from your city.");
        if (reportId is int report)
        {
            var linked = await reports.FindAsync(report);
            if (linked?.MunicipalityId != offer.MunicipalityId) return Result.Fail("That report is not from your city.");
            if (!Statuses.OpenReportStages.Contains(linked.Stage)) return Result.Fail("That report is finished, so it cannot get volunteers. Choose another one.");
        }

        offer.AdId = adId;
        offer.ReportId = reportId;
        Decide(offer, managerId, Statuses.VolunteerOfferStatus.Accepted);
        notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, "Your offer of help was accepted. Thank you.");
        if (invitation is null) { await unitOfWork.SaveChangesAsync(); return Result.Ok(); }
        (invitation.Status, invitation.DecidedById, invitation.DecidedAt) = (Statuses.VolunteerApplicationStatus.Accepted, managerId, clock.GetUtcNow().UtcDateTime);
        await places.TakenAsync((await ads.FindAsync(invitation.AdId))!);
        return Result.Ok();
    }, adId);

    // An offer that was made for an ad, or is used for one, waits for the ad's lock. Which ad it was made for, is read again inside: it can be free by now.
    private async Task<Result> AloneAsync(int offerId, Func<Task<Result>> work, int? adId = null) =>
        (await ads.AdOfOpenOfferAsync(offerId) ?? adId) is int ad ? await places.AloneAsync(ad, work, Result.Fail) : await work();

    /// <summary>The invitation this offer answers, while the city has not decided.</summary>
    private Task<VolunteerApplication?> InvitationAsync(VolunteerOffer offer) => offer.AdId is not int adId ? Task.FromResult<VolunteerApplication?>(null)
        : applications.FirstOrDefaultAsync(a => a.AdId == adId && a.UserId == offer.UserId && a.InvitedTimes > 0 && a.Status == Statuses.VolunteerApplicationStatus.Pending);

    public async Task<Result> RecordReceivedAsync(int offerId, int managerId, decimal? hours, string? items)
    {
        var (offer, error) = await LoadOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        if (offer.Status != Statuses.VolunteerOfferStatus.Accepted) return Result.Fail("Only an accepted offer can be received.");
        if (HelpGiven.Problem(hours, items, maxHours: 200) is { } problem) return Result.Fail(problem);

        // Saving again corrects the numbers; the resident is thanked once.
        if (offer.ReceivedAt is null) notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, "Your help was received and recorded. Thank you.");
        offer.ReceivedAt ??= clock.GetUtcNow().UtcDateTime;
        offer.HoursGiven = hours;
        offer.ItemsGiven = HelpGiven.Clean(items);
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result> RecordReturnedAsync(int offerId, int managerId)
    {
        var (_, error) = await LoadOfferAsync(offerId, managerId);
        if (error.Length > 0) return Result.Fail(error);
        var offer = (await ads.GetOfferAsync(offerId))!;
        if (!Things.OnLoan(offer)) return Result.Fail("Only a lent thing that the city has can be given back.");
        offer.Thing!.ReturnedAt = clock.GetUtcNow().UtcDateTime;
        notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, $"The city gave back what you lent: {offer.What}. Thank you.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    }

    public Task<Result> DeclineAsync(int offerId, int managerId, string reason) => AloneAsync(offerId, async () =>
    {
        var (offer, error) = await LoadNewOfferAsync(offerId, managerId);
        if (offer is null) return Result.Fail(error);
        reason = reason.Trim();
        if (reason.Length is < 5 or > 300) return Result.Fail("Write the reason the resident will read (5 to 300 characters).");

        if (await InvitationAsync(offer) is { } invitation)
            (invitation.Status, invitation.DecidedById, invitation.DecidedAt) = (Statuses.VolunteerApplicationStatus.Declined, managerId, clock.GetUtcNow().UtcDateTime);
        offer.DeclineReason = reason;
        Decide(offer, managerId, Statuses.VolunteerOfferStatus.Declined);
        notifications.Send(offer.UserId, null, NotificationKinds.VolunteerAnswer, $"We could not use your offer now. {reason}", "on the Volunteer page");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> WithdrawAsync(int offerId, int userId) => AloneAsync(offerId, async () =>
    {
        try
        {
            return await unitOfWork.LockedAsync(ThingCheckService.Lock(userId), async () =>
            {
                var offer = await offers.FindAsync(offerId);
                if (Closed(offer, userId) is { } problem) return Result.Fail(problem);
                if (offer!.Status == Statuses.VolunteerOfferStatus.Checking) await checks.CloseAsync(offerId);
                offer.Status = Statuses.VolunteerOfferStatus.Withdrawn;
                if (await InvitationAsync(offer) is { } invitation)
                    (invitation.Status, invitation.DecidedById, invitation.DecidedAt) = (Statuses.VolunteerApplicationStatus.Withdrawn, userId, clock.GetUtcNow().UtcDateTime);
                await unitOfWork.SaveChangesAsync();
                return Result.Ok();
            });
        }
        catch (BusyException) { return Result.Fail("Please try again in a moment."); }
    });

    private void Decide(VolunteerOffer offer, int managerId, string status)
    {
        offer.Status = status;
        offer.DecidedById = managerId;
        offer.DecidedAt = clock.GetUtcNow().UtcDateTime;
    }

    private async Task<(VolunteerOffer? Offer, string Error)> LoadNewOfferAsync(int offerId, int managerId)
    {
        var (offer, error) = await LoadOfferAsync(offerId, managerId);
        return offer is { Status: not Statuses.VolunteerOfferStatus.New } ? (null, "This offer was already answered.") : (offer, error);
    }

    private async Task<(VolunteerOffer? Offer, string Error)> LoadOfferAsync(int offerId, int managerId)
    {
        var offer = await offers.FindAsync(offerId);
        var manager = await users.FindAsync(managerId);
        if (offer is null or { Status: Statuses.VolunteerOfferStatus.Checking }) return (null, "Offer not found.");   // a thing that waits for its check is not the city's yet
        if (!CityManagers.Manages(manager, offer.MunicipalityId)) return (null, "Only the manager of the resident's city can answer this offer.");
        return (offer, "");
    }
}
