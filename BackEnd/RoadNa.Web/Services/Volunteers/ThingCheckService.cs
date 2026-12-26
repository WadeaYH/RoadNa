using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;
using RoadNa.Web.Services.Uploads;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>
/// The AI check of a thing. A thing stays "checking" until the AI says yes; then it is sent to the city by itself. Nothing else moves it.
/// Everything that changes the things of one person waits for the same lock (<see cref="Lock"/>), so an answer never lands on a thing that was changed meanwhile.
/// </summary>
public interface IThingCheckService
{
    /// <summary>Why this person cannot have another check now, or null when they can. Ask before anything is changed.</summary>
    Task<string?> TooManyAsync(int userId);
    /// <summary>A new or changed thing: closes the check it had and adds a new one. The caller holds the lock, saves, and then calls <see cref="IThingCheckQueue.Wake"/>.</summary>
    Task StartAsync(VolunteerOffer offer);
    /// <summary>The resident answers the check: explains, chooses the unit it asked for, or starts a stopped check again.</summary>
    Task<Result> AgainAsync(int offerId, int userId, string? explanation, string? unit);
    /// <summary>The resident stops a check that runs. The offer stays, not sent.</summary>
    Task<Result> StopAsync(int offerId, int userId);
    /// <summary>The offer was taken back. The caller holds the lock and saves.</summary>
    Task CloseAsync(int offerId);
    /// <summary>The newest check, for the page that waits for it. Null when it is not an offer of this person.</summary>
    Task<ThingCheckCard?> GetAsync(int offerId, int userId);
    /// <summary>Asks the AI and saves the answer. Runs in the background (<see cref="ThingCheckWorker"/>).</summary>
    Task RunAsync(int checkId, CancellationToken cancel);
}

public sealed class ThingCheckService(
    IThingCheckRepository checks,
    IVolunteerRepository ads,
    IAiClient ai,
    IPhotoStorage storage,
    INotificationService notifications,
    IThingCheckQueue queue,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IThingCheckService
{
    public static string Lock(int userId) => $"volunteer-things:{userId}";
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task StartAsync(VolunteerOffer offer)
    {
        if (offer.Id != 0) await CloseAsync(offer.Id);
        offer.Thing!.Unit = null;
        offer.Thing.Checks.Add(new VolunteerThingCheck { AskedAt = Now });
    }

    public async Task<Result> AgainAsync(int offerId, int userId, string? explanation, string? unit)
    {
        explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        unit = string.IsNullOrWhiteSpace(unit) ? null : unit;
        var result = await LockedAsync(userId, async () =>
        {
            var offer = await ads.GetOfferAsync(offerId);
            var last = await checks.ReadLatestAsync(offerId, userId);
            if (offer is not { Status: Statuses.VolunteerOfferStatus.Checking, Thing: { } thing } || last is null) return Result.Fail("This offer does not wait for a check.");
            if (last.FinishedAt is null) return Result.Fail("It is being checked already.");
            if (ThingChecks.IsPrivate(last)) return Result.Fail("Take another picture first.");
            if (unit is not null && (thing.Type == Statuses.ThingType.Space || !Statuses.ThingUnit.All.Contains(unit))) return Result.Fail("Choose a unit from the list.");
            if (explanation?.Length > 300) return Result.Fail("The explanation can have up to 300 characters.");
            if (unit is null && last.Result != Statuses.ThingCheckResult.Stopped && explanation is not { Length: >= 5 }) return Result.Fail("Explain it in a few words.");

            var next = new VolunteerThingCheck { OfferId = offerId, AskedAt = Now, Explanation = explanation ?? last.Explanation, ChosenUnit = unit ?? last.ChosenUnit };
            // The unit was the only question left, and it is one of the two the AI named: that is a yes.
            if (last.Result == Statuses.ThingCheckResult.Question && explanation is null && (unit == last.Unit || unit == last.OtherUnit))
                Approve(next, offer, new ThingAnswer(Statuses.ThingCheckResult.Approved, [], unit, null, last.Shows, last.Model ?? ""));
            else if (await TooManyAsync(userId) is { } problem) return Result.Fail(problem);
            checks.Add(next);
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
        if (result.Succeeded) queue.Wake();
        return result;
    }

    public async Task<Result> StopAsync(int offerId, int userId)
    {
        return await LockedAsync(userId, async () =>
        {
            if (await checks.ReadLatestAsync(offerId, userId) is not { FinishedAt: null }) return Result.Fail("The check is finished already.");
            await CloseAsync(offerId);
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
    }

    public async Task CloseAsync(int offerId)
    {
        foreach (var open in await checks.ListOpenAsync(offerId))
        {
            Finish(open, Statuses.ThingCheckResult.Stopped);
            queue.Stop(open.Id);
        }
    }

    public async Task<ThingCheckCard?> GetAsync(int offerId, int userId)
    {
        if (await checks.ReadLatestAsync(offerId, userId) is not { } check) return null;
        queue.Watch(offerId);
        return ThingChecks.Card(check, check.Thing.Offer.What, check.Thing, Now);
    }

    public async Task RunAsync(int checkId, CancellationToken cancel)
    {
        if (await checks.ReadOpenAsync(checkId) is not { Thing: { } thing } asked) return;
        var pictures = new List<byte[]>();
        foreach (var photo in thing.Photos) if (await PictureAsync(photo.PhotoUrl, cancel) is { } bytes) pictures.Add(bytes);
        // A picture that is gone from the disk will not come back by waiting, so the resident is asked for a new one.
        var answer = pictures.Count < thing.Photos.Count || pictures.Count == 0
            ? new ThingAnswer(Statuses.ThingCheckResult.Fix, [Statuses.ThingProblem.PictureUnclear], null, null, null, "")
            : ThingChecks.Read(await ai.CheckThingAsync(new AiThingRequest(thing.Offer.What, thing.Type, thing.Quantity, thing.Give, thing.Condition, thing.Note, asked.Explanation, asked.ChosenUnit, pictures), cancel),
                thing.Type == Statuses.ThingType.Space);

        await unitOfWork.LockedAsync(Lock(thing.Offer.UserId), async () =>
        {
            // Changed, stopped or taken back while the AI was looking: this answer is about something else now.
            if (await checks.GetOpenAsync(checkId) is not { } check) return false;
            var offer = check.Thing.Offer;
            if (answer is null)
            {
                check.Tries++;
                check.NextTryAt = Now.AddMinutes(Math.Min((int)check.Tries, 10));
            }
            else
            {
                if (answer.Result == Statuses.ThingCheckResult.Approved) Approve(check, offer, answer); else Finish(check, answer.Result, answer);
                if (!queue.Watched(offer.Id)) notifications.Send(offer.UserId, null, NotificationKinds.ThingChecked, Message(check, offer));
            }
            await unitOfWork.SaveChangesAsync();
            return true;
        });
    }

    private void Approve(VolunteerThingCheck check, VolunteerOffer offer, ThingAnswer answer)
    {
        Finish(check, Statuses.ThingCheckResult.Approved, answer);
        offer.Thing!.Unit = answer.Unit;
        offer.Status = Statuses.VolunteerOfferStatus.New;
    }

    private void Finish(VolunteerThingCheck check, string result, ThingAnswer? answer = null)
    {
        (check.FinishedAt, check.Result, check.NextTryAt) = (Now, result, null);
        if (answer is null) return;
        (check.Unit, check.OtherUnit, check.Shows, check.Model) = (answer.Unit, answer.OtherUnit, answer.Shows, answer.Model);
        check.Problems.AddRange(answer.Problems.Select(kind => new VolunteerThingProblem { Kind = kind }));
    }

    private static string Message(VolunteerThingCheck check, VolunteerOffer offer) => check.Result switch
    {
        Statuses.ThingCheckResult.Approved => $"\u201c{offer.What}\u201d is checked and sent. Your city reads it and answers you.",
        Statuses.ThingCheckResult.Question => $"One question about \u201c{offer.What}\u201d. {ThingChecks.Question(offer.Thing!.Quantity, check.Unit!, check.OtherUnit!)}",
        _ => $"\u201c{offer.What}\u201d is not sent yet. {ThingChecks.Words(ThingChecks.InOrder(check).First(), offer.What).Why}",
    };

    public async Task<string?> TooManyAsync(int userId) =>
        await checks.CountSinceAsync(userId, Now.AddHours(-1)) >= ThingChecks.PerHour ? $"RoadNa can check {ThingChecks.PerHour} things an hour for you. Please try again later. What you wrote stays here." : null;

    private async Task<byte[]?> PictureAsync(string url, CancellationToken cancel)
    {
        if (storage.Open(url[(url.LastIndexOf('/') + 1)..]) is not { } file) return null;
        await using var content = file.Content;
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancel);
        return copy.ToArray();
    }

    private async Task<Result> LockedAsync(int userId, Func<Task<Result>> work)
    {
        try { return await unitOfWork.LockedAsync(Lock(userId), work); }
        catch (BusyException) { return Result.Fail("Please try again in a moment."); }
    }
}
