using RoadNa.Web.Data.Entities;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Auth;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Notifications;

namespace RoadNa.Web.Services.Volunteers;

/// <summary>What became of the button: how many invitations went out, how many people have enough open questions, and how many could not be invited any more.</summary>
public sealed record InvitesSent(int Sent, int Busy, int LeftOut);

/// <summary>
/// The city invites people to one of its ads, and they answer with yes or no. A yes takes a place at once, because the city asked.
/// It is a row of volunteer_application that starts as "invited" (see <see cref="InviteRules"/>). Nothing is ever sent without a manager pressing a button.
/// </summary>
public interface IVolunteerInviteService
{
    /// <summary>One person by hand, whatever the AI said.</summary>
    Task<Result<InvitesSent>> InviteAsync(int managerId, int adId, int userId);
    /// <summary>The button "Invite the 4 who fit well". Everything is checked again: only people of the list who are judged, fit well and were never invited to it.</summary>
    Task<Result<InvitesSent>> InviteTogetherAsync(int managerId, int adId, IReadOnlyCollection<int> userIds);
    Task<Result> AnswerAsync(int applicationId, int userId, bool yes);
    /// <summary>Only while there is no answer.</summary>
    Task<Result> TakeBackAsync(int applicationId, int managerId);
    /// <summary>The answer to an ad for things: a thing that is offered and checked already. The manager still says yes to it.</summary>
    Task<Result> OfferThingAsync(int applicationId, int userId, int offerId);
}

public sealed class VolunteerInviteService(
    IVolunteerRepository ads,
    IVolunteerProfileRepository profiles,
    IRepository<VolunteerApplication> applications,
    IRepository<AppUser> users,
    IRepository<Municipality> cities,
    IAdMatchService matches,
    IAdPlaces places,
    INotificationService notifications,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IVolunteerInviteService
{
    private const string NotFound = "We could not find this invitation.";
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<Result<InvitesSent>> InviteAsync(int managerId, int adId, int userId) => places.AloneAsync(adId, async () =>
    {
        var (ad, city, error) = await OpenAsync(managerId, adId);
        if (ad is null) return Fail(error);
        var person = (await profiles.ListForCityAsync(ad.MunicipalityId)).FirstOrDefault(p => p.UserId == userId);
        if (await SendAsync(ad, city, person, userId, managerId) is { } problem) return Fail(problem);
        return Result<InvitesSent>.Ok(new InvitesSent(1, 0, 0));
    }, Fail);

    public Task<Result<InvitesSent>> InviteTogetherAsync(int managerId, int adId, IReadOnlyCollection<int> userIds) => places.AloneAsync(adId, async () =>
    {
        var wanted = userIds.Distinct().Order().ToList();   // in one order, so two managers never wait for each other
        if (wanted.Count is 0 or > AdMatching.Shown) return Fail("Choose the people from the list first.");
        var (ad, city, error) = await OpenAsync(managerId, adId);
        if (ad is null) return Fail(error);

        var list = (await matches.ListForCityAsync(ad.MunicipalityId)).FirstOrDefault(m => m.AdId == adId)?.Best.Where(b => b is { UserId: not null, FitsWell: true }).ToDictionary(b => b.UserId!.Value) ?? [];
        var people = (await profiles.ListForCityAsync(ad.MunicipalityId)).ToDictionary(p => p.UserId);
        int sent = 0, busy = 0;
        foreach (var userId in wanted.Where(list.ContainsKey))
            switch (await SendAsync(ad, city, people.GetValueOrDefault(userId), userId, managerId))
            {
                case null: sent++; break;
                case InviteRules.Busy: busy++; break;
            }
        if (sent == 0) return Fail(busy > 0 ? InviteRules.Busy : "The list has changed, so nobody was invited. Look at it again.");
        return Result<InvitesSent>.Ok(new InvitesSent(sent, busy, wanted.Count - sent - busy));
    }, Fail);

    private static Result<InvitesSent> Fail(string error) => Result<InvitesSent>.Fail(error);

    private async Task<(VolunteerAd? Ad, string City, string Error)> OpenAsync(int managerId, int adId)
    {
        var ad = await ads.FindAsync(adId);
        if (ad is null || !CityManagers.Manages(await users.FindAsync(managerId), ad.MunicipalityId)) return (null, "", "Only the manager of the city that posted the ad can invite people.");
        if (ad.ClosedAt is not null || (ad.EndsAt ?? ad.StartsAt) < Now) return (null, "", "This ad is closed.");
        if (!InviteRules.Invites(ad, Now)) return (null, "", "This ad has started, so nobody new is invited. People can still join by themselves.");
        if (await places.LeftAsync(adId) < 1) return (null, "", "All places are taken.");
        return (ad, (await cities.FindAsync(ad.MunicipalityId))?.Name ?? "The city", "");
    }

    /// <summary>Sends one invitation, or says why not. The person is locked too: two cities at the same moment could each see two open questions and both ask.</summary>
    private Task<string?> SendAsync(VolunteerAd ad, string city, VolunteerRow? person, int userId, int managerId) => unitOfWork.LockedAsync(VolunteerAskService.Lock(userId), async () =>
    {
        if (person is not { Available: true }) return "This person is not available for your city now.";
        var things = ad.Kind == Statuses.VolunteerAdKind.Resources;
        if (things && person.HomeCityId != ad.MunicipalityId) return "For things you can invite only people of your own city.";

        var row = await applications.FirstOrDefaultAsync(a => a.AdId == ad.Id && a.UserId == userId);
        if (row is not null)
        {
            if (row.Status is Statuses.VolunteerApplicationStatus.Pending) return "They already applied to this ad.";
            if (row.Status is Statuses.VolunteerApplicationStatus.Accepted) return "They already help with this ad.";
            if (row.SaidNo) return "They said no for this ad, so you cannot ask them again.";
            if (row.Status is Statuses.VolunteerApplicationStatus.Declined) return "You already answered them for this ad.";
            if (InviteRules.State(row, ad, Now) == InviteRules.Waiting) return "You already invited them to this ad.";
            if (row.InvitedTimes >= InviteRules.MostInvitations) return "You already invited them two times to this ad.";
        }
        if ((await ads.CountOpenQuestionsAsync([userId], Now)).GetValueOrDefault(userId) >= InviteRules.MostOpenQuestions) return InviteRules.Busy;

        if (row is null) applications.Add(row = new VolunteerApplication { AdId = ad.Id, UserId = userId });
        (row.Status, row.Note, row.DecidedById, row.DecidedAt, row.AppliedAt) = (Statuses.VolunteerApplicationStatus.Invited, null, managerId, null, Now);
        row.InvitedTimes++;
        var when = VolunteerText.When(ad.StartsAt, ad.EndsAt);
        notifications.Send(userId, null, NotificationKinds.VolunteerInvite,
            things ? $"{city} looks for things for \"{ad.Title}\", {when}. Offer something, or say no." : $"Can you help {city} with \"{ad.Title}\"? {when}. Say yes or no.", "on the Volunteer page");
        await unitOfWork.SaveChangesAsync();
        return (string?)null;
    });

    public Task<Result> AnswerAsync(int applicationId, int userId, bool yes) => WithInvitationAsync(applicationId, async (row, ad) =>
    {
        if (row.UserId != userId) return Result.Fail(NotFound);
        if (Closed(row, ad) is { } closed) return Result.Fail(closed);
        var person = (await users.FindAsync(userId))!;
        if (yes)
        {
            if (ad.Kind == Statuses.VolunteerAdKind.Resources) return Result.Fail("Offer a thing for it, or say no.");
            if (!person.VolunteerAvailable) return Result.Fail(InviteRules.SignFirst);
            if (await places.LeftAsync(ad.Id) < 1) return Result.Fail(InviteRules.Full);
        }
        var askedBy = row.DecidedById;
        (row.Status, row.DecidedById, row.DecidedAt) = (yes ? Statuses.VolunteerApplicationStatus.Accepted : Statuses.VolunteerApplicationStatus.Declined, userId, Now);
        await places.TellCityAsync(ad, askedBy, $"{person.FullName} said {(yes ? "yes" : "no")} to \"{ad.Title}\".");
        if (yes) await places.TakenAsync(ad); else await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> TakeBackAsync(int applicationId, int managerId) => WithInvitationAsync(applicationId, async (row, ad) =>
    {
        if (!CityManagers.Manages(await users.FindAsync(managerId), ad.MunicipalityId)) return Result.Fail("Only the manager of the city can take an invitation back.");
        if (InviteRules.State(row, ad, Now) is var state && state != InviteRules.Waiting)
            return Result.Fail(state is InviteRules.Ended or InviteRules.NoPlace ? InviteRules.Over : "They answered already. Load the page again.");
        (row.Status, row.DecidedById, row.DecidedAt) = (Statuses.VolunteerApplicationStatus.Withdrawn, managerId, Now);
        notifications.Send(row.UserId, null, NotificationKinds.VolunteerAskEnded, $"You do not need to answer for \"{ad.Title}\" any more. Thank you.");
        await unitOfWork.SaveChangesAsync();
        return Result.Ok();
    });

    public Task<Result> OfferThingAsync(int applicationId, int userId, int offerId) => WithInvitationAsync(applicationId, async (row, ad) =>
    {
        if (row.UserId != userId) return Result.Fail(NotFound);
        if (Closed(row, ad) is { } closed) return Result.Fail(closed);
        if (ad.Kind != Statuses.VolunteerAdKind.Resources) return Result.Fail("This ad asks for people. Say yes or no.");
        if (!(await users.FindAsync(userId))!.VolunteerAvailable) return Result.Fail(InviteRules.SignFirst);
        if (await places.LeftAsync(ad.Id) < 1) return Result.Fail(InviteRules.Full);
        return await unitOfWork.LockedAsync(ThingCheckService.Lock(userId), async () =>
        {
            // The same list as on their card: checked, free to use, not needed back before the ad starts, and it fits.
            if ((await matches.ListThingsForAsync(ad, userId)).All(o => o.Id != offerId)) return Result.Fail("This thing cannot be offered for this ad now. Load the page again.");
            await places.OfferForAsync(ad, row, (await ads.GetOfferAsync(offerId))!);
            await unitOfWork.SaveChangesAsync();
            return Result.Ok();
        });
    });

    /// <summary>Why this invitation takes no answer any more, or null while it waits.</summary>
    private string? Closed(VolunteerApplication row, VolunteerAd ad) => InviteRules.State(row, ad, Now) switch
    {
        InviteRules.Waiting => null,
        InviteRules.NoPlace => InviteRules.Full,
        InviteRules.Ended => InviteRules.Over,
        InviteRules.TakenBack => "The city does not need an answer any more. Thank you.",
        _ => "You already answered this.",
    };

    // The row is read inside the lock, never before it: somebody else may have changed it while we waited.
    private async Task<Result> WithInvitationAsync(int applicationId, Func<VolunteerApplication, VolunteerAd, Task<Result>> work)
    {
        if (await ads.AdOfApplicationAsync(applicationId) is not int adId) return Result.Fail(NotFound);
        return await places.AloneAsync(adId, async () =>
            await applications.FindAsync(applicationId) is { InvitedTimes: > 0 } row ? await work(row, (await ads.FindAsync(adId))!) : Result.Fail(NotFound), Result.Fail);
    }
}
